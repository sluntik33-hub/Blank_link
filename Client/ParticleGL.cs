using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using static BlankLink.Client.ParticleNative;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace BlankLink.Client;

// A private off-screen GL framebuffer on one worker thread. Nothing is
// attached to the main HWND. WPF receives premultiplied BGRA, so clipping,
// screen scaling, the tray and window chrome remain native WPF operations.
internal abstract class GlScene : IDisposable
{
    private nint host,dc,context;
    protected readonly Gl gl = null!;
    private uint program;
    private readonly uint buffer,color,depth;
    private int width,height;
    private uint colorFormat;
    private readonly Dictionary<(uint,string),int> locations=new();

    protected GlScene(bool depthTest=false)
    {
        try
        {
            host=CreateWindowExW(0,"STATIC","",0x88000000,0,0,1,1,0,0,0,0);
            if(host==0 || (dc=GetDC(host))==0)throw new NotSupportedException("Offscreen surface");
            var fmt=new PixelFormat {
                Size=(ushort)Marshal.SizeOf<PixelFormat>(),Version=1,Flags=0x04|0x20,ColorBits=32,AlphaBits=8
            };
            int format=ChoosePixelFormat(dc,ref fmt);
            if(format==0 || !SetPixelFormat(dc,format,ref fmt))
                throw new NotSupportedException("OpenGL pixel format");
            context=wglCreateContext(dc);
            if(context==0 || !wglMakeCurrent(dc,context))throw new NotSupportedException("WGL context");
            gl=new Gl();
            gl.GenBuffers(1,out buffer);
            gl.BindBuffer(0x8892,buffer);
            gl.GenFramebuffers(1,out uint target);
            gl.BindFramebuffer(0x8D40,target);
            gl.GenRenderbuffers(1,out color);
            gl.BindRenderbuffer(0x8D41,color);
            gl.FramebufferRenderbuffer(0x8D40,0x8CE0,0x8D41,color);
            if(depthTest)
            {
                gl.GenRenderbuffers(1,out depth);
                gl.BindRenderbuffer(0x8D41,depth);
                gl.FramebufferRenderbuffer(0x8D40,0x8D00,0x8D41,depth);
            }
            glEnable(0x8642); // GL_PROGRAM_POINT_SIZE
            glEnable(0x8861); // GL_POINT_SPRITE in a compatibility context
            glEnable(0x0BE2); // GL_BLEND
            glBlendFunc(1,0x0303);
            glClearColor(0,0,0,0);
            Check();
        }
        catch{Dispose();throw;}
    }

    protected uint Link(string vertex,string fragment,params string[] names)
    {
        program=gl.CreateProgram();
        Compile(0x8B31,vertex);
        Compile(0x8B30,fragment);
        for(uint j=0;j<names.Length;j++)gl.BindAttribLocation(program,j,names[j]);
        gl.LinkProgram(program);
        gl.GetProgramiv(program,0x8B82,out int ok);
        if(ok==0)throw new InvalidOperationException(Log(program,gl.GetProgramInfoLog));
        Use(program);
        return program;
    }
    protected void Use(uint id)
    {
        program=id;
        gl.UseProgram(id);
    }
    protected void UploadBuffer<T>(T[] data,bool dynamic=false) where T:unmanaged
    {
        GCHandle pin=GCHandle.Alloc(data,GCHandleType.Pinned);
        try{gl.BufferData(0x8892,checked(data.Length*Marshal.SizeOf<T>()),pin.AddrOfPinnedObject(),dynamic?0x88E8u:0x88E4u);}
        finally{pin.Free();}
    }

    private static string Log(uint id,Info info)
    {
        var b=new StringBuilder(1600);
        info(id,b.Capacity,out _,b);
        return b.ToString();
    }

    private void Compile(uint kind,string resource)
    {
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidDataException(resource);
        using var reader=new StreamReader(stream);
        uint shader=gl.CreateShader(kind);
        nint ptr=Marshal.StringToCoTaskMemUTF8(Expand(reader.ReadToEnd()));
        try{gl.ShaderSource(shader,1,ref ptr,0);}
        finally{Marshal.FreeCoTaskMem(ptr);}
        gl.CompileShader(shader);
        gl.GetShaderiv(shader,0x8B81,out int ok);
        if(ok==0)throw new InvalidOperationException(Log(shader,gl.GetShaderInfoLog));
        gl.AttachShader(program,shader);
    }

    protected int Uniform(string name)
    {
        if(locations.TryGetValue((program,name),out int id))return id;
        id=gl.GetUniformLocation(program,name);
        if(id<0)throw new InvalidOperationException("Shader uniform "+name);
        locations.Add((program,name),id);
        return id;
    }

    protected void Send(string name,float a)=>gl.Uniform1f(Uniform(name),a);
    protected void Send(string name,Vector2 a)=>gl.Uniform2f(Uniform(name),a.X,a.Y);
    protected void Send(string name,Vector3 a)=>gl.Uniform3f(Uniform(name),a.X,a.Y,a.Z);

    private static string Expand(string code)
    {
        if(!code.Contains("#include BELT"))return code;
        using var common=Assembly.GetExecutingAssembly().GetManifestResourceStream("BeltCommon.glsl")!;
        using var reader=new StreamReader(common);
        return code.Replace("#include BELT",reader.ReadToEnd());
    }

    protected void Begin(int w,int h,byte[] pixels)
    {
        if(w<1 || h<1 || w>2048 || h>2048 || pixels.Length!=checked(w*h*4))
            throw new ArgumentException("Frame size");
        Resize(w,h,0x8058);
    }

    protected void Resize(int w,int h,uint format)
    {
        if(width==w && height==h && colorFormat==format)return;
        colorFormat=format;
        width=w;height=h;
        gl.BindRenderbuffer(0x8D41,color);
        gl.RenderbufferStorage(0x8D41,format,w,h);
        if(depth!=0)
        {
            gl.BindRenderbuffer(0x8D41,depth);
            gl.RenderbufferStorage(0x8D41,0x81A6,w,h);
        }
        if(gl.CheckFramebufferStatus(0x8D40)!=0x8CD5)throw new NotSupportedException("GL framebuffer");
        glViewport(0,0,w,h);
    }

    protected void Finish(byte[] pixels)
    {
        glReadPixels(0,0,width,height,0x80E1,0x1401,pixels);
        Check();
    }

    internal void PumpMessages()
    {
        while(PeekMessageW(out var message,host,0,0,1))
            DispatchMessageW(ref message);
    }

    protected static void Check()
    {
        uint code=glGetError();
        if(code!=0)throw new InvalidOperationException($"GL error 0x{code:X}");
    }
    public void Dispose()
    {
        // This is the only context, no resources are shared with other windows.
        // Destroy it on its owning thread to release all shaders and buffers.
        if(context!=0){wglMakeCurrent(0,0);wglDeleteContext(context);context=0;}
        if(dc!=0){ReleaseDC(host,dc);dc=0;}
        if(host!=0){DestroyWindow(host);host=0;}
    }
}

internal sealed class ParticleGL : GlScene, IParticleRenderer
{
    private readonly int count;
    private static readonly string[] Patterns=["","uListen","uThink","uVoice","uGrid","uRows",
        "uBars","uEyes","uSpeak","uShed","uGlitch","uSleep"];

    internal ParticleGL(Grain[] cloud)
    {
        try
        {
            Link("ParticleVertex.glsl","ParticlePixel.glsl","aPos","aNor","aSeed","aKind");
            count=cloud.Length;
            UploadBuffer(cloud);
            int stride=Marshal.SizeOf<Grain>();
            for(uint j=0;j<4;j++)
            {
                gl.EnableVertexAttribArray(j);
                gl.VertexAttribPointer(j,j==3?1:3,0x1406,0,stride,(nint)(12*j));
            }
            Check();
        }
        catch{Dispose();throw;}
    }

    public void Draw(AgentFrame f, ParticleMotion m, byte[] pixels)
    {
        Begin(f.Width,f.Height,pixels);
        // GL reads from the lower left. Invert projection, never the pixel buffer.
        Send("uScale",new Vector2(2*f.Unit/f.Width,-2*f.Unit/f.Height));
        Send("uSize",f.Dot);
        Send("uTime",m.Time);
        Send("uAge",m.Age);
        Send("uBody",m.Body);
        Send("uHead",m.Head);
        Send("uRoll",m.Roll);
        Send("uPointer",m.Pointer);
        Send("uRipple",m.Ripple);
        Send("uLevel",m.Level);
        Send("uDensity",f.Density);
        Send("uLeft",f.Colors.Left);
        Send("uMiddle",f.Colors.Center);
        Send("uRight",f.Colors.Right);
        Send("uSpectrum",f.Colors.Spectrum?1f:0f);
        for(int i=1;i<Patterns.Length;i++)Send(Patterns[i],m.Weight[i]);
        glClear(0x4000);
        glDrawArrays(0,0,count);
        Finish(pixels);
    }
}

internal static class ParticleNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Message
    {
        internal nint Hwnd;
        internal uint Id;
        internal nuint WParam;
        internal nint LParam;
        internal uint Time;
        internal int X,Y;
        internal uint Private;
    }
    [DllImport("user32.dll",ExactSpelling=true)]
    internal static extern bool PeekMessageW(out Message message,nint window,uint min,uint max,uint remove);
    [DllImport("user32.dll",ExactSpelling=true)]
    internal static extern nint DispatchMessageW(ref Message message);
    [StructLayout(LayoutKind.Sequential)]
    internal struct PixelFormat
    {
        public ushort Size,Version;
        public uint Flags;
        public byte Type,ColorBits,RedBits,RedShift,GreenBits,GreenShift,BlueBits,BlueShift,
            AlphaBits,AlphaShift,Accum,AccumR,AccumG,AccumB,AccumA,Depth,Stencil,Aux,Layer,Reserved;
        public uint LayerMask,VisibleMask,DamageMask;
    }
    internal delegate uint Create();
    internal delegate uint ObjectId(uint kind);
    internal delegate void Unit(uint id);
    internal delegate void Pair(uint a,uint b);
    internal delegate void GetInt(uint id,uint key,out int result);
    internal delegate void Info(uint id,int max,out int size,StringBuilder log);
    internal delegate void SetSource(uint id,int count,ref nint source,nint sizes);
    internal delegate void BindAttr(uint program,uint index,[MarshalAs(UnmanagedType.LPStr)] string name);
    internal delegate int Location(uint program,[MarshalAs(UnmanagedType.LPStr)] string name);
    internal delegate void Scalar(int id,float a);
    internal delegate void PairF(int id,float a,float b);
    internal delegate void TripleF(int id,float a,float b,float c);
    internal delegate void DrawMany(uint type,int start,int vertices,int instances);
    internal delegate void Gen(int count,out uint id);
    internal delegate void Upload(uint target,nint bytes,nint pointer,uint mode);
    internal delegate void Format(uint index,int count,uint type,byte norm,int stride,nint offset);
    internal delegate void Store(uint target,uint format,int w,int h);
    internal delegate void Attach(uint group,uint slot,uint type,uint id);

    internal sealed class Gl
    {
        static T Load<T>(string name) where T:Delegate
        {
            nint ptr=wglGetProcAddress("gl"+name);
            if(ptr is 0 or 1 or 2 or 3 or -1)throw new NotSupportedException("GL "+name);
            return Marshal.GetDelegateForFunctionPointer<T>(ptr);
        }
        internal DrawMany Instanced => draw ??= Load<DrawMany>("DrawArraysInstanced");
        internal Pair Divisor => divide ??= Load<Pair>("VertexAttribDivisor");
        internal Unit DisableAttr => disable ??= Load<Unit>("DisableVertexAttribArray");
        DrawMany? draw;
        Pair? divide;
        Unit? disable;
        internal readonly Create CreateProgram=Load<Create>("CreateProgram");
        internal readonly ObjectId CreateShader=Load<ObjectId>("CreateShader"),CheckFramebufferStatus=Load<ObjectId>("CheckFramebufferStatus");
        internal readonly SetSource ShaderSource=Load<SetSource>("ShaderSource");
        internal readonly Unit CompileShader=Load<Unit>("CompileShader"),LinkProgram=Load<Unit>("LinkProgram"),
            UseProgram=Load<Unit>("UseProgram"),EnableVertexAttribArray=Load<Unit>("EnableVertexAttribArray");
        internal readonly GetInt GetShaderiv=Load<GetInt>("GetShaderiv"),GetProgramiv=Load<GetInt>("GetProgramiv");
        internal readonly Info GetShaderInfoLog=Load<Info>("GetShaderInfoLog"),GetProgramInfoLog=Load<Info>("GetProgramInfoLog");
        internal readonly Pair AttachShader=Load<Pair>("AttachShader"),BindBuffer=Load<Pair>("BindBuffer"),
            BindFramebuffer=Load<Pair>("BindFramebuffer"),BindRenderbuffer=Load<Pair>("BindRenderbuffer");
        internal readonly BindAttr BindAttribLocation=Load<BindAttr>("BindAttribLocation");
        internal readonly Location GetUniformLocation=Load<Location>("GetUniformLocation");
        internal readonly Scalar Uniform1f=Load<Scalar>("Uniform1f");
        internal readonly PairF Uniform2f=Load<PairF>("Uniform2f");
        internal readonly TripleF Uniform3f=Load<TripleF>("Uniform3f");
        internal readonly Gen GenBuffers=Load<Gen>("GenBuffers"),GenFramebuffers=Load<Gen>("GenFramebuffers"),
            GenRenderbuffers=Load<Gen>("GenRenderbuffers");
        internal readonly Upload BufferData=Load<Upload>("BufferData");
        internal readonly Format VertexAttribPointer=Load<Format>("VertexAttribPointer");
        internal readonly Store RenderbufferStorage=Load<Store>("RenderbufferStorage");
        internal readonly Attach FramebufferRenderbuffer=Load<Attach>("FramebufferRenderbuffer");
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    internal static extern nint CreateWindowExW(uint exStyle,string cls,string text,uint style,
        int x,int y,int width,int height,nint parent,nint menu,nint instance,nint data);
    [DllImport("user32.dll")]internal static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")]internal static extern int ReleaseDC(nint hwnd,nint dc);
    [DllImport("user32.dll")]internal static extern bool DestroyWindow(nint hwnd);
    [DllImport("gdi32.dll")]internal static extern int ChoosePixelFormat(nint dc,ref PixelFormat fmt);
    [DllImport("gdi32.dll")]internal static extern bool SetPixelFormat(nint dc,int format,ref PixelFormat fmt);
    [DllImport("opengl32.dll")]internal static extern nint wglCreateContext(nint dc);
    [DllImport("opengl32.dll")]internal static extern bool wglMakeCurrent(nint dc,nint context);
    [DllImport("opengl32.dll")]internal static extern bool wglDeleteContext(nint context);
    [DllImport("opengl32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]internal static extern nint wglGetProcAddress(string name);
    [DllImport("opengl32.dll")]internal static extern void glDisable(uint mode);
    [DllImport("opengl32.dll")]internal static extern void glDepthMask(byte enabled);
    [DllImport("opengl32.dll")]internal static extern void glGenTextures(int count,out uint id);
    [DllImport("opengl32.dll")]internal static extern void glBindTexture(uint target,uint id);
    [DllImport("opengl32.dll")]internal static extern void glTexParameteri(uint target,uint name,int value);
    [DllImport("opengl32.dll")]internal static extern void glCopyTexImage2D(uint target,int level,uint format,int x,int y,int width,int height,int border);
    [DllImport("opengl32.dll")]internal static extern void glEnable(uint mode);
    [DllImport("opengl32.dll")]internal static extern void glBlendFunc(uint src,uint dst);
    [DllImport("opengl32.dll")]internal static extern void glViewport(int x,int y,int width,int height);
    [DllImport("opengl32.dll")]internal static extern void glClearColor(float r,float g,float b,float a);
    [DllImport("opengl32.dll")]internal static extern void glClear(uint mask);
    [DllImport("opengl32.dll")]internal static extern uint glGetError();
    [DllImport("opengl32.dll")]internal static extern void glDrawArrays(uint type,int start,int count);
    [DllImport("opengl32.dll")]internal static extern void glReadPixels(int x,int y,int w,int h,uint format,uint type,[Out] byte[] pixels);
}
