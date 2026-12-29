using System.Numerics;
using System.Runtime.InteropServices;
using static System.MathF;

namespace BlankLink.Client;

// A native adaptation of the supplied Particle Agent. Coordinates are in head
// heights. One static vertex stream serves every pose and every animation.
[StructLayout(LayoutKind.Sequential, Pack=4)]
internal readonly struct Grain(Vector3 point, Vector3 normal, Vector3 seed, float eye)
{
    internal readonly Vector3 Point = point;
    internal readonly Vector3 Normal = normal;
    internal readonly Vector3 Seed = seed;
    internal readonly float Eye = eye;
}

internal static class ParticleModel
{
    internal const int Surface = 70_000, Eyes = 2_400;
    const float Lift = .05f;
    const int Steps = 600;
    const float Step = 2.1f / Steps;
    readonly record struct Section(float Rx, float Rz, float Center, float N);

    struct RandomStream(uint seed)
    {
        private uint state = seed;
        internal float Next()
        {
            unchecked
            {
                uint t = state += 0x6d2b79f5u;
                t = (t ^ (t >> 15)) * (1u | t);
                t ^= t + (t ^ (t >> 7)) * (61u | t);
                return ((t ^ (t >> 14)) >> 8) * (1f / 16777216);
            }
        }
        internal Vector3 Triple() => new(Next(), Next(), Next());
    }

    internal static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x-a)/(b-a), 0, 1);
        return t*t*(3-2*t);
    }

    private static float SmoothMax(float a, float b, float k)
    {
        float h = Max(k-Abs(a-b),0)/k;
        return Max(a,b) + h*h*k*.25f;
    }

    private static Section CrossSection(float y)
    {
        float t = (y-.5f)*2;
        float c = Sqrt(Max(0,1-t*t));
        float hx = .37f*c*(1+.3f*t), hz = .42f*c*(1+.2f*t);
        float bx=0, bz=0;
        if(y<.3f)
        {
            float slope=.16f+(-.1f-y)*1.9f;
            bx = -SmoothMax(-SmoothMax(.16f,slope,.16f),-1,.3f);
            bz = .16f+.14f*Smooth(-.1f,-.6f,y);
        }
        return new(SmoothMax(hx,bx,.03f),SmoothMax(hz,bz,.03f),
            -.03f+.07f*Smooth(-.1f,.25f,y),2+.6f*Smooth(-.15f,-.65f,y));
    }

    private static Vector3 Position(float y, float theta)
    {
        var shape = CrossSection(y);
        (float s,float c) = SinCos(theta);
        float e = 2 / shape.N;
        return new(shape.Rx * CopySign(Pow(Abs(c),e),c), y,
            shape.Center+shape.Rz*CopySign(Pow(Abs(s),e),s));
    }

    internal static Grain[] Create()
    {
        var grains = new Grain[Surface+Eyes];
        var random = new RandomStream(7);
        var noise = new RandomStream(0xBE62008);
        // Sampling by surface area keeps the shoulder tops and crown filled.
        float total = 0;
        Span<float> area = stackalloc float[Steps];
        for(int i=0;i<Steps;i++)
        {
            var a=CrossSection(1-i*Step);
            var b=CrossSection(1-(i+1)*Step);
            float slope=(b.Rx+b.Rz-a.Rx-a.Rz)*.5f;
            total+=(a.Rx+a.Rz+b.Rx+b.Rz)*Sqrt(Step*Step+slope*slope);
            area[i]=total;
        }
        const float epsilon=.004f;
        for(int i=0;i<Surface;i++)
        {
            int strip=area.BinarySearch(random.Next()*total);
            if(strip<0)strip=~strip;
            float y=1-(Min(strip,Steps-1)+random.Next())*Step;
            var section=CrossSection(y);
            float theta=0;
            for(int j=0;j<12;j++)
            {
                theta=random.Next()*Tau;
                (float s,float c)=SinCos(theta);
                float rx=section.Rx*s,rz=section.Rz*c;
                if(random.Next()*Max(section.Rx,section.Rz)<=Sqrt(rx*rx+rz*rz))break;
            }
            Vector3 p=Position(y,theta);
            Vector3 du=Position(y,theta+epsilon)-Position(y,theta-epsilon);
            Vector3 dv=Position(y+epsilon,theta)-Position(y-epsilon,theta);
            Vector3 n=Vector3.Cross(du,dv);
            n=n.LengthSquared()<1e-21f?Vector3.UnitY:Vector3.Normalize(n);
            if(Vector3.Dot(n,new Vector3(p.X,Max(0,y-.5f)+.05f,p.Z-section.Center))<0)n=-n;
            p.Y+=Lift;
            grains[i]=new(p,n,noise.Triple(),0);
        }
        random=new RandomStream(83);
        for(int i=Surface;i<grains.Length;i++)
        {
            float u,v;
            do { u=random.Next()*2-1;v=random.Next()*2-1; }
            while(Abs(v)>Pow(1-u*u,.7f));
            float x=(i%2==0?1:-1)*(.15f+u*.066f);
            float y=Lift+.47f+v*.02f+.012f*u;
            var q=CrossSection(y-Lift);
            float d=Pow(1-Pow(Min(.999f,Abs(x)/q.Rx),q.N),1/q.N);
            var p=new Vector3(x,y,q.Center+q.Rz*d+.006f);
            var n=Vector3.Normalize(new Vector3(x/(q.Rx*q.Rx),0,d/q.Rz));
            grains[i]=new(p,n,noise.Triple(),1);
        }
        return grains;
    }
}
