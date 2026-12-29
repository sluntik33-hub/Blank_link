using System.Numerics;
using static System.MathF;
using static BlankLink.Client.ParticleModel;

namespace BlankLink.Client;

// Portable path for basic display drivers and remote desktops. It shares the
// poses, cursor model, orbital elements and hit testing with the GPU version.
internal abstract class SoftwareScene : IDisposable
{
    protected int width,height;
    protected byte[] pixels=[];
    protected void Begin(AgentFrame f,byte[] buffer)
    {
        width=f.Width;height=f.Height;
        pixels=buffer;
        Array.Clear(buffer);
    }
    protected void Blend(int index,Vector3 c,float alpha)
    {
        int i=index*4;
        float a=Math.Clamp(alpha,0,1);
        float k=1-a;
        pixels[i]=(byte)(pixels[i]*k+255*c.Z*a+.5f);
        pixels[i+1]=(byte)(pixels[i+1]*k+255*c.Y*a+.5f);
        pixels[i+2]=(byte)(pixels[i+2]*k+255*c.X*a+.5f);
        pixels[i+3]=(byte)(pixels[i+3]*k+255*a+.5f);
    }
    public void Dispose()=>pixels=[];
}

internal sealed class ParticleCpu(Grain[] cloud) : SoftwareScene, IParticleRenderer
{
    public void Draw(AgentFrame f,ParticleMotion m,byte[] buffer)
    {
        Begin(f,buffer);
        var pivot=new Vector3(0,.07f,0);
        var head=Matrix4x4.CreateRotationY(m.Head.X)*Matrix4x4.CreateRotationX(m.Head.Y)*Matrix4x4.CreateRotationZ(m.Roll);
        var body=Matrix4x4.CreateRotationY(m.Body.X)*Matrix4x4.CreateRotationX(m.Body.Y);
        var cursor=new Vector2(m.Pointer.X,m.Pointer.Y);
        float t=m.Time;
        float unit=f.Unit;
        float brightness=Math.Clamp(unit/115,.48f,1.9f);
        for(int i=0;i<cloud.Length;i+=2)
        {
            ref readonly Grain g=ref cloud[i];
            if(g.Eye>0 && f.Mode!=AgentMode.Reading)continue;
            var p=g.Point;
            float bend=Smooth(0,.35f,p.Y);
            var n=Vector3.TransformNormal(Vector3.Lerp(g.Normal,Vector3.TransformNormal(g.Normal,head),bend),body);
            p=Vector3.Transform(Vector3.Lerp(p,Vector3.Transform(p-pivot,head)+pivot,bend),body);
            float light=.06f+1.15f*(1-Abs(n.Z))*(1-Abs(n.Z));
            float sun=Max(0,-.43f*n.X+.73f*n.Y+.49f*n.Z);
            float edge=Max(0,-.86f*n.Y+.49f*n.Z);
            light+=.5f*sun*sun+.68f*edge*edge*edge;
            float wave=Sin(18*p.Y-4*t);
            switch(f.Mode)
            {
                case AgentMode.Listening:light+=bend*.16f;break;
                case AgentMode.Thinking:light+=Max(0,wave-.7f)*2;break;
                case AgentMode.Voice:light+=Max(0,Sin(23*Abs(p.X)-t*6))*m.Level;break;
                case AgentMode.Research:
                    if(Abs(Sin(p.Y*22))>.93f || Abs(Sin(13*p.X+t))>.95f)light+=.73f;break;
                case AgentMode.Review:
                    if(p.Y*14-Floor(p.Y*14)<.3f && p.Y>1.15f-2.4f*Min(1,t*.28f%1/.6f))light+=.48f;break;
                case AgentMode.Analyse:if(p.Y<.45f+.55f*Sin(t+Floor(p.X*8)))light+=.36f;break;
                case AgentMode.Reading:if(g.Eye>0)light+=.87f;break;
                case AgentMode.Speaking:
                    if(Abs(g.Point.X)<.18f && Abs(g.Point.Y-.35f)<(.02f+.04f*m.Level)*Abs(Sin(g.Point.X*46+t*9)))light+=1;
                    break;
                case AgentMode.Streaming:
                    if(g.Seed.X<.32f && p.Y>.18f && Abs(p.X)>.1f)
                    {
                        float trip=(t*.25f+g.Seed.Y)%1;
                        p.X+=Sign(p.X)*trip*(.55f+g.Seed.Z);
                        p.Y+=trip*trip*.32f;light=Max(.5f,light)*(1-trip);
                    }
                    break;
                case AgentMode.Error:p.X+=.09f*Sin(Floor(p.Y*16)*12.6f+Floor(t*7));break;
                case AgentMode.Asleep:light*=.35f+.13f*Sin(t*1.2f);break;
            }
            p.X+=.006f*Sin(t*(g.Seed.X+.5f)+g.Seed.Y*Tau);
            p.Y+=.006f*Cos(t*(g.Seed.Y+.45f)+g.Seed.Z*Tau);
            if(m.Ripple.X<1)
            {
                float d=Vector3.Distance(g.Point,new(0,.55f,.35f))-1.7f*m.Ripple.X;
                float crest=Exp(-d*d*64-m.Ripple.X*2.2f);
                p+=n*(crest*.05f);light+=crest;
            }
            if(m.Age<1.6f)p=Vector3.Lerp(p,(g.Seed-new Vector3(.5f))*5,Exp(-4*m.Age)*Cos(4*m.Age));
            Vector2 s=new Vector2(p.X,p.Y)*(5/(5-p.Z));
            var away=s-cursor;
            float proximity=Exp(-14*away.LengthSquared())*m.Pointer.Z;
            s+=away*(proximity*.09f/Max(.001f,away.Length()));
            float x=width*.5f+unit*s.X,y=height*.521f-unit*s.Y;
            if(x<0||x>=width-1||y<0||y>=height-1)continue;
            float a=(light+proximity*.4f)*brightness*(.1f+.9f*Smooth(-.2f,.15f,n.Z))*Smooth(-1,-.3f,g.Point.Y);
            if(a<.018f)continue;
            float sweep=s.X+.27f*s.Y+(f.Colors.Spectrum?.15f*Sin(t*.52f+g.Seed.Y):0);
            var color=Vector3.Lerp(f.Colors.Center,sweep<0?f.Colors.Left:f.Colors.Right,Smooth(0,.59f,Abs(sweep)));
            int ix=(int)x,iy=(int)y,index=iy*width+ix;
            float dx=x-ix,dy=y-iy;
            a*=1.6f;
            Blend(index,color,a*(1-dx)*(1-dy));Blend(index+1,color,a*dx*(1-dy));
            Blend(index+width,color,a*(1-dx)*dy);Blend(index+width+1,color,a*dx*dy);
        }
    }
}

internal sealed class BeltCpu : SoftwareScene,IBeltRenderer
{
    // Cache a low-resolution normal map for the slowly rotating moon.
    const int Columns=512,Rows=256;
    static readonly Lazy<Vector3[]> map=new(Surface);
    static readonly Vector3 light=new(-.74408f,.62435f,.23745f);
    private float[] depth=[];
    private Vector3[] tint=[];
    private float unit;
    private static Vector3[] Surface()
    {
        var random=new Random(7);
        var relief=new float[Columns*Rows];
        for(int i=0;i<relief.Length;i++)relief[i]=.15f*random.NextSingle();
        for(int i=0;i<1500;i++)
        {
            int x=random.Next(Columns),y=random.Next(Rows);
            float r=1.5f+Pow(random.NextSingle(),6)*10;
            int edge=(int)(r*1.45f);
            for(int j=-edge;j<=edge;j++)for(int k=-edge;k<=edge;k++)
            {
                if((uint)(y+j)>=Rows)continue;
                float d=Sqrt(j*j+k*k)/r;
                if(d>1.45f)continue;
                int index=(y+j)*Columns+((x+k)&(Columns-1));
                relief[index]+=r*(.065f*Exp(-32*(d-1)*(d-1))-.112f*Smooth(1,.4f,d));
            }
        }
        Vector3[] normals=new Vector3[relief.Length];
        for(int j=0;j<Rows;j++)for(int k=0;k<Columns;k++)
        {
            int index=j*Columns+k;
            float du=relief[j*Columns+((k+1)%Columns)]-relief[index];
            float dv=relief[Math.Min(index+Columns,relief.Length-1)]-relief[index];
            normals[index]=Vector3.Normalize(new Vector3(du,-dv,1));
        }
        return normals;
    }
    public void Draw(AgentFrame f,BeltFrame b,byte[] buffer)
    {
        Begin(f,buffer);
        if(depth.Length!=width*height)depth=new float[width*height];
        if(tint.Length!=width)tint=new Vector3[width];
        Array.Fill(depth,-20);
        for(int k=0;k<width;k++)tint[k]=Vector3.Lerp(f.Colors.Left,f.Colors.Right,Smooth(.15f,.84f,k/(float)width));
        unit=BeltFrame.Unit(width,height);
        int half=(int)Ceiling(unit);
        var normals=map.Value;
        for(int y=-half;y<=half;y++)for(int x=-half;x<=half;x++)
        {
            float xx=x/unit,yy=-y/unit,d=xx*xx+yy*yy;
            if(d>=1)continue;
            float z=Sqrt(1-d);
            int k=(int)((Atan2(z,xx)+b.Time*.018f)*Columns/Tau)&(Columns-1);
            int j=Math.Clamp((int)((Asin(yy)/PI+.5f)*Rows),0,Rows-1);
            Vector3 n=new(xx,yy,z);
            Vector3 across=Vector3.Normalize(new Vector3(z,0,-xx));
            var grain=normals[j*Columns+k];
            var normal=grain.Z*n+grain.X*across+grain.Y*Vector3.Cross(n,across);
            float lum=Max(0,Vector3.Dot(normal,light))*Smooth(-.06f,.16f,Vector3.Dot(n,light));
            int i=(height/2+y)*width+width/2+x;
            depth[i]=z;
            Blend(i,tint[width/2+x],1-Exp(-lum*2.4f));
        }

        foreach(ref readonly var rock in BeltModel.Shared.Value.Rocks.AsSpan())
        {
            bool picked=rock.Id==b.Pick;
            bool free=picked && b.Growth<0;
            Vector3 v=free?b.Loose:rock.Center(b);
            float size=rock.Size*(picked&&!free?b.Growth:1);
            float emphasis=free?.65f:rock.Id==b.Highlight?1:0;
            size*=free?1.18f:1+emphasis*.095f;
            if(size<=0)continue;
            var center=BeltFrame.Screen(v)*unit;
            float radius=Max(.6f,size*unit/(1-v.Z/BeltFrame.Camera));
            int cx=(int)(width*.5f+center.X),cy=(int)(height*.5f-center.Y);
            int range=(int)Ceiling(radius);
            if(cx<-range||cx>=width+range||cy<-range||cy>=height+range)continue;
            float angle=rock.Orbit.Y+b.Time*rock.Spin.W+(free?b.Spin:0);
            float tone=rock.Shape.W*Shadow(v);
            for(int y=-range;y<=range;y++)for(int x=-range;x<=range;x++)
            {
                if((uint)(cx+x)>=width||(uint)(cy+y)>=height)continue;
                float nx=x/radius,ny=-y/radius;
                float d=nx*nx+ny*ny*(1.15f+.45f*Sin(angle));
                if(radius>1.5f)d+=.17f*Sin(angle+nx*5-ny*2)+.08f*Cos(angle+nx*9+ny*5);
                if(d>1)continue;
                float z=Sqrt(1-d);
                int i=(cy+y)*width+cx+x;
                if(depth[i]>v.Z+z*size)continue;
                depth[i]=v.Z+z*size;
                float a=Max(0,nx*light.X+ny*light.Y+z*light.Z+.29f*Sin(angle+nx*9+ny*6)*Cos(ny*11-nx*7)+.11f*Sin(ny*14+nx*15+angle));
                pixels[i*4]=pixels[i*4+1]=pixels[i*4+2]=pixels[i*4+3]=0;
                Blend(i,tint[cx+x],a*tone*1.5f+emphasis*(.19f+.32f*d));
            }
        }
        var dust=BeltModel.Shared.Value.Dust;
        for(int j=0;j<dust.Length;j+=2)
        {
            var g=dust[j];
            if(g.Tone<0)continue;
            float r=g.Orbit.X,a=g.Orbit.Y+b.Time*.24f/(r*Sqrt(r));
            var v=b.X*(Cos(a)*r)+b.Y*g.Orbit.Z-b.Z*(Sin(a)*r);
            var flat=BeltFrame.Screen(v)*unit;
            int x=(int)(width*.5f+flat.X),y=(int)(height*.5f-flat.Y);
            if((uint)x>=width || (uint)y>=height)continue;
            int i=y*width+x;
            if(depth[i]<v.Z)Blend(i,tint[x],g.Tone*Shadow(v)*Min(1,unit*g.Orbit.W));
        }
    }

    private static float Shadow(Vector3 p)
    {
        float a=Min(0,Vector3.Dot(p,light));
        return Smooth(.94f,1.08f,p.LengthSquared()-a*a);
    }
}
