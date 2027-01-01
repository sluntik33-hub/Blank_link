using System.Windows;
using System.Windows.Media;
using static System.Math;
using static BlankLink.Client.PhotoMotion;

namespace BlankLink.Client;

internal sealed class PhotoLayer
{
    readonly record struct Seed(double U,double V,double Depth,double Phase,double Speed);
    readonly PhotoCue cue;
    readonly Seed[] seeds;
    readonly PhotoBrushes paint;
    readonly double x,y,w,h,rate,alpha;
    readonly Transform? beamAxis;
    readonly double beamLength;

    internal PhotoLayer(PhotoCue layer,int seed)
    {
        cue=layer;
        paint=new(layer);
        x=layer.X*PhotoStage.SceneWidth/100;
        y=layer.Y*PhotoStage.SceneHeight/100;
        w=layer.W*PhotoStage.SceneWidth/100;
        h=layer.H*PhotoStage.SceneHeight/100;
        rate=layer.Rate;
        alpha=layer.Strength;
        if(layer.Motion==Rays)
        {
            double angle=Atan2(h-y,w-x)*180/PI;
            var axis=new Matrix();
            axis.Rotate(angle);
            axis.Translate(x,y);
            beamAxis=new MatrixTransform(axis);
            beamAxis.Freeze();
            beamLength=Sqrt((w-x)*(w-x)+(h-y)*(h-y));
        }
        var random=new Random(seed);
        double N()=>random.NextDouble();
        seeds=new Seed[layer.Count];
        for(int i=0;i<seeds.Length;i++)
        {
            double depth=N();
            seeds[i]=new(N(),N(),depth*depth,Tau*N(),.72+.48*N());
        }
    }

    static double Loop(double t)=>t-Floor(t);
    static double Wave(double phase)=>.5+.5*Sin(phase);
    static double Fade(double u)=>Min(1,Min(u,1-u)*7);

    void Soft(DrawingContext dc,double px,double py,double rx,double ry,double intensity)
    {
        if(intensity < .015 || rx<=0 || ry<=0)return;
        dc.DrawRectangle(paint.Soft(intensity),null,new Rect(px-rx,py-ry,2*rx,2*ry));
    }

    void PointLight(DrawingContext dc,double px,double py,double size,double intensity)
    {
        if (intensity < .025)return;
        Soft(dc,px,py,size*5.2,size*5.2,intensity*.46);
        dc.DrawEllipse(paint.Ink(intensity),null,new Point(px,py),size,size);
    }

    void Flare(DrawingContext dc,double px,double py,double size,double intensity)
    {
        PointLight(dc,px,py,size,intensity);
        Soft(dc,px,py,size*12,size*.86,intensity*.75);
        Soft(dc,px,py,size*.86,size*7,intensity*.6);
    }

    internal void Draw(DrawingContext dc,double t)
    {
        if(beamAxis!=null)dc.PushTransform(beamAxis);
        for(int i=0;i<seeds.Length;i++)
        {
            var s=seeds[i];
            double d=s.Depth, f=s.Phase, time=t*s.Speed;
            double px=x+w*s.U, py=y+h*s.V;
            switch(cue.Motion)
            {
                case Fog:
                {
                    double u=Loop(i*.25+time*.033*rate);
                    double a=alpha*Fade(u)*(.73+.24*Sin(time*.7+f));
                    Soft(dc,x+w*(-.26+1.52*u),y+h*(.37+s.V*.29+.08*Sin(time*.39+f)),
                        Abs(w)*(.38+.24*d), Abs(h)*(.47+.25*Wave(f+time*.24)),a);
                    break;
                }
                case Glow:
                {
                    double pulse=.57+.28*Sin(time*rate*1.52+f)+.12*Sin(time*rate*2.83);
                    double r=.94+pulse*.15;
                    Soft(dc,x,y,w*r,h*r,alpha*pulse);
                    Soft(dc,x,y,w*.25,h*.25,alpha*pulse*.49);
                    break;
                }
                case Gleam:
                {
                    double u=Loop(.22+s.U*.56+t*rate*.184);
                    if(u>.75)break;
                    double k=u/.75;
                    double intensity=alpha*Sin(PI*k);
                    k=k*k*(3-2*k);
                    double cx=x+(w-x)*k, cy=y+(h-y)*k;
                    Flare(dc,cx,cy,1.8+1.2*intensity,intensity);
                    Soft(dc,cx,cy,47,44,intensity*.42);
                    break;
                }
                case Stars:
                {
                    double pulse=Wave(time*(1.55+d)+f);
                    double a=alpha*(.06+.94*pulse*pulse);
                    double r=.52+d*1.09;
                    if(d>.68)Flare(dc,px,py,r,a);
                    else PointLight(dc,px,py,r,a);
                    break;
                }
                case Dust:
                {
                    double u=Loop(s.V+time*rate*(.055+.045*d));
                    double cx=px+(8+15*d)*Sin(time*.74+f)+7*Cos(f+time*1.3);
                    double cy=y+h*(1-u)+6*Sin(time+f);
                    double a=Fade(u)*alpha*(.39+.61*Wave(time*2.1+f));
                    PointLight(dc,cx,cy,.65+1.64*d,a);
                    break;
                }
                case Snow:
                {
                    double u=Loop(s.V+time*(.095+.18*d));
                    double cx=x+w*Loop(s.U+.017*time)+12*Sin(time*1.22+f)+20*Sin(time*.51+f);
                    double cy=y+h*u+4*Cos(time+f);
                    double r=.7+2.25*d;
                    double a=Fade(u)*alpha*(.6+.38*Wave(f+time*1.4));
                    if(d>.71)Soft(dc,cx,cy,3*r,3*r,a);
                    dc.DrawEllipse(paint.Ink(a),null,new Point(cx,cy),r,r);
                    break;
                }
                case Rain:
                {
                    double u=Loop(s.V+time*(.88+.67*d));
                    double cx=x+w*Loop(s.U+u*rate),cy=y+h*u;
                    double len=9+20*d;
                    dc.DrawLine(paint.Stroke(alpha*(.48+.52*d)*Fade(u)),new Point(cx,cy),
                        new Point(cx+rate*len*w/h,cy+len));
                    break;
                }
                case Petals:
                {
                    double u=Loop(s.V+time*(.076+.096*d));
                    double bend=Sin(time*1.6+f);
                    double cx=x+w*Loop(s.U+rate*.39*u)+16*bend;
                    double cy=y+h*u+8*Sin(f+time*1.92);
                    double r=(2.7+6.6*d)*Fade(u);
                    double ry=r*(.22+.77*Abs(Cos(f+time*(1.8+d))));
                    if (r<.3) break;
                    int frame=(int)(16+f*16/Tau+time*2.8+1.9*bend);
                    dc.DrawImage(paint.Leaf(frame),new Rect(cx-r,cy-ry,2*r,2*ry));
                    break;
                }
                case Sparks:
                {
                    double u=Loop(s.V+time*(.16+.2*d));
                    double cy=y+h*(1-u*(1.47-.47*u));
                    double cx=px+u*(16+22*d)*Sin(f+time*1.94)+u*19;
                    double a=alpha*Fade(u)*(1-.63*u)*(.68+.32*Wave(f+time*12));
                    PointLight(dc,cx,cy,1+1.43*d,a);
                    dc.DrawLine(paint.Stroke(a*.86),new Point(cx,cy),new Point(cx-1,cy+3+d*4));
                    break;
                }
                case Water:
                {
                    double u=Loop(s.V+time*(.052+.044*d));
                    double phase=time*2.7+f+u*5;
                    double sparkle=Wave(phase);
                    double a=alpha*Fade(u)*(.1+.9*sparkle*sparkle)*(.66+.34*Cos(4*s.U));
                    double cx=px+(3+d*6)*Sin(time*1.1+f);
                    double cy=y+h*u+1.6*Sin(phase);
                    double r=(2.7+13*s.U+11*u)*(.4+.85*sparkle);
                    Soft(dc,cx,cy,r,1.3+2*u,a);
                    if (d>.63)Soft(dc,cx+r*.23,cy+3,r*.6,1.5,a*.68);
                    if (d>.8 && sparkle>.65)Flare(dc,cx,cy,1.1,a);
                    break;
                }
                case Orbit:
                {
                    double turn=Tau*s.U+time*(.32+d*.37);
                    double dx=w*Cos(turn)*(.92+d*.19);
                    double dy=h*Sin(turn)*(.91+d*.23);
                    double cx=x+dx*Cos(rate)-dy*Sin(rate);
                    double cy=y+dx*Sin(rate)+dy*Cos(rate);
                    double a=alpha*(.22+.78*Wave(turn+time*1.23));
                    PointLight(dc,cx,cy,.65+1.16*d,a);
                    break;
                }
                case Spray:
                {
                    double u=Loop(s.V+time*(.52+d*.61));
                    double cx=x+w*(.5+(s.U-.5)*(.57+.5*u))+3*Sin(f+time);
                    double cy=y+h*(.32*u+.68*u*u);
                    double a=alpha*Fade(u)*(.47+.41*d);
                    dc.DrawLine(paint.Stroke(a),new Point(cx,cy),new Point(cx+1,cy+5+9*u));
                    if(u>.6)Soft(dc,cx,cy,5+u*3,11+u*7,a);
                    break;
                }
                case Rays:
                {
                    double width=beamLength*(.032+d*.094);
                    double pos=beamLength*(.46+.09*s.V);
                    double offset=beamLength*(.36*s.U-.18+.065*Sin(time*.36+f));
                    Soft(dc,pos,offset,beamLength*.73,width,alpha*(.5+.47*Wave(f+time*.72)));
                    break;
                }
                case Tide:
                {
                    double along=(i+s.U)/seeds.Length;
                    double surge=time*.99+.9*Sin(along*6.4+t*.36);
                    double a=alpha*(.16+.84*Wave(1.7*surge+f));
                    double dx=w-x,dy=h-y,length=Max(1,Sqrt(dx*dx+dy*dy));
                    double lift=6*Sin(surge)+2*Sin(t*2+along*16)+s.V*4;
                    double cx=x+along*dx-lift*dy/length;
                    double cy=y+along*dy+lift*dx/length;
                    double k=(4+10*d)/length;
                    dc.DrawLine(paint.Stroke(a),new Point(cx,cy),new Point(cx+dx*k,cy+dy*k));
                    Soft(dc,cx,cy,7+7*d,4+d,a*.69);
                    break;
                }
            }
        }
        if(beamAxis!=null)dc.Pop();
    }
}
