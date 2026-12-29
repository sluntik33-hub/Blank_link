using System.Numerics;
using System.Runtime.InteropServices;
using static System.MathF;
using static BlankLink.Client.ParticleModel;

namespace BlankLink.Client;

[StructLayout(LayoutKind.Sequential, Pack=4)]
internal readonly record struct Boulder(Vector4 Orbit,Vector4 Spin,Vector4 Shape,float Id)
{
    internal float Radius=>Orbit.X;
    internal float Size=>Orbit.W;
    internal Vector3 Center(in BeltFrame frame)
    {
        float a=Orbit.Y+frame.Time*.24f*Pow(Radius,-1.5f);
        return frame.X*(Cos(a)*Radius)+frame.Y*Orbit.Z-frame.Z*(Sin(a)*Radius);
    }
}
[StructLayout(LayoutKind.Sequential, Pack=4)]
internal readonly record struct Sand(Vector4 Orbit,float Tone);

internal sealed class BeltModel
{
    internal static readonly Lazy<BeltModel> Shared=new(()=>new BeltModel());
    internal const float MinRadius=1.22f,MaxRadius=2.45f;
    internal const int ShapeCount=6;
    internal readonly Boulder[] Rocks;
    internal readonly Sand[] Dust;
    internal static float Density(float r)
    {
        float t=(r-MinRadius)/(MaxRadius-MinRadius);
        float a=(t-.38f)/.035f,b=(t-.63f)/.02f;
        return Smooth(0,.12f,t)*(1-Smooth(.72f,1,t))*(1-.45f*Exp(-a*a))*(1-.3f*Exp(-b*b));
    }

    private BeltModel()
    {
        var random=new Random(7);
        float Sample()=>random.NextSingle();
        float Gaussian()=>Sqrt(-2*Log(Max(.000001f,Sample())))*Cos(Tau*Sample());
        float Radius(bool dust=false)
        {
            float r=0;
            for(int j=0;j<40;j++)
            {
                r=dust?1.18f+Sample()*1.42f:MinRadius+Sample()*(MaxRadius-MinRadius);
                if(Sample()<Max(dust?.04f:0,Density(r)))break;
            }
            return r;
        }

        var clumps=Enumerable.Range(0,26).Select(_=>new Vector2(Radius(),Tau*Sample())).ToArray();
        Rocks=new Boulder[5200];
        for(int i=0;i<Rocks.Length;i++)
        {
            float r,phase;
            if(Sample()<.30f)
            {
                var c=clumps[random.Next(clumps.Length)];
                r=Math.Clamp(c.X+Gaussian()*.08f,1.14f,2.52f);
                phase=c.Y+Gaussian()*.22f;
            }
            else{r=Radius();phase=Tau*Sample();}
            float scale=.006f*Pow(1-Sample()*(1-Pow(.13f/.006f,-1.55f)),-1/1.55f);
            float h=Gaussian()*.13f*(.55f+.8f*(r-MinRadius)/(MaxRadius-MinRadius))*(scale>.05f?.5f:1);
            float rate=(.15f+Sample()*.9f)*(scale>.05f?.35f:1)*(Sample()<.5f?-1:1);
            float z=2*Sample()-1,a=Tau*Sample(),q=Sqrt(1-z*z);
            Rocks[i]=new(new(r,phase,h,scale),new(q*Cos(a),q*Sin(a),z,rate),
                new(1+Sample()*.6f,.55f+Sample()*.45f,.75f+Sample()*.35f,.5f+Sample()*.5f),i);
        }
        // Positive tones are orbiting dust, negative tones are fixed stars.
        Dust=new Sand[42_000+580];
        for(int i=0;i<42000;i++)
        {
            float r=Radius(true);
            float h=Gaussian()*.13f*(.7f+.9f*(r-MinRadius)/(MaxRadius-MinRadius));
            Dust[i]=new(new(r,Tau*Sample(),h,.003f+Sample()*Sample()*.012f),.35f+.65f*Sample());
        }
        for(int i=42000;i<Dust.Length;i++)
            Dust[i]=new(new(2*Sample()-1,2*Sample()-1,0,1+Sample()*.65f),-.08f-.55f*Pow(Sample(),6));
    }
}

// One orbit basis is shared by the GPU renderer, CPU fallback and hit tests.
internal readonly record struct BeltFrame(
    Vector3 X,Vector3 Y,Vector3 Z,float Time,int Pick,Vector3 Loose,float Growth,float Spin,
    Vector3 Impact,float ImpactAge,int Highlight=-1)
{
    internal const float Camera=9.8f;
    internal static float Unit(float w,float h)=>Min(w*.185f,h*.251f);
    internal static Vector2 Screen(Vector3 v)=>new Vector2(v.X,v.Y)*(Camera/(Camera-v.Z));
    internal static Vector3 Unproject(Vector2 p,float depth)=>new(p*(1-depth/Camera),depth);
    internal static BeltFrame Pose(float seconds,float tilt,Vector2 parallax)
    {
        var rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitX,parallax.Y*.08f)*
            Quaternion.CreateFromAxisAngle(Vector3.UnitY,-parallax.X*.13f)*
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ,PI/6)*
            Quaternion.CreateFromAxisAngle(Vector3.UnitX,(22+tilt)*PI/180);
        return new(Vector3.Transform(Vector3.UnitX,rotation),Vector3.Transform(Vector3.UnitY,rotation),
            Vector3.Transform(Vector3.UnitZ,rotation),seconds,-1,default,1,0,default,10);
    }

    internal int Hit(Vector2 p)
    {
        float score=float.PositiveInfinity;
        int best=-1;
        foreach(ref readonly var rock in BeltModel.Shared.Value.Rocks.AsSpan())
        {
            if(rock.Size<.016f || (rock.Id==Pick && Growth<1))continue;
            var center=rock.Center(this);
            Vector2 flat=Screen(center);
            if(flat.LengthSquared()<1.01f && center.Z<Sqrt(Max(0,1-flat.LengthSquared()))-rock.Size)continue;
            float radius=rock.Size*1.3f*Camera/(Camera-center.Z);
            float d=Vector2.Distance(p,flat);
            if(d>Max(radius*1.4f,.125f))continue;
            float distance=d/Max(radius,.04f)-5*rock.Size;
            if(distance<score){score=distance;best=(int)rock.Id;}
        }
        return best;
    }
}

internal sealed class BeltMotion
{
    float time,real,fling,tilt,age,rotation,impactAge=10;
    Vector2 parallax,previous,offset;
    Vector3 pos,velocity,hit;
    int index=-1;
    bool growing;
    internal bool Tracking {get;private set;}
    internal bool Holding=>Tracking&&index>=0&&!growing;
    internal float Tilt=>tilt;
    internal BeltFrame Frame {get;private set;}=BeltFrame.Pose(0,0,default);

    internal void Press(Vector2 point)
    {
        Tracking=true;
        previous=point;
        if(index>=0 && !growing && (BeltFrame.Screen(pos)-point).Length()<.2f)
        {
            offset=BeltFrame.Screen(pos)-point;velocity=default;age=0;return;
        }
        int found=Frame.Hit(point);
        if(found<0)
        {
            if(index>=0&&!growing){growing=true;age=0;}
            return;
        }
        index=found;
        var rock=BeltModel.Shared.Value.Rocks[index];
        pos=rock.Center(Frame);
        offset=BeltFrame.Screen(pos)-point;
        // Bring the picked stone in front without making it jump on screen.
        pos=BeltFrame.Unproject(point+offset,Max(1.13f,pos.Z));
        velocity=default;
        rotation=age=0;
        growing=false;
    }

    internal void Drag(Vector2 point,float seconds)
    {
        if(!Tracking)return;
        if(Holding)
        {
            var next=BeltFrame.Unproject(point+offset,pos.Z);
            var speed=(next-pos)/Math.Clamp(seconds,.007f,.08f);
            velocity=Vector3.Lerp(velocity,speed,.43f);
            if(velocity.Length()>16)velocity=Vector3.Normalize(velocity)*16;
            pos=next;
        }
        else
        {
            fling=Math.Clamp(fling+(point.X-previous.X)*36,-60,60);
            tilt=Math.Clamp(tilt-(point.Y-previous.Y)*9.5f,-16,16);
        }
        previous=point;
    }
    internal void Release()
    {
        if(Holding){velocity.Z-=1.4f;age=0;}
        Tracking=false;
    }
    internal void CancelGesture()
    {
        Tracking=growing=false;
        fling=0;
        index=-1;
        impactAge=10;
        Frame=BeltFrame.Pose(time,tilt,parallax);
    }

    internal BeltFrame Step(float dt,Vector2 cursor,bool inside)
    {
        dt=Math.Clamp(dt,0,.07f);
        real+=dt;time+=(1+fling)*dt;
        fling*=Exp(-dt*2.35f);
        if(!Tracking)tilt*=Exp(-dt*1.55f);
        var target=inside?Vector2.Clamp(cursor*.4f,-Vector2.One,Vector2.One):
            new Vector2(.35f*Sin(real*.11f)+.12f*Sin(real*.27f+1.7f),.25f*Sin(real*.15f+.6f));
        parallax=Vector2.Lerp(parallax,target,1-Exp(-dt*3.4f));
        impactAge+=dt;
        if(index>=0)
        {
            age+=dt;
            if(growing)
            {
                if(age>=2){index=-1;growing=false;}
            }
            else
            {
                rotation+=dt*1.48f;
                if(Holding)velocity*=Exp(-dt*5);
                else
                {
                    float d=Max(.3f,pos.LengthSquared());
                    velocity-=pos*(1.2f*dt/(d*Sqrt(d)));
                    pos+=velocity*dt;
                    if(pos.Length()<1.05f || Math.Abs(pos.X)>3.6f || Math.Abs(pos.Y)>2.7f || age>3.2f)
                    {
                        if(pos.Length()<1.05f){hit=pos;impactAge=0;}
                        age=0;growing=true;
                    }
                }
            }
        }
        Frame=BeltFrame.Pose(time,tilt,parallax) with{
            Pick=index,Loose=pos,Growth=index<0?1:growing?Smooth(.6f,2,age):-1,
            Spin=rotation,Impact=hit,ImpactAge=impactAge};
        if(inside&&!Tracking)
            Frame=Frame with {Highlight=Frame.Hit(cursor)};
        return Frame;
    }
}
