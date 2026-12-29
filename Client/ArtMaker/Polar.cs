internal static partial class Art
{
    static double Crest(double x,int ridge)
    {
        double z=Fbm(x/49,179.6+ridge*3,8)-.493;
        double rough=(Fbm(x*.096+4,ridge+13.5,6)-.48)*12;
        double hill= ridge switch
        {
            0 => 26 - 39*G((x+87)/60)-26*G((x-115)/88),
            1 => 51 - 103*G((x+189)/63)-85*G((x-196)/69)-37*G((x-118)/47),
            2 => 77 - 67*G((x+263)/68)-60*G((x-261)/80),
            _ => 95 - 46*G((x+283)/94)-57*G((x-306)/102)
        };
        return hill+z*(ridge==1?70:38)+rough;
    }
    static V Mountain(double x,double y,int ridge,double v)
    {
        double i=ridge*23.78;
        double u=x+v*Sin(x*.02+i)*.22;
        double n=Fbm(u*.07+v*.035+i,v*.029,7);
        double slope=Crest(x+1.5,ridge)-Crest(x-1.5,ridge);
        double detail=Fbm(u*.14-v*.12+i,v*.06,5);
        double exposure=.48+.185*slope+(n-.49)*2.1;
        V sky=Mix(Rgb(0x23598c),Rgb(0x78baff),S(110,20,v));
        V c= Mix(Rgb(ridge==0?0x194979:ridge==1?0x153871:ridge==2?0x0c244e:0x071832),
            Rgb(0x050c21),Sat(exposure)*.62);
        if(ridge<3)
        {
            double snow=S(.56,.73,n*.6+detail*.32+.27*exposure+S(38,0,v)*.21);
            V ice=Mix(sky,Rgb(0xc0f7ff),S(.1,1.3,exposure));
            c=Mix(c,ice,snow*(ridge==0?.58:ridge==2?.29:.92)*S(118,7,v));
        }
        c+=Mul(Rgb(0x4ab7fb),S(63,103,y)*(3-ridge)*.09);
        return c;
    }
    static V Aurora(double x,double y)
    {
        double xx=x+.17*y;
        V col=Black;
        for(int i=0;i<3;i++)
        {
            double u=xx+i*91;
            double edge=-53-54*i+29*Sin(u*.015+i*.51)+13*Sin(u*.036+i*3)+
                22*(Noise(u*.022+21,9.3*i)-.5);
            double h=edge-y;
            double ray=.48+.43*Noise(u*.068,3.8)+.31*Noise(u*.27,3+i)+.12*Noise(u*1.3,14);
            double a=G((x+(i==0?93:i==1?-132:17))/206)*(.56+.44*Noise(u*.025+17.6,i*1.78));
            double lit=(S(-19,6,h)*G((h-7)/(71-10*i))+.6*G((h-2)/11))*ray*a*(1.34-.18*i);
            V color=Mix(Rgb(0x28fad1),Rgb(0x6461f8),S(3,62,h+7*i));
            col+=Mul(color,lit);
        }
        return col;
    }
    static void Polar()
    {
        double[] tops=Enumerable.Range(0,1281).Select(j=>Min(Crest((j-640)/2d,0),Crest((j-640)/2d,1))).ToArray();
        Canvas("Polar",dc=>
        {
            Base(dc,(x,y)=>
            {
                bool water=y>95;
                double n=Noise(x*.046+44,y*.53)-.5;
                double yy=water?95-(y-95)*1.62+n*(y-89)*.62:y;
                double xx=water?x+5*n:x;
                double glow=G(yy/75);
                V c=Mix(Rgb(0x080f28),Rgb(0x206698),S(-188,23,yy));
                c+=Mul(Rgb(0x4cc4e8),.54*glow*G(xx/246));
                c+=Mul(Rgb(0x1345bb),G((yy+104)/131)*Fbm(xx*.019,yy*.024,4)*.54);
                if(Day)
                {
                    c=Mix(Rgb(0x8dbdff),Rgb(0xffe6da),S(-112,35,yy));
                    c+=Mul(Rgb(0xacf3ff),.29*G((xx+96)/240,(yy+144)/76));
                }
                if(water)c+=Aurora(xx,yy);
                for(int r=3;r>=0;r--)
                {
                    double v=yy-Crest(xx,r);
                    if(v<0)continue;
                    c=Mountain(xx,yy,r,v);
                    if(Day)c=Mix(c,Rgb(0x84b9ee),.21+.08*(3-r));
                    break;
                }
                if(water)
                {
                    double streak=.66+.54*Noise(x*.045+9.3,y*2.7)+.09*n;
                    c=Mul(c,streak*.73)+Mul(Rgb(0x2483cb),.25*streak);
                    c+=Mul(Rgb(0x5bddf4),G((y-95)/2.2)*.24+G(x/62)*G((y-135)/68)*streak*.64);
                    if(Day)c=Mix(c,Rgb(0x87ceeb),.42);
                }
                return(c,Window(x,y,120,68)*S(1.11,.76,Len(x/418,y/244)));
            });
            Scatter(dc,756,476,0x83ddff,-73);
            var rng=new Random(140);
            // Distant pines and narrow shorelines.
            for(int i=0;i<530;i++)
            {
                double x=rng.Next(-275,275),y=Min(91,Crest(x,3)+3);
                double k=rng.NextDouble()*4.4+1;
                double a=Window(x,y,131,75)*S(78,133,Abs(x));
                var g=Poly([new(x-k*.48,y+4),new(x,y-k*2),new(x+k*.5,y+4)],true);
                dc.DrawGeometry(Paint(0x06102a,a*.95),null,g);
            }
            for(int i=0;i<276;i++)
            {
                double x=rng.Next(-277,277), y=rng.NextDouble()*72+95;
                double alpha=Window(x,y)*.44*G(x/162);
                dc.DrawLine(new Pen(Paint(0xa1ffe6,rng.NextDouble()*alpha),.57),new(x,y),new(x+rng.Next(3,28),y));
            }
        });
        if(Day)return;
        var sky=Pixels(640,430,(x,y)=>
        {
            V color=Aurora(x,y);
            double high=tops[Clamp((int)((x+320)*2),0,1280)];
            double a=Sat(Max(color.X,Max(color.Y,color.Z))/255);
            if(a<.003)return(Black,0d);
            return(Mul(color,1/a),a*S(high-5,high-50,y)*Window(x,y,98,61));
        });
        Export("Curtain",sky);
    }
}
