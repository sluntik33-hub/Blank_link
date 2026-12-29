using System.Numerics;
using System.Runtime.InteropServices;
using static BlankLink.Client.ParticleNative;
using static System.MathF;

namespace BlankLink.Client;

internal interface IBeltRenderer : IDisposable
{
    void Draw(AgentFrame frame,BeltFrame belt,byte[] pixels);
}

internal sealed class BeltGL : GlScene, IBeltRenderer
{
    [StructLayout(LayoutKind.Sequential, Pack=4)]
    private readonly record struct Vertex(Vector3 Point,Vector3 Normal);
    private readonly record struct Batch(uint Mesh,uint Orbits,int Count,int Instances);
    private readonly List<Batch> batches=new();
    private readonly uint triangle,surface,moon,rock,dust,sand;
    private readonly int grains;

    internal BeltGL() : base(true)
    {
        try
        {
            triangle=Buffer(new float[]{-1,-1,3,-1,-1,3});
            // Cache the topography once. No noise volume or CPU copies per frame.
            Link("BeltQuad.glsl","BeltBake.glsl","aPoint");
            Resize(1536,768,0x881A);
            Send("uSize",new Vector2(1536,768));
            glDisable(0x0BE2);
            glDisable(0x0B71);
            Triangle();
            glGenTextures(1,out surface);
            glBindTexture(0x0DE1,surface);
            glCopyTexImage2D(0x0DE1,0,0x881A,0,0,1536,768,0);
            glTexParameteri(0x0DE1,0x2801,0x2601);
            glTexParameteri(0x0DE1,0x2800,0x2601);
            glTexParameteri(0x0DE1,0x2803,0x812F);
            Check();
            moon=Link("BeltQuad.glsl","BeltMoon.glsl","aPoint");
            rock=Link("BeltRockVertex.glsl","BeltRockPixel.glsl","position","normal","aOrbit","aSpin","aShape","aId");
            dust=Link("BeltSandVertex.glsl","BeltSandPixel.glsl","aOrbit","aTone");
            var model=BeltModel.Shared.Value;
            grains=model.Dust.Length;
            sand=Buffer(model.Dust);
            foreach(var group in model.Rocks.GroupBy(s=>(shape:(int)s.Id%BeltModel.ShapeCount,
                        lod:s.Size<.016f?0:s.Size<.045f?1:2)))
            {
                var mesh=Stone(group.Key.shape,group.Key.lod);
                var stones=group.ToArray();
                batches.Add(new(Buffer(mesh),Buffer(stones),mesh.Length,stones.Length));
            }
            Check();
        }
        catch{Dispose();throw;}
    }

    private uint Buffer<T>(T[] data) where T:unmanaged
    {
        gl.GenBuffers(1,out uint id);
        gl.BindBuffer(0x8892,id);
        UploadBuffer(data);
        return id;
    }

    private void Attribute(uint i,int size,int stride,int offset,uint divisor=0)
    {
        gl.EnableVertexAttribArray(i);
        gl.VertexAttribPointer(i,size,0x1406,0,stride,offset);
        gl.Divisor(i,divisor);
    }
    private void Triangle()
    {
        gl.BindBuffer(0x8892,triangle);
        Attribute(0,2,8,0);
        glDrawArrays(4,0,3);
    }

    public void Draw(AgentFrame f,BeltFrame b,byte[] pixels)
    {
        Begin(f.Width,f.Height,pixels);
        glDisable(0x0BE2);
        glEnable(0x0B71);
        glDepthMask(1);
        glClear(0x4100);
        Vector3 screen=new(f.Width,f.Height,BeltFrame.Unit(f.Width,f.Height));
        void Set(uint shader)
        {
            Use(shader);
            Send("uScreen",screen);
            Send("uTime",b.Time);
            Send("uWest",f.Colors.Left);
            Send("uEast",f.Colors.Right);
            Send("uAxisY",b.Y);
            if(shader==moon)return;
            Send("uAxisX",b.X);
            Send("uAxisZ",b.Z);
        }
        Set(moon);
        Triangle();
        Set(rock);
        Send("uPick",new Vector3(b.Pick,b.Growth,b.Spin));
        Send("uLoose",b.Loose);
        Send("uHighlight",b.Highlight);
        foreach(var batch in batches)
        {
            gl.BindBuffer(0x8892,batch.Mesh);
            Attribute(0,3,24,0);
            Attribute(1,3,24,12);
            gl.BindBuffer(0x8892,batch.Orbits);
            Attribute(2,4,52,0,1);
            Attribute(3,4,52,16,1);
            Attribute(4,4,52,32,1);
            Attribute(5,1,52,48,1);
            gl.Instanced(4,0,batch.Count,batch.Instances);
        }
        for(uint i=2;i<6;i++)gl.DisableAttr(i);
        Set(dust);
        Send("uHit",b.Impact);
        Send("uAge",b.ImpactAge);
        glEnable(0x0BE2);
        glDepthMask(0);
        gl.BindBuffer(0x8892,sand);
        Attribute(0,4,20,0);
        Attribute(1,1,20,16);
        glDrawArrays(0,0,grains);
        gl.DisableAttr(1);
        glDepthMask(1);
        Finish(pixels);
    }

    // Subdivision happens at load time. Keep sharp faces at the small end and
    // chipped edges for the large stones. Shared points use identical noise.
    private static Vertex[] Stone(int seed,int lod)
    {
        const float k=1.618034f;
        Vector3[] basePoints=[new(-1,k,0),new(1,k,0),new(-1,-k,0),new(1,-k,0),
            new(0,-1,k),new(0,1,k),new(0,-1,-k),new(0,1,-k),
            new(k,0,-1),new(k,0,1),new(-k,0,-1),new(-k,0,1)];
        int[] faces=[0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,
            10,7,6,7,1,8,3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1];
        var result=new List<Vertex>(60<<(2*lod));
        for(int i=0;i<basePoints.Length;i++)basePoints[i]=Vector3.Normalize(basePoints[i]);
        for(int i=0;i<faces.Length;i+=3)
            Face(basePoints[faces[i]],basePoints[faces[i+1]],basePoints[faces[i+2]],lod);
        return result.ToArray();

        Vector3 Chip(Vector3 p)
        {
            float t=seed*7.71f;
            float radius=.91f+.1f*Sin(4.1f*p.X+2.7f*p.Y+t)*Cos(3.2f*p.Z-t)
                +.08f*Sin(7*p.Y-3*p.X+5*p.Z+t)+.06f*Cos(13*p.X+9*p.Z-t);
            return p*radius;
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,int level)
        {
            if(level>0)
            {
                var ab=Vector3.Normalize(a+b);
                var bc=Vector3.Normalize(b+c);
                var ca=Vector3.Normalize(c+a);
                Face(a,ab,ca,level-1);Face(b,bc,ab,level-1);
                Face(c,ca,bc,level-1);Face(ab,bc,ca,level-1);
                return;
            }
            Vector3 x=Chip(a),y=Chip(b),z=Chip(c);
            var n=Vector3.Normalize(Vector3.Cross(y-x,z-x));
            if(Vector3.Dot(n,a)<0)n=-n;
            result.Add(new(x,Vector3.Lerp(n,a,.38f)));
            result.Add(new(y,Vector3.Lerp(n,b,.38f)));
            result.Add(new(z,Vector3.Lerp(n,c,.38f)));
        }
    }
}
