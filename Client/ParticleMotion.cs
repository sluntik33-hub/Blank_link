using System.Numerics;
using static System.MathF;

namespace BlankLink.Client;

internal enum AgentMode
{
    Idle, Listening, Thinking, Voice, Research, Review,
    Analyse, Reading, Speaking, Streaming, Error, Asleep
}

internal readonly record struct AgentColors(Vector3 Left,Vector3 Center,Vector3 Right,bool Spectrum)
{
    internal static AgentColors Lunar(Edition edition)=>edition switch
    {
        Edition.Light=>new(new(.08f,.1f,.19f),new(.12f,.16f,.29f),new(.28f,.33f,.48f),false),
        Edition.Rgb=>new(new(1,.50f,.77f),new(.74f,.64f,1),new(.37f,.94f,1),true),
        _=>new(new(1,.99f,.945f),new(.98f,.97f,.96f),new(.89f,.92f,1),false)
    };

    internal static AgentColors From(Edition edition, StyleInfo style)
    {
        static Vector3 Rgb(string value)
        {
            var c=Palette.ColorOf(value);
            return new Vector3(c.R,c.G,c.B)/255;
        }
        var shade=Rgb(style.Tint);
        if(edition==Edition.Light)
            return new(Vector3.Lerp(Rgb("172B56"),Rgb(style.Day),.5f),Rgb("071531"),Rgb(style.Day),false);
        if(edition==Edition.Rgb)
            return new(Rgb("FF80B2"),Rgb("D1ADFF"),Rgb("60E8FF"),true);
        return new(Rgb("E6EDFF"),Vector3.One,Vector3.Lerp(Vector3.One,shade,.36f),false);
    }
}

internal readonly record struct AgentFrame(
    int Width,int Height,float Dpi,AgentColors Colors,AgentMode Mode,
    Vector2 Pointer,bool Tracking,bool Animate,int Pulse,float Delta)
{
    public float Unit => Min(Height*.428f,Width*.413f);
    public float Dot => Max(Dpi,Unit*.0052f);
    public float Density => Math.Clamp(Pow(Unit/Dpi/150,.9f),.16f,1);
}

internal sealed class ParticleMotion
{
    // One-hot gains blend continuously, even if a transition is interrupted.
    internal readonly float[] Weight=new float[12];
    internal float Time {get; private set;}
    internal float Age {get; private set;}
    internal Vector2 Head {get; private set;}
    internal Vector2 Body {get; private set;}
    internal float Roll=>pose.Z;
    internal Vector3 Pointer {get; private set;}
    internal Vector2 Ripple {get; private set;}=new(10,0);
    internal float Level {get; private set;}
    private Vector2 look;
    private Vector4 pose=new(0,0,0,1);
    private int pulse;
    private bool ready;

    static Vector4 Pose(AgentMode state) => state switch
    {
        AgentMode.Listening=>new(0,.16f,0,.5f),
        AgentMode.Thinking=>new(.34f,-.16f,0,.15f),
        AgentMode.Voice=>new(0,.05f,.12f,.2f),
        AgentMode.Reading=>new(0,.1f,0,.45f),
        AgentMode.Error=>new(0,.04f,-.10f,.3f),
        AgentMode.Asleep=>new(0,.34f,.10f,0),
        AgentMode.Streaming=>new(.25f,-.04f,0,.3f),
        _=>new(0,0,0,1)
    };

    internal void Update(AgentFrame f)
    {
        float dt=Math.Clamp(f.Delta,0,.08f);
        if(!ready)
        {
            ready=true;
            pulse=f.Pulse;
        }
        if(f.Animate)
        {
            Time+=dt;
            Age+=dt;
        }
        else
        {
            // A well-lit still even if animation is disabled during assembly.
            Age=4;
            if(Time<.15f)Time=1.85f;
        }
        float ease=f.Animate?1-Exp(-dt*3.1f):1;
        for(int i=0;i<Weight.Length;i++)
            Weight[i]+=((i==(int)f.Mode?1:0)-Weight[i])*ease;
        pose=Vector4.Lerp(pose,Pose(f.Mode),ease);

        bool track=f.Tracking && f.Animate && f.Mode==AgentMode.Idle;
        float presence=Pointer.Z+((track?1:0)-Pointer.Z)*(f.Animate?1-Exp(-dt*6):1);
        Vector2 cursor=new(Pointer.X,Pointer.Y);
        if(track)cursor=Vector2.Lerp(cursor,f.Pointer,1-Exp(-dt*14));
        Pointer=new Vector3(cursor,presence);
        var target=track?Vector2.Clamp(f.Pointer/new Vector2(3.5f,-3),-Vector2.One,Vector2.One):Vector2.Zero;
        look=Vector2.Lerp(look,target,f.Animate?1-Exp(-dt*3.3f):1);
        Head=new(pose.X+look.X*.50f*pose.W,pose.Y+look.Y*.24f*pose.W);
        Body=new(look.X*.12f*pose.W+Sin(Time*.4f)*.05f,look.Y*.05f*pose.W+Sin(Time*.31f)*.02f);

        // A deterministic, silent modulation like the supplied demo. There
        // is no microphone, audio input, voice service or network request.
        float phrase=Pow(Max(0,Sin(Time*1.3f)),.4f);
        float syllable=.5f+.5f*Sin(Time*17+Sin(Time*5.3f)*2);
        Level=.12f+.55f*phrase*syllable;
        Ripple=f.Animate&&pulse!=f.Pulse ? new(0,1) :
            f.Animate?new(Min(10,Ripple.X+dt),Ripple.Y):new(10,0);
        pulse=f.Pulse;
    }
}

internal interface IParticleRenderer : IDisposable
{
    void Draw(AgentFrame frame,ParticleMotion motion,byte[] pixels);
}
