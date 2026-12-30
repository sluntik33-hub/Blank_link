using System.Numerics;
using static System.MathF;

namespace BlankLink.Client;

// A sampled, closed loft. X is right, Y is up, +Z faces the viewer.
// The skull and neck overlap at the jaw instead of pinching into one oval.
internal static class PortraitSurface
{
    internal const int Count = 46_080;
    internal readonly record struct Sample(Vector3 Position,Vector3 Normal,float Noise,float Weight,float Joint);
    readonly record struct Ring(float Y,float Width,float Front,float Back,float Power=1);
    // Horizontal sections from chin to crown and from the ribcage to the neck.
    static readonly Ring[] Head = [
        new(.005f,0,.332f,.331f),new(.023f,.108f,.389f,.227f),new(.062f,.183f,.412f,.105f),
        new(.119f,.246f,.407f,-.044f,.95f),new(.19f,.314f,.402f,-.189f,.89f),
        new(.29f,.348f,.405f,-.35f,.86f),new(.419f,.388f,.41f,-.459f,.91f),
        new(.55f,.403f,.401f,-.525f,.94f),new(.64f,.398f,.43f,-.557f),
        new(.779f,.407f,.438f,-.554f),new(.901f,.393f,.412f,-.52f),
        new(1.013f,.345f,.349f,-.46f),new(1.11f,.256f,.241f,-.352f),
        new(1.166f,.161f,.123f,-.24f),new(1.191f,.084f,.036f,-.143f),
        new(1.2f,0,-.055f,-.055f)];
    static readonly Ring[] Torso = [
        new(-1.04f,1.28f,.47f,-.61f,.77f),new(-.8f,1.29f,.484f,-.61f,.77f),
        new(-.637f,1.238f,.44f,-.596f,.78f),new(-.545f,1.133f,.391f,-.553f,.8f),
        new(-.488f,.993f,.368f,-.54f,.82f),new(-.403f,.704f,.333f,-.51f,.87f),
        new(-.302f,.443f,.278f,-.447f,.93f),new(-.214f,.278f,.213f,-.374f),
        new(-.126f,.227f,.177f,-.351f),new(.017f,.216f,.141f,-.345f),
        new(.172f,.245f,.152f,-.365f),new(.34f,.282f,.182f,-.375f)];
    static float Cubic(float a,float b,float c,float d,float u)
        => b+.5f*u*(c-a+u*(2*a-5*b+4*c-d+u*(3*(b-c)+d-a)));
    static Ring Section(Ring[] rings,float q)
    {
        int i=Math.Min(rings.Length-2,(int)q);
        var a=rings[Math.Max(i-1,0)]; var b=rings[i]; var c=rings[i+1]; var d=rings[Math.Min(i+2,rings.Length-1)];
        float u=q-i;
        return new(Cubic(a.Y,b.Y,c.Y,d.Y,u),Cubic(a.Width,b.Width,c.Width,d.Width,u),
            Cubic(a.Front,b.Front,c.Front,d.Front,u),Cubic(a.Back,b.Back,c.Back,d.Back,u),
            Cubic(a.Power,b.Power,c.Power,d.Power,u));
    }
    static float Bell(float x,float y,float a,float b,float wx,float wy)
    {
        float dx=(x-a)/wx,dy=(y-b)/wy;
        return Exp(-dx*dx-dy*dy);
    }
    static float Relief(float x,float y)
    {
        // Orbital recess, brow and zygomatic arch.
        float d=-.046f*Bell(x,y,.173f,.54f,.113f,.069f)
              +.031f*Bell(x,y,.165f,.614f-.105f*x,.132f,.041f)
              +.038f*Bell(x,y,.223f,.429f,.109f,.089f)
              -.018f*Bell(x,y,.238f,.292f,.066f,.1f);
        d+=.012f*Bell(x,y,.166f,.528f,.067f,.028f)
          -.012f*Bell(x,y,.167f,.536f+.075f*x,.09f,.012f);
        // Nose bridge, tip and wings.
        d+=.072f*Bell(x,y,0,.467f,.057f,.14f)+.115f*Bell(x,y,0,.366f,.067f,.066f)
          +.039f*Bell(x,y,.065f,.343f,.039f,.034f)-.025f*Bell(x,y,.047f,.318f,.026f,.014f);
        // Philtrum, lips and chin, smoothed to read as a sculpture at icon size.
        float lip=.212f-.011f*Bell(x,y,.029f,.212f,.026f,.05f)-.042f*x;
        return d+.014f*Bell(x,y,0,.242f,.17f,.085f)+.021f*Bell(x,y,.033f,.232f,.08f,.026f)
              +.025f*Bell(x,y,0,.185f,.095f,.023f)-.021f*Bell(x,y,.045f,lip,.085f,.011f)
              -.012f*Bell(x,y,0,.138f,.091f,.018f)+.021f*Bell(x,y,0,.081f,.097f,.054f);
    }

    static Vector3 Position(int part,float t,float u)
    {
        if(part>=2)
        {
            // A rounded pinna, tilted backwards, recessed in the centre.
            float dy=Cos(t*PI), r=Sin(t*PI), a=r*Sin(u), b=r*Cos(u);
            return new((.388f+.061f*a+.02f*dy-.023f*Bell(b,dy,0,0,.56f,.59f))*(part==2?-1:1),
                .423f+.135f*dy,-.044f+.085f*b-.04f*dy);
        }
        var rings=part==0?Head:Torso;
        var s=Section(rings,t*(rings.Length-1));
        var (sn,cs)=SinCos(u);
        float x=s.Width*CopySign(Pow(Abs(sn),s.Power),sn);
        float y=s.Y;
        float z=(s.Front+s.Back)*.5f+(s.Front-s.Back)*.5f*CopySign(Pow(Abs(cs),s.Power),cs);
        float ax=Abs(x);
        if(cs>0)
        {
            if(part==0)z+=Relief(ax,y)*Math.Min(1,cs*2);
            else
            {
                float neck=.021f*Bell(ax,y,.174f+.27f*y,-.136f,.043f,.34f);
                float collar=-.57f+.235f*ax-.05f*Cos(4*ax);
                float bone=.038f*Bell(ax,y,.53f,collar,.48f,.044f);
                z+=cs*(neck+bone-.047f*Bell(ax,y,0,-.506f,.097f,.07f));
            }
        }
        return new(x,y,z);
    }

    // Sample the same curved surface as the facial particles so the glints
    // stay seated in their sockets in profile as well as straight on.
    internal static Vector3 EyePoint(float x,float y)
    {
        float low=6,high=8;
        for(int i=0;i<8;i++)
        {
            float q=(low+high)*.5f;
            if(Section(Head,q).Y<y)low=q;else high=q;
        }
        float row=(low+high)*.5f;
        var s=Section(Head,row);
        float angle=Asin(CopySign(Pow(Abs(x)/s.Width,1/s.Power),x));
        return Position(0,row/(Head.Length-1),angle);
    }

    static Vector3 Normal(int part,float t,float u)
    {
        const float h=.0006f;
        var a=Position(part,t,u+h)-Position(part,t,u-h);
        var b=Position(part,Math.Min(1,t+h),u)-Position(part,Math.Max(0,t-h),u);
        var n=Vector3.Cross(a,b);
        if(n.LengthSquared()<1e-18f)return t>.5f?Vector3.UnitY:-Vector3.UnitY;
        if(part==3)n=-n;
        return Vector3.Normalize(n);
    }
    readonly record struct Vertex(Vector3 P,Vector3 N);
    readonly record struct Triangle(Vertex A,Vertex B,Vertex C);

    internal static Sample[] Build()
    {
        var samples=new Sample[Count];
        var random=new Random(8739);
        int start=0;
        // Jittered, stratified area sampling avoids visible latitude bands.
        void Surface(int part,int rows,int columns,int count)
        {
            var mesh=new Vertex[rows+1,columns];
            for(int j=0;j<=rows;j++)
            for(int i=0;i<columns;i++)
            {
                float t=j/(float)rows, u=Tau*i/columns;
                mesh[j,i]=new(Position(part,t,u),Normal(part,t,u));
            }
            var triangles=new Triangle[2*rows*columns];
            var area=new float[triangles.Length];
            float total=0;
            int k=0;
            void Append(Vertex a,Vertex b,Vertex c)
            {
                total+=Vector3.Cross(b.P-a.P,c.P-a.P).Length();
                triangles[k]=new(a,b,c);area[k++]=total;
            }
            for(int j=0;j<rows;j++)
            for(int i=0;i<columns;i++)
            {
                int next=(i+1)%columns;
                var a=mesh[j,i];var b=mesh[j,next];var c=mesh[j+1,i];var d=mesh[j+1,next];
                Append(a,b,c);Append(c,b,d);
            }
            k=0;
            for(int i=0;i<count;i++)
            {
                float amount=(i+random.NextSingle())/count*total;
                while(k<area.Length-1 && area[k]<=amount)k++;
                var tri=triangles[k];
                float a=random.NextSingle(), b=random.NextSingle();
                if(a+b>1){a=1-a;b=1-b;}
                var pos=tri.A.P*(1-a-b)+tri.B.P*a+tri.C.P*b;
                var raw=tri.A.N*(1-a-b)+tri.B.N*a+tri.C.N*b;
                var normal=raw.LengthSquared()>1e-10f?Vector3.Normalize(raw):Vector3.UnitY;
                float noise=random.NextSingle();
                float weight=.42f+random.NextSingle()*.83f;
                if(part==1)
                {
                    float fade=Math.Clamp((pos.Y+1.018f)*2.34f,0,1);
                    weight*=fade*fade*(3-2*fade);
                    if(pos.Y>0 && pos.Z>.03f)weight*=Math.Clamp(1-pos.Y*7,0,1);
                }
                float joint=part==1?Math.Clamp((pos.Y+.34f)/.59f,0,1):1;
                joint=joint*joint*(3-2*joint);
                samples[start++]=new(pos+normal*((noise-.5f)*.006f),normal,noise,weight,joint);
            }
        }
        Surface(0,98,120,23_200);
        Surface(1,56,94,21_600);
        Surface(2,18,24,640);
        Surface(3,18,24,640);
        Array.Sort(samples,(a,b)=>(a.Position.Y+.09f*a.Noise).CompareTo(b.Position.Y+.09f*b.Noise));
        return samples;
    }
}
