internal static partial class Art
{
    static void Circuit() => Canvas("Circuit",dc=>
    {
        Base(dc,(x,y)=>
        {
            double q=Len(x,y);
            double shade=Noise(x*.027,y*.027);
            double speckle=Hash((int)Floor(x*2),(int)Floor(y*2));
            double cross=G((R((x+y)/18)-.5)*25)+G((R((x-y)/18)-.5)*25);
            V c=Rgb(0x101217)+Mul(Rgb(0x191c23),.24*shade+.14*speckle+.16*cross);
            c+=Mul(Rgb(0xff5712),.21*G((q-103)/36)+.18*G((q-138)/5));
            if(Day)c=Mix(Rgb(0xe5edfc),Rgb(0xa6b2c5),.44*shade+.14*speckle+.11*cross+.4*G((q-131)/22));
            return(c,Window(x,y,95,59)*S(1.13,.77,Len(x/365,y/235)));
        });
        var rng=new Random(239);
        for(int i=-24;i<=24;i++)for(int j=-16;j<=16;j++)
        {
            double x=i*12,y=j*12,a=Window(x,y,110,85);
            if(a>0 && Len(x,y)>148)
                Dot(dc,x,y,.7,0xa7aeb7,a*(rng.NextDouble()*.22+.12));
        }
        // Chamfered traces fan out from an octagonal socket.
        for(int i=0;i<8;i++)
        {
            dc.PushTransform(new RotateTransform(i*45));
            for(int j=-4;j<=4;j++)
            {
                double d=8*j;
                double length=rng.Next(150,i%4==0 ? 259 : 178);
                var g=Poly([new(124,d),new(140,d),new(153,d+13*Sign(j)),new(length+12,d+13*Sign(j))]);
                Stroke(dc,g,Day?0xf9fcff:0x030406,5,.65);
                Stroke(dc,g,j==0?0xc3632b:0x788087,1.08,j==0?.56:.35);
                Dot(dc,length+12,d+13*Sign(j),2.2,0xa69f94,.45);
                Dot(dc,length+12,d+13*Sign(j),1.2,0x040608);
            }
            dc.Pop();
        }
        for(int i=0;i<8;i++)
        {
            var points=Wire(i);
            var p=Poly(points);
            Stroke(dc,p,Day?0xffefe0:0x0b0b0d,7,.94);
            for(int j=0;j<3;j++)
                Stroke(dc,p,0xff5600,18-5*j,.07+.031*j);
            var glow=new LinearGradientBrush(C(0xffaa57),C(0xff5d0e),i<4?0:180);
            glow.GradientStops.Clear();
            glow.GradientStops.Add(new GradientStop(C(0xff4400,0),0));
            glow.GradientStops.Add(new GradientStop(C(Day?0xd34500:0xff6420,.98),.31));
            glow.GradientStops.Add(new GradientStop(C(0xffc257),.77));
            glow.GradientStops.Add(new GradientStop(C(0xff5e00),1));
            Stroke(dc,p,glow,1.7);
            var node=points[1];
            Dot(dc,node.X,node.Y,5,0x161415);
            Dot(dc,node.X,node.Y,3.8,0xff7020);
            Dot(dc,node.X,node.Y,2.4,0x291913);
            Dot(dc,node.X,node.Y,1.23,0xffc580);
            Flare(dc,node.X,node.Y,18,18,0xff750e,.44);
        }
        void Chip(double x,double y,double rot)
        {
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new RotateTransform(rot));
            dc.DrawRoundedRectangle(Paint(0x030508),null,new(-13,-6,26,14),3,3);
            dc.DrawRoundedRectangle(Paint(0x282c33),new Pen(Paint(0x616267,.66),1),new(-11,-6.5,22,12),2,2);
            for(int i=0;i<5;i++)
                dc.DrawRoundedRectangle(Paint(i<=2?0xff7926:0x484544),null,new(-8+i*3.5,-3.3,1.78,5.7),.4,.4);
            dc.Pop();dc.Pop();
        }
        foreach(var (x,y) in new[]{(-237,-59),(-197,104),(213,65),(189,-112),(-197,-109),(231,-28)})
            Chip(x,y,0);
        // Counterbored black oxide plate, raised lip and recessed rivets.
        for(int k=0;k<8;k++)
        {
            dc.PushTransform(new RotateTransform(k*45));
            var face=Poly([new(-55,-139),new(55,-139),new(36,-91),new(-36,-91)],true);
            Stroke(dc,face,0x000000,6,.83);
            dc.DrawGeometry(new LinearGradientBrush(C(k<3?0x49474a:0x272730),C(0x070709),90),new Pen(Paint(0x636468),.88),face);
            dc.DrawLine(new Pen(Paint(0xc9c1b9,.65),.9),new(-50,-138),new(50,-138));
            for(int i=-5;i<=5;i++)
            {
                dc.DrawLine(new Pen(Paint(0x030507),3),new(i*5.2,-134),new(i*5.2-1,-128));
                dc.DrawLine(new Pen(Paint(Abs(i)<=2 ? 0xff7629:0x777579),1.46),new(i*5.2,-134),new(i*5.2-1,-128));
            }
            foreach(double x in new[]{-43,43})
            {
                Dot(dc,x,-129,4.7,0x080a0c);
                Dot(dc,x,-129.3,3.8,0x606063);
                Dot(dc,x,-128.8,3,0x39383a);
                dc.DrawLine(new Pen(Paint(0x0c0a08),1.45),new(x-1.6,-127.6),new(x+1.6,-130));
            }
            dc.Pop();
        }
    });
}
