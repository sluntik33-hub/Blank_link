using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static BlankLink.Client.App;

namespace BlankLink.Client;

internal sealed partial class DownloadWindow
{
    // Test artwork only. Draw the pointer into the captured frames without ever
    // touching the hardware mouse or needing a visible desktop window.
    static readonly (int Frame,Point Position)[] Moves=[
        (0,new(241,171)),(27,new(421,175)),(45,new(421,175)),
        (66,new(355,42)),(83,new(355,42)),(111,new(52,142)),(128,new(52,142)),
        (154,new(103,377)),(171,new(103,377)),(193,new(254,470)),(209,new(254,470)),
        (237,new(444,242)),(253,new(444,242)),(277,new(241,171)),(292,new(241,171))];

    static Point PositionAt(int frame)
    {
        for(int i=1;i<Moves.Length;i++)
        {
            var a=Moves[i-1];var b=Moves[i];
            if(frame>b.Frame)continue;
            double u=(frame-a.Frame)/(double)(b.Frame-a.Frame);
            return a.Position+(b.Position-a.Position)*(u*u*(3-2*u));
        }
        return Moves[^1].Position;
    }
    static void CheckAngles()
    {
        var g=new PortraitGaze();
        var e=PortraitGaze.EyeLine;
        Vector2 At(Vector2 target)
        {
            for(int i=0;i<36;i++)g.Follow(target,1f/30,true);
            if(g.Turning)throw new Exception("Gaze did not settle");
            return g.Head;
        }
        Require(At(e)==Vector2.Zero,"Centre of the eye line faces forward");
        g.Follow(e+new Vector2(365,0),1f/30,true);
        Require(g.Eyes.X>g.Head.X && g.Head.X>0,"Eyes precede the head");
        var right=At(e+new Vector2(365,0));
        var left=At(e-new Vector2(365,0));
        Require(right.X>.7f && (left+right).Length()<.0001f,"Symmetric left and right gaze");
        Require(At(new(e.X,-120)).Y<-.32f && At(new(e.X,940)).Y>.32f,"Looks above and below image");
        var far=At(new(-3800,-1200));
        Require(far.X is > -1.1f and < -1f && far.Y<0,"Negative monitor coordinates, safe neck rotation");
        Require(At(new(-3800,-1200))==far,"No idle drift");
        var facialPoint=new Vector3(.1f,.2f,.45f);
        var pivot=new Vector3(0,.34f,0);
        Require(Math.Abs((g.Rotate(facialPoint,1,true)-pivot).Length()-(facialPoint-pivot).Length())<.00001f,
            "Rigid face through diagonal rotation");
        Require(g.Rotate(facialPoint,0,true)==facialPoint,"Shoulders stay fixed");
        g.Follow(new(230,189),.01f,false);
        Require(!g.Turning && g.Head==Vector2.Zero && g.Eyes==Vector2.Zero,"Reduced motion neutralises tracking");
        Require(ToCanvas(new(232,184),464,368)==ToCanvas(new(116,92),232,184),"Scaled figure uses local coordinates");
        Require(ToCanvas(new(-35,485),464,368)==new Vector2(-70,970),"Pointer remains valid outside the portrait");
    }

    internal static void CheckGaze(string mode,string folder)
    {
        CheckAngles();
        var scene=new DownloadWindow(true);
        var root=(FrameworkElement)scene.Content;
        var panel=(Grid)((Border)root).Child;
        var pointer=new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M1,1 L1,19 L5.55,14.4 L9.05,22.3 L12.55,20.7 L9.1,13.2 L15.6,13.2 Z"),
            Fill=Brushes.White,Stroke=Brushes.Black,StrokeThickness=1.28,StrokeLineJoin=PenLineJoin.Round,
            VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,
            IsHitTestVisible=false
        };
        var translate=new TranslateTransform();
        pointer.RenderTransform=translate;
        Grid.SetRowSpan(pointer,5);
        panel.Children.Add(pointer);
        try
        {
            root.Measure(new Size(482,570));
            root.Arrange(new Rect(0,0,482,570));
            root.UpdateLayout();
            scene.MarkComplete();
            scene.Paint(0,false);
            var fixedPixels=scene.portrait.Pixels.ToArray();
            int[] select=[0,12,30,45,66,83,97,111,128,154,171,193,209,221,237,253,277,292];
            bool animate=mode!="gaze-still";
            scene.RefreshHint(animate);
            Require(scene.Status.Text.Contains(animate?"Двигайте мышью":"Анимация отключена"),"Preview hint matches animation policy");
            for(int i=0;i<=Moves[^1].Frame;i++)
            {
                var point=PositionAt(i);
                var local=root.TranslatePoint(point,scene.Figure);
                scene.pointer=ToCanvas(local,scene.Figure.ActualWidth,scene.Figure.ActualHeight);
                translate.X=point.X-2;
                translate.Y=point.Y-2;
                scene.Paint((i+1)/30f,animate);
                if(!animate && !scene.portrait.Pixels.AsSpan().SequenceEqual(fixedPixels))
                    throw new Exception("Pointer changed reduced-motion frame");
                if(mode=="gaze-film" || select.Contains(i))
                    MotionChecks.Capture(root,482,570,Path.Combine(folder,$"gaze{i:D3}.png"));
            }
            if(!animate)Require(true,"Reduced-motion portrait unchanged for 293 samples");
            Require(!scene.timer.IsEnabled,"No background timer for off-screen captures");
            scene.pointer=ToCanvas(new(-450,80),464,368);
            for(int i=0;i<40;i++)scene.Paint(12+i/30f,animate);
            Require(!scene.portrait.Turning,"Turn stops when cursor is still");
            var settled=scene.portrait.Pixels.ToArray();
            scene.Paint(30,animate);
            Require(scene.portrait.Pixels.AsSpan().SequenceEqual(settled),"Same cursor, same image after a stalled download");
        }
        finally {scene.Close();}
    }
}
