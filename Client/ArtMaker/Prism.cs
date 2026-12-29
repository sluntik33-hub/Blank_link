using BlankLink.Client;

internal static partial class Art
{
    readonly record struct Cut(V N,float D);
    sealed class Crystal
    {
        internal readonly Cut[] Planes;
        internal readonly V Origin;
        internal readonly double Extent;
        internal readonly int Tint;
        internal Crystal(float x,float y,float length,float width,float yaw,float twist,int tint)
        {
            Origin=new V(x,y,0);
            Extent=(length+width)*.53;
            Tint=tint;
            var rot=Quaternion.CreateFromAxisAngle(V.UnitZ,(float)(yaw*PI/180))*
                    Quaternion.CreateFromAxisAngle(V.UnitY,-.147f)*
                    Quaternion.CreateFromAxisAngle(V.UnitX,twist);
            var cuts=new List<Cut>();
            void Plane(double a,double b,double c,float d)
            {
                V n=V.Normalize(new V((float)a,(float)b,(float)c));
                cuts.Add(new Cut(V.Transform(n,rot),d));
            }
            // Irregular six-sided quartz with a pointed end, truncated base and polished bevels.
            for(int j=0;j<6;j++)
            {
                double b=Cos(j*PI/3),c=Sin(j*PI/3);
                Plane(.035,b,c,width*.45f);
                Plane(.54,b,c,(length*.258f)*(1-.05f*(j%3)));
                Plane(-.94,b,c,length*.34f);
                Plane(.035,Cos((j+.5)*PI/3),Sin((j+.5)*PI/3),width*.509f);
            }
            Plane(-1,0,0,length*.45f);
            Planes=cuts.ToArray();
        }
        // Slab intersection with the convex cut, from either side.
        internal bool Hit(V p,V d,bool inside,out float time,out V normal)
        {
            float near=-1e8f,far=1e8f;
            V start=default,end=default;
            foreach(var plane in Planes)
            {
                float v=V.Dot(plane.N,d), depth=plane.D-V.Dot(p,plane.N);
                if(Abs(v)<1e-7f)
                {
                    if(depth<0){time=0;normal=default;return false;}
                    continue;
                }
                float t=depth/v;
                if(v<0 && t>near){near=t; start=plane.N;}
                if(v>0 && t<far){far=t;end=plane.N;}
                if(near>far){time=0;normal=default;return false;}
            }
            time=inside?far:near;
            normal=inside?-end:start;
            return time>0;
        }
    }

    static V Studio(V p,V d,int tint)
    {
        double u=.6*d.X+.8*d.Y+.0021*p.X-.0037*p.Y;
        double v=.6*d.Y-.8*d.X+.004*p.X;
        double w=d.Z-.002*p.Y;
        V a=tint==0?Rgb(0x43b5ff):tint==1?Rgb(0x995aff):Rgb(0xff79d0);
        V b=tint==0?Rgb(0x9357ff):tint==1?Rgb(0x5ef9ff):Rgb(0x795bff);
        var col=Rgb(0x120f3c)+Mul(a,.15+.46*G((v-.14)/.44))+Mul(b,.48*G((u+.3)/.72))+
            Mul(a,.8*G((w-.3)/.2));
        col+=Mul(White,.85*G((u-.47)/.062)+.88*G((u+.61)/.024)+2.5*G((u-.11)/.008));
        col+=Mul(b,.83*G((.2*u+v-.44)/.113)+.86*G((u+.95)/.037));
        col+=Mul(Rgb(0xffc7fe),.8*G((w+.2)/.085)+.49*G((v+.54)/.069));
        return col;
    }
    static V Ray(Crystal gem,V hit,V dir,V n,float index)
    {
        float c=-V.Dot(dir,n);
        float f=.09f+.91f*MathF.Pow(1-c,5);
        V reflected=Studio(hit,V.Reflect(dir,n),gem.Tint);
        V result=reflected*f;
        dir=V.Normalize((dir+n*c)/index-n*MathF.Sqrt(1-(1-c*c)/(index*index)));
        float weight=(1-f);
        for(int k=0;k<8;k++)
        {
            if(!gem.Hit(hit,dir,true,out float t,out n)) break;
            hit+=dir*t;
            weight*=MathF.Exp(-.0038f*t);
            c=Clamp(-V.Dot(dir,n),0,1);
            float det=1-index*index*(1-c*c);
            if(det>0)
            {
                var outRay=V.Normalize(index*(dir+n*c)-MathF.Sqrt(det)*n);
                f=.058f+.942f*MathF.Pow(1-MathF.Sqrt(det),5);
                result+=Studio(hit,outRay,gem.Tint)*weight*(1-f);
                weight*=f;
                if(weight<.019f) break;
            }
            dir=V.Reflect(dir,n);
        }
        return result+reflected*(weight*.19f);
    }

    static BitmapSource Gems(string name,params Crystal[] crystals)
    {
        var img=Pixels(640,430,(x,y)=>
        {
            foreach(var gem in crystals)
            {
                V eye=new V((float)x,(float)y,300)-gem.Origin;
                if(Abs(eye.X)>gem.Extent||Abs(eye.Y)>gem.Extent) continue;
                V dir=-V.UnitZ;
                if(!gem.Hit(eye,dir,false,out float dist,out V n))continue;
                V p=eye+dir*dist;
                var col=new V(Ray(gem,p,dir,n,1.486f).X,Ray(gem,p,dir,n,1.518f).Y,Ray(gem,p,dir,n,1.552f).Z);
                double near=100;
                foreach(var plane in gem.Planes)
                {
                    if(V.Dot(plane.N,n)>.999f)continue;
                    near=Min(near,(plane.D-V.Dot(p,plane.N))/
                        Max(.16,Len(plane.N.X-plane.N.Z*n.X/n.Z,plane.N.Y-plane.N.Z*n.Y/n.Z)));
                }
                col+=Mul(Rgb(0xdeecff),.67*G(near/.44)+.12*G(near/2.5));
                return(col,1d);
            }
            return(Black,0d);
        });
        if(name.Length>0)Export(name,img);
        return img;
    }

    static void Prism()
    {
        Canvas("Prism",dc=>
        {
            Base(dc,(x,y)=>
            {
                double d=.6*x+.8*y;
                double n=Noise(d/31,.001*x);
                var c=Rgb(0x100d22)+Mul(Rgb(0x6a38ff),.61*G(x/181,y/149))
                    +Mul(Rgb(0xce50e1),.47*G((x+143)/87,(y-25)/90))
                    +Mul(Rgb(0x528bff),.52*G((x-144)/93,(y+23)/115))
                    +Mul(Rgb(0x677bdf),n*n*G(d/129)*.27)+Mul(Rgb(0xafaaff),G((Len(x,y)-97)/38)*.33);
                if(Day)c=Mix(Rgb(0xe6e7ff),Mix(Rgb(0xc575f7),Rgb(0x7d89ff),S(-140,140,x)),
                    .53*G(x/226,y/158)+.23*n);
                return(c,Window(x,y,137,78)*S(1.09,.73,Len(x/355,y/249)));
            });
            Scatter(dc,830,353,0xeca3ff);
            var rng=new Random(14);
            for(int i=0;i<60;i++)
            {
                double x=rng.Next(-195,190),y=rng.Next(-95,95);
                dc.PushTransform(new TranslateTransform(x,y));
                dc.PushTransform(new RotateTransform(-37));
                Flare(dc,0,0,rng.Next(34,124),rng.NextDouble()*1.7+.23,x<0?0xff94ee:0x74d9ff,.12+.17*rng.NextDouble());
                dc.Pop();dc.Pop();
            }
        });
        if(Day)return;
        Gems("PrismFar",CrystalSpec.Far.Select(CrystalFrom).ToArray());
        Gems("PrismNear",CrystalSpec.Near.Select(CrystalFrom).ToArray());
    }

    static Crystal CrystalFrom(CrystalSpec g)=>new(g.X,g.Y,g.Length,g.Width,g.Yaw,g.Twist,g.Tint);

    static void Shards()
    {
        for(int i=0;i<CrystalSpec.All.Length;i++)
        {
            var g=CrystalSpec.All[i];
            var source=Gems("",CrystalFrom(g));
            int left=Max(0,320+g.X-g.Radius),top=Max(0,215+g.Y-g.Radius);
            int w=Min(640,320+g.X+g.Radius)-left;
            int h=Min(430,215+g.Y+g.Radius)-top;
            var bounds=new Int32Rect(2*left,2*top,2*w,2*h);
            Save("Crystal"+i,new CroppedBitmap(source,bounds));
            Save("Crystal"+i+"Rgb",new CroppedBitmap(Lighting("Prism",source,false),bounds));
        }
    }
}
