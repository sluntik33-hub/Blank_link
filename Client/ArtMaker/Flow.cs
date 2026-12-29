internal static partial class Art
{
    static void Flow()=> Canvas("Flow",dc=>
    {
        Base(dc,(x,y)=>
        {
            double f=(x+331)/662.0;
            V c=Rgb(0x100b1f);
            if(Day)c=Rgb(0xf8f2ff);
            for(int i=0;i<3;i++)
            {
                double d=y-Fibre(f,i,0).Y;
                double n=Fbm(x/48+4,d/34,4)+.24;
                double shine=G(d/57)*n;
                V strand=Rgb(i==0?0xf41357:i==1?0x4127cc:0x9d1c9d);
                c=Day?Mix(c,strand,shine*.34):c+Mul(strand,shine*.46);
            }
            if(!Day)c+=Mul(Rgb(0xe54465),G((Len(x,y)-97)/38)*.33);
            return(c,Window(x,y,104,57)*S(1.11,.76,Len(x/400,y/246)));
        });
        var rng=new Random(9348);
        Scatter(dc,111,232,0xff85bf);
        for(int row=2;row>=0;row--)
        {
            int[] colors=row switch
            {
                0=>[0xff294e,0xff8144,0xffc48c,0xff315f,0xfa479e,0xff2a51],
                1=>[0x9652ff,0xd66dfc,0xce72ff,0x775eff,0x9a41ff,0xfd55c0],
                _=>[0xe442ff,0xff335b,0xff4fe9,0x985aff,0xff1a68,0x944fff]
            };
            for(int j=0;j<93;j++)
            {
                double f=2*j/92d-1;
                double offset=(rng.NextDouble()-.5)*.021;
                double power=(j%11==0? .97: .18+.55*rng.NextDouble())*(row==0?1:row==1?.86:.67);
                int tone=colors[rng.Next(colors.Length)];
                double thickness=j%11==0?1.18:.34+.58*rng.NextDouble();
                var g=Poly(Enumerable.Range(0,200).Select(k=>Fibre(k/199d,row,f+offset)));
                LinearGradientBrush Dye(double a,int c)
                {
                    var b=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,0)};
                    b.GradientStops.Add(new GradientStop(C(c,0),0));
                    b.GradientStops.Add(new GradientStop(C(c,a*.61),.106));
                    b.GradientStops.Add(new GradientStop(C(c,a),.23));
                    b.GradientStops.Add(new GradientStop(C(c,a*.53),.52));
                    b.GradientStops.Add(new GradientStop(C(c,a),.75));
                    b.GradientStops.Add(new GradientStop(C(c,a*.51),.904));
                    b.GradientStops.Add(new GradientStop(C(c,0),1));
                    b.Freeze();
                    return b;
                }
                if(j%11==0)
                {
                    Stroke(dc,g,Dye(.15,tone),9);
                    Stroke(dc,g,Dye(.25,tone),4);
                }
                Stroke(dc,g,Dye(power,tone),thickness);
                if(j%11==0)Stroke(dc,g,Dye(.73,0xffe6d6),.42);
                for(int k=0;k<3;k++)
                {
                    var p=Fibre(.055+rng.NextDouble()*.89,row,f+offset);
                    double a=Window(p.X,p.Y)*power;
                    if(j%13==0 && k==2) Star(dc,p.X,p.Y,1.56,tone,a);
                    else Dot(dc,p.X,p.Y,.44+rng.NextDouble()*.76,0xffefee,a);
                }
            }
        }
    });
}
