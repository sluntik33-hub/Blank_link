internal static partial class Art
{
    static void Orbit() => Canvas("Orbit",dc=>
    {
        Base(dc,(x,y)=>
        {
            double u=x*Cos(Tilt)+y*Sin(Tilt),v=-x*Sin(Tilt)+y*Cos(Tilt);
            double radius=Len(u,v);
            double haze=Fbm(u*.009+5.23,v*.013+7.86,7);
            double dust=Fbm(u*.033-14,v*.038+4,5);
            double cloud=G((v+10+87*(haze-.45))/63)*Pow(haze*1.6,2.1)*(.5+dust);
            var col=Rgb(0x080d1a)+ Mul(Rgb(0x244397),cloud*.84)+Mul(Rgb(0x163376),G(u/220,v/125));
            // Apparent optical depth and fine gaps of a tilted ring plane.
            double q=Len(u,v*2.39);
            double rnoise=.48+.31*Noise(q*.47,5)+.2*Sin(q*1.64);
            double band=(.08*S(130,236,q)*S(262,237,q)+.65*G((q-215)/12)+
                .33*G((q-202)/2.3)+.64*G((q-237)/2)+.32*G((q-187)/3.1)+.2*G((q-259)/.95))*
                (.82+.4*Sin(q*4)+.44*Sin(q*.8))*rnoise;
            col+=Mul(Rgb(0x70bfff),band*(.43+.58*Abs(u/200)));
            double halo=G((radius-100)/49)+.86*G((radius-106)/26);
            double a=Atan2(v,u);
            col+=Mul(Rgb(0x123799),halo*(.66+.36*Sin(a*3+4)));
            col+=Mul(Rgb(0x5178ee),G((radius-112)/15)*(.43+.31*Sin(a*2-.5)));
            double sun=G((x+87)/63,(y+76)/52);
            col+=Mul(Rgb(0x6ab5ff),sun*(.45+haze));
            col+=Mul(Rgb(0xaddfff),G((x+90)/28,(y+78)/19));
            if(Day)
            {
                col=Mix(Rgb(0xe7f0ff),Rgb(0x6399f5),Sat(.19*cloud+.6*G(u/214,v/141)));
                col+=Mul(Rgb(0x9fe0ff),.29*halo+.6*sun);
                col=Mix(col,Rgb(0x1b4ab3),band*.88);
            }
            return(col,Window(x,y)*S(1.09,.79,Len(u/354,v/251))*S(1.13,.77,Len(x/408,y/212)));
        });
        Scatter(dc,443,1240,0x6eaaff);
        foreach (var (radius,minor,alpha) in new[] {(276d,119d,.64),(245,102,.46),(176,154,.37),(219,92,.53)})
        {
            var ring=Poly(Enumerable.Range(0,421).Select(i=>Ring(i/420d*Tau,radius,minor)));
            Stroke(dc,ring,0x3c8dff,3.8,.12);
            Stroke(dc,ring,Day?0x1f53b4:0x92d6ff,.85,alpha);
        }
        // Cold limb and a glancing sunrise above the switch.
        Star(dc,-90,-77,6.6,0x91ceff,.98,2.82);
        Flare(dc,-90,-77,174,.85,0xb9edff,.94);
        Flare(dc,-90,-77,145,3.7,0x7be6ff,.72);
        Star(dc,175,88,2.5,0x80e5ff,.95);
        void Moon(double x,double y,int d,int hue,double angle)
        {
            Flare(dc,x,y,d*1.12,d*1.1,hue,.28);
            var moon=Pixels(d+2,d+2,(px,py)=>
            {
                double a=px*2/d,b=py*2/d,r=Len(a,b);
                double l=Sqrt(Max(0,1-r*r));
                double n=Fbm(a*4+10,(b+.2*a)*9+14,6);
                double sun=Cos(angle)*a+Sin(angle)*b-l*.24;
                var c=Mix(Rgb(0x050a18),Rgb(hue),S(-.02,.92,sun)*(.64+.55*n));
                c+=Mul(Rgb(0x80caff),G((r-1)/.113)*(.46+.42*sun));
                c+=Mul(White,Pow(Sat(sun),9)*(.72+n*.31));
                return(c,S(1.01,.98,r));
            });
            dc.DrawImage(moon,new Rect(x-d*.5-1,y-d*.5-1,d+2,d+2));
        }
        Moon(187,-111,48,0x4d83ec,2.74);
        Moon(-218,61,24,0x5d90f5,-.51);
        Moon(118,116,14,0x7396e5,-2.36);
        foreach(var (a,r,m) in new[] {(.69,276d,119d),(3.86,245d,102d),(2.3,219d,92d),(5.16,176d,154d)})
        {
            var q=Ring(a,r,m);
            Star(dc,q.X,q.Y,2.3,0x61bfff,.93);
        }
    });
}
