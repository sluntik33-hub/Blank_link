internal static partial class Art
{
    // All five profiles use the same physical centre and activation radius.
    // Azimuth and radius address a turned section through a different material.
    static void Dials()
    {
        foreach(string name in new[]{"Orbit","Circuit","Prism","Polar","Flow"})
        {
            Canvas(name+"Dial",dc=>
            {
                var img=Pixels(302,302,(x,y)=>
                {
                    double r=Len(x,y), a=Atan2(y,x);
                    double k=Pow(.5+.5*Cos(a*2+1.32),4);
                    double brushed=Noise(r*2,Sin(a*3));
                    double grain=Hash((int)Floor(x*2),(int)Floor(y*2));
                    double gloss=.5+.5*Cos(a+2.01);
                    double d=name switch{"Circuit"=>120,"Prism"=>111,"Polar"=>118,"Flow"=>108,_=>105};
                    if(r>d+.24)
                    {
                        double reach=name=="Circuit"?11:name=="Orbit"?7:24;
                        double shadow=G(Max(0,Len(x,y-8)-d)/reach);
                        return(Rgb(0x070b1e),.44*shadow*S(151,133,r));
                    }
                    double ring(double radius,double spread)=>G((r-radius)/spread);
                    double star(double radius,double angle,double len,double width)
                        =>G(2*Sin(.5*(a-angle))/len,(r-radius)/width);
                    V Metal(int cold,int light,double strength)
                    {
                        double h=.5+.25*Cos(6*a-.74)+.185*Cos(10*a+.8)+.065*Cos(18*a);
                        return Mix(Rgb(cold),Rgb(light),strength*Sat((h-.28)*1.48)+brushed*.065);
                    }

                    V c;
                    if(name=="Circuit")
                    {
                        c=Metal(0x151519,0x737576,.87);
                        c=Mix(c,Rgb(0x05070a),S(119,117.8,r));
                        c+=Mul(Rgb(0xb9c6d9),ring(119.3,.52)*(.21+.65*gloss));
                        if(r<116.9)
                        {
                            double ridge=Pow(.5+.5*Cos(a*140),2);
                            c=Mix(Rgb(0x040608),Rgb(0x92979e),(.26+.34*gloss+.22*k)*ridge);
                            if(r>115.5||r<111)c=Metal(0x242427,0xaeadab,.75);
                            if(r<109)c=Rgb(0x0b090a)+Mul(Rgb(0xff4311),.23*ring(102,5));
                            if(r<105.3)c=Metal(0x181417,0x63544f,.83);
                            if(r<103.5)c=Rgb(0x100b09);
                            if(r<101)c=Rgb(0xf76113);
                            if(r<99)c=Rgb(0x18100d);
                            if(r<96)
                            {
                                c=Mix(Rgb(0xffab42),Rgb(0xfd5717),S(-96,85,y+x*.21));
                                c+=Mul(Rgb(0xffc448),.18*G((x+44)/69,(y+87)/72));
                                c+=Mul(White,.023*(grain-.5)+.011*(brushed-.5));
                                c=Mix(c,Rgb(0xb52f07),S(89,96,r)*(.18+.65*(1-gloss)));
                                c+=Mul(Rgb(0xfff7ce),ring(94,.8)*.62*gloss+ring(91,.55)*.34);
                                c+=Mul(Rgb(0xff8c10),.54*ring(95,.83)*(1-gloss));
                            }
                            c+=Mul(Rgb(0xff5500),ring(100,3.98)*.19);
                        }
                    }
                    else if(name=="Prism")
                    {
                        double facet=R(a*28/Tau+.25);
                        c=Mix(Rgb(0x7444f6),Rgb(0x6bbdff),.5+.5*Sin(a*4));
                        c=Mix(c,Rgb(0xff9af5),.5+.5*Sin(7*a+.5));
                        c=Mix(c,White,.26+.61*facet*facet+.18*Sin(a*3.4));
                        if(r<105)c=Metal(0x51329d,0xcfeeef,.82);
                        if(r<102)c=Mix(Rgb(0x876bdf),Rgb(0xffe6fc),.3+.7*gloss);
                        if(r<98)
                        {
                            c=Mix(Rgb(0xfbfaff),Rgb(0xc3b5ff),S(-85,99,y+x*.24));
                            c+=Mul(Rgb(0x3c9fff),.25*G((x-89)/65,(y+6)/89));
                            c+=Mul(Rgb(0xffa4ef),.26*G((x+75)/46,(y-63)/42));
                            c+=Mul(White,.15*S(.39,.34,Len((x+46)/334,(y+145)/354)));
                            c=Mix(c,Rgb(0x9477f2),.53*S(84,98,r)*(1-gloss));
                        }
                        c+=Mul(White,ring(110,.85)*.73+ring(98,1)*.86+ring(103,1.5)*.49+
                           star(98,-2.16,.33,6)*.61+star(97,.94,.37,4)*.68);
                    }
                    else if(name=="Polar")
                    {
                        c=Metal(0x151f38,0xc4e4e6,.99);
                        c+=Mul(White,ring(117,.67)*gloss);
                        if(r<114)c=Mix(Rgb(0x06121f),Rgb(0x1d3d4b),gloss);
                        if(r<101)c=Rgb(0x081725);
                        if(r<98)
                        {
                            c=Mix(Rgb(0x0e3c4d),Rgb(0x050e22),S(-99,54,y));
                            c+=Mul(Rgb(0x31ffdf),.39*G((x+53)/92,(y+107)/57));
                            double high=61+14*Sin(x*.061)+22*(Fbm(x*.068,3.62)-.52);
                            c+=Mul(Rgb(0x167b9d),.5*G((y-high)/26)*S(high+1,high-1,y));
                            c+=Mul(Rgb(0x4eedeb),.56*ring(97,13)*(.15+.73*k));
                            c+=Mul(Rgb(0x95e3ff),.15*S(.47,.46,Len((x+35)/409,(y+146)/313)));
                        }
                        c+=Mul(Rgb(0x72ffeb),ring(99,.86)*.87+ring(95,.45)*.37);
                        c+=Mul(White,star(97,-2.17,.27,2.4)*.86);
                    }
                    else if(name=="Flow")
                    {
                        V warm=Mix(Rgb(0xff8862),Rgb(0xf62c78),.54+.46*Sin(4*a+1));
                        V heat=Mix(warm,Rgb(0xa846ed),.5+.5*Sin(a*2+2));
                        c=Mix(Rgb(0x0a0712),Rgb(0x330d29),.72*G((y+78)/75,x/136));
                        c+=Mul(heat,ring(109,16)*(.35+.16*Sin(3*a+5)));
                        double bend=2.7*Sin(3*a+.26)+1.78*Sin(7*a);
                        c+=Mul(heat,ring(101+bend,3.8)*.94+ring(104,1)*1.2+ring(98-bend,1.16)*.76);
                        c+=Mul(Rgb(0xffe7c7),ring(101+bend,.77)*.95+ring(96+bend,.44)*.67);
                        c+=Mul(heat,G(x/102,(y-104)/21)*.57);
                        c+=Mul(Rgb(0xffb7cc),G((x+32)/93,(y+91+.006*Sq(x+18))/14)*.37);
                        c+=Mul(Rgb(0xf584aa),.12*S(.44,.43,Len((x+21)/317,(y+161)/325)));
                        c+=Mul(White,star(103,-2.36,.29,5)*1.07+star(101,.81,.19,4)*.78);
                    }
                    else
                    {
                        double air=Fbm(.054*x,.069*y,5);
                        c=Mix(Rgb(0x030615),Rgb(0x10213e),.7*G((x+26)/114,(y+79)/59));
                        c+=Mul(Rgb(0x287afa),Pow(r/105,5)*(.13+.72*gloss)*(.46+.57*air));
                        c+=Mul(Rgb(0x2479ff),ring(108,11)*(.27+.6*gloss));
                        c+=Mul(Rgb(0x85e2ff),ring(104,2.3)*(.64+.46*gloss));
                        c+=Mul(White,ring(104,.9)*(.39+.61*gloss)+star(105,-2.5,.23,10));
                        c+=Mul(Rgb(0x538efa),.52*star(102,1.4,.51,11));
                        c+=Mul(Rgb(0x69beff),.22*ring(94,.54));
                    }
                    return(c,1d);
                });
                dc.DrawImage(img,new Rect(-151,-151,302,302));
                if(name=="Polar")
                {
                    for(int i=0;i<120;i++)
                    {
                        dc.PushTransform(new RotateTransform(i*3));
                        if(i%30==0)
                            dc.DrawGeometry(Paint(0xa4fff6),null,Poly([new(-4,-112),new(4,-112),new(0,-102)],true));
                        else
                            dc.DrawLine(new Pen(Paint(0xc1faff,i%5==0?.97:.47),i%5==0?1.57:.84),new(0,-111),new(0,i%5==0?-103:-107));
                        dc.Pop();
                    }
                }
            },302,302);
        }
    }
}
