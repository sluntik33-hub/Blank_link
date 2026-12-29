using System.Diagnostics;
using System.Windows.Threading;

namespace BlankLink.Client;

internal readonly record struct RenderJob(AgentFrame Frame,BeltFrame Orbit,int Revision);

// The UI allows at most one outstanding job. The same byte[] can serve every
// frame until the window changes size. A hidden scene never queues a frame.
internal sealed class SceneWorker
{
    static readonly Lazy<Grain[]> model=new(ParticleModel.Create);
    private readonly object gate=new();
    private readonly Dispatcher dispatcher;
    private readonly Action<SceneWorker,RenderJob,byte[],Exception?> completed;
    private readonly bool planet;
    private readonly ParticleMotion pose;
    private IDisposable? renderer;
    private RenderJob? pending;
    private bool stopping;
    private byte[] pixels=[];
    private static int active;

    internal static int Count=>Volatile.Read(ref active);
    internal bool Software { get; private set; }
    internal SceneWorker(bool belt,ParticleMotion motion,Dispatcher ui,Action<SceneWorker,RenderJob,byte[],Exception?> done)
    {
        planet=belt;
        pose=motion;
        dispatcher=ui;
        completed=done;
        new Thread(Run){Name=belt?"Blank_link · orbit":"Blank_link · particles",IsBackground=true}.Start();
    }

    internal void Submit(RenderJob job)
    {
        lock(gate)
        {
            if(stopping)return;
            pending=job;
            Monitor.Pulse(gate);
        }
    }

    internal void Stop()
    {
        lock(gate)
        {
            stopping=true;
            pending=null;
            Monitor.Pulse(gate);
        }
    }

    private void Run()
    {
        Interlocked.Increment(ref active);
        try
        {
            while(true)
            {
                RenderJob next;
                lock(gate)
                {
                    while(!stopping && !pending.HasValue)Monitor.Wait(gate);
                    if(stopping)return;
                    next=pending!.Value;
                    pending=null;
                }
                Exception? failure=null;
                try{Render(next);}
                catch(Exception error){failure=error;}
                lock(gate)if(stopping)return;
                if(dispatcher.HasShutdownStarted)return;
                dispatcher.BeginInvoke(DispatcherPriority.Render,
                    () => completed(this,next,pixels,failure));
                if(failure!=null)return;
            }
        }
        finally
        {
            renderer?.Dispose();
            Interlocked.Decrement(ref active);
        }
    }

    private void Render(RenderJob job)
    {
        var f=job.Frame;
        int length=checked(f.Width*f.Height*4);
        if(pixels.Length!=length)pixels=new byte[length];
        if(!planet)pose.Update(f);
        try
        {
            renderer??=planet?new BeltGL():new ParticleGL(model.Value);
            if(renderer is GlScene device)device.PumpMessages();
            Draw();
        }
        catch(Exception ex) when(!Software && ex is NotSupportedException or InvalidOperationException
                or System.IO.IOException or DllNotFoundException or EntryPointNotFoundException)
        {
            Trace.WriteLine("Graphics fallback: "+ex.Message);
            renderer?.Dispose();
            Software=true;
            renderer=planet?new BeltCpu():new ParticleCpu(model.Value);
            Draw();
        }

        void Draw()
        {
            if(renderer is IBeltRenderer belt)belt.Draw(f,job.Orbit,pixels);
            else ((IParticleRenderer)renderer!).Draw(f,pose,pixels);
        }
    }
}
