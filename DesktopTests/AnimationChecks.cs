using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Numerics;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static BlankLink.Client.App;

namespace BlankLink.Client;

public partial class MainWindow
{
    internal async Task CheckSceneLoad()
    {
        using var process=Process.GetCurrentProcess();
        async Task Measure(string name,SceneView view,bool idle)
        {
            await Task.Delay(idle?850:440);
            var start=process.TotalProcessorTime;
            int count=view.DrawnFrames;
            var clock=Stopwatch.StartNew();
            await Task.Delay(idle?1250:3200);
            double elapsed=clock.Elapsed.TotalSeconds;
            int frames=view.DrawnFrames-count;
            double cpu=(process.TotalProcessorTime-start).TotalSeconds*100/elapsed/Environment.ProcessorCount;
            process.Refresh();
            Console.WriteLine($"{name} | {frames} frames | {elapsed:F2} s | {frames/elapsed:F1} fps | {cpu:F2}% total CPU | WS {process.WorkingSet64/1048576d:F1} MiB | {SceneWorker.Count} worker(s) | handles {process.HandleCount} | managed {GC.GetTotalMemory(false)/1048576d:F1} MiB");
            Require(idle ? frames==0&&SceneWorker.Count==0 : frames>15 && SceneWorker.Count==1,name);
        }
        Console.WriteLine($"Logical processors {Environment.ProcessorCount}, hidden WPF window {Width}x{Height}");
        await Measure("Baseline",Agent,true);
        OpenSettings(true);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await WaitForScene();
        Agent.Present(true,true,AgentColors.From(edition,visualStyle));
        await Measure("Agent",Agent,false);
        Click(AnimateButton);
        await Measure("Agent pause",Agent,true);
        Click(AnimateButton);
        SceneBox.SelectedIndex=(int)VisualStyle.Asteroids;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await WaitForScene();
        Planet.Present(true,true,AgentColors.Lunar(edition));
        await Measure("Belt",Planet,false);
        Planet.Press(new(75,35));
        await Measure("Grab",Planet,false);
        Planet.Release();
        Width=1792;Height=1050;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await WaitForScene();
        await Measure("Belt large",Planet,false);
        WindowState=WindowState.Minimized;
        await Measure("Minimized",Planet,true);
        WindowState=WindowState.Normal;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await WaitForScene();
        Require(Planet.Ready,"restored after minimize");
        for(int i=0;i<18;i++)
        {
            if((i&1)==0)ShowAgent.IsChecked=true;
            else ShowBackground.IsChecked=true;
            await Task.Delay(55);
        }
        await WaitForScene();
        Require(Planet.Ready && !Agent.HasWorker,"fast scene changes discard old frames");
        Hide();
        await Measure("Hidden",Planet,true);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        await Measure("After collection in test",Planet,true);
    }

    internal static (int Id,Vector2 At) FrontStone(BeltFrame pose)
    {
        foreach(var rock in BeltModel.Shared.Value.Rocks.OrderByDescending(r=>r.Size))
        {
            var c=rock.Center(pose);
            var p=BeltFrame.Screen(c);
            if(c.Z>.25f && p.X>1 && p.Length()<2.3f && MathF.Abs(p.Y)<1.6f && pose.Hit(p)==(int)rock.Id)
                return ((int)rock.Id,p);
        }
        throw new InvalidOperationException("No visible stone");
    }

    private static void Physics()
    {
        var model=BeltModel.Shared.Value;
        Require(Marshal.SizeOf<Boulder>()==52 && Marshal.SizeOf<Sand>()==20 &&
            model.Rocks.Length==5200 && model.Dust.Length==42580,"instance layout and population");
        var motion=new BeltMotion();
        var (id,point)=FrontStone(motion.Frame);
        motion.Press(point);
        Require(motion.Holding && motion.Tracking,"a visible rock is selectable");
        var first=motion.Step(.016f,point,true);
        Require(first.Pick==id&&Vector2.Distance(BeltFrame.Screen(first.Loose),point)<.001f,"grab keeps projected position");
        var end=new Vector2(-1.3f,.6f);
        motion.Drag(end,.033f);
        var before=motion.Step(.016f,end,true);
        Require(before.Growth<0 && Vector2.Distance(BeltFrame.Screen(before.Loose),end)<.001f,"drag across the moon");
        motion.Release();
        Require(motion.Step(.03f,end,true).Loose.X<before.Loose.X,"throw keeps momentum");
        for(int i=0;i<155;i++)motion.Step(.04f,default,false);
        Require(!motion.Holding&&!motion.Tracking&&motion.Frame.Pick==-1,"orbit repopulates");

        (id,point)=FrontStone(motion.Frame);
        motion.Press(point);
        motion.Drag(Vector2.Zero,.025f);
        for(int i=0;i<90;i++)motion.Step(.03f,default,true);
        motion.Release();
        for(int i=0;i<8;i++)motion.Step(.025f,default,false);
        Require(motion.Frame.ImpactAge<.2f && motion.Frame.Growth==0,"drop on planet raises dust");
        for(int i=0;i<32;i++)motion.Step(.033f,default,false);
        Require(motion.Frame.Growth is >0 and <1,"new stone grows in orbit");
        for(int i=0;i<45;i++)motion.Step(.033f,default,false);
        var start=new Vector2(-2.5f,1.7f);
        motion.Press(start);
        Require(motion.Tracking&&!motion.Holding,"empty sky is not a rock");
        motion.Drag(start+new Vector2(1,-1.55f),.03f);
        var t=motion.Frame.Time;
        motion.Step(.033f,default,true);
        Require(motion.Tilt>8&&motion.Frame.Time-t>.25f,"tilt and spin");
        motion.Release();
        for(int i=0;i<130;i++)motion.Step(.04f,default,false);
        Require(MathF.Abs(motion.Tilt)<.01f,"tilt settles");
    }

    private async Task CheckAnimations(string? shots)
    {
        Physics();
        await WaitForScene();
        Require(SceneBox.Items.Count==6 && Zoom.GetFactor(DarkTheme)>1 && Zoom.GetFactor(AnimateButton)>1,
            "six scenes and subtle control feedback");
        Require(ShowAgent.IsChecked==true && Agent.IsVisible && Agent.Ready && !SceneStage.IsVisible,
            "settings opens directly on the particle agent");
        Save(this,shots,"SmallAgent");
        var captions=new HashSet<string>();
        for(int i=0;i<12;i++)
        {
            Require((int)mode==i && captions.Add(ModeName.Text) && ModeIndex.Text.StartsWith((i+1).ToString("00")),
                $"mode {i+1} and distinct label");
            Click(NextMode);
        }
        Require(mode==AgentMode.Idle,"next mode wraps");
        Click(PreviousMode);
        Require(mode==AgentMode.Asleep,"previous mode wraps");
        Click(NextMode);
        await WaitForScene();
        int frames=Agent.DrawnFrames;
        Agent.Present(true,true,AgentColors.From(edition,visualStyle));
        Agent.Follow(new(Agent.ActualWidth*.82,Agent.ActualHeight*.32));
        Require(Agent.Tracks&&Agent.Pointer.X>0 && Agent.Pointer.Y>0,"cursor coordinates at real size");
        Agent.Press(new(Agent.ActualWidth*.69,Agent.ActualHeight*.25));
        for(int i=0;i<80&&Agent.DrawnFrames<frames+4;i++)await Task.Delay(25);
        Require(Agent.Running && Agent.DrawnFrames>=frames+4,"live agent frames on WPF dispatcher");
        Agent.Follow(null);
        Require(!Agent.Tracks,"cursor exit resets tracking");
        Click(AnimateButton);
        await Task.Delay(200);
        frames=Agent.DrawnFrames;
        await Task.Delay(680);
        Require(paused && !Agent.Running && !Agent.HasWorker && frames==Agent.DrawnFrames,"pause releases context and freezes bitmap");
        Click(AnimateButton);
        var glyphs = new HashSet<ImageSource>();
        foreach(var (theme,button) in new[]{(Edition.Dark,DarkTheme),(Edition.Light,LightTheme),(Edition.Rgb,RgbTheme)})
        {
            button.IsChecked = true;
            for(int i=5; i>=0; i--)
            {
                var container = (ListBoxItem)SceneBox.ItemContainerGenerator.ContainerFromIndex(i);
                container.IsSelected = true;
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await WaitForScene();
                bool belt=i==5;
                Require(SceneBox.SelectedIndex==i && SceneBox.SelectedItems.Count==1 && PowerGlyph.Data==StyleInfo.All[i].Symbol &&
                    visualStyle==StyleInfo.All[i] && edition==theme && Zoom.GetFactor(container)>1 &&
                    (belt?Planet.Ready&&!DialAssembly.IsVisible&&Dial.Source==null:Dial.Source!=null&&glyphs.Add(Dial.Source)) &&
                    !Agent.IsVisible && ShowBackground.IsChecked==true && SceneStage.IsVisible,
                    $"theme {theme}, style {i+1}, correct isolated preview");
                if(belt&&theme==Edition.Dark)await CheckBelt(shots);
                if(i==2)CheckPrism(shots,theme);
            }
        }
        LightTheme.IsChecked = true;
        SceneBox.SelectedIndex = 3;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Save(this,shots,"SmallSettings");
        ShowAgent.IsChecked=true;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        ShowBackground.IsChecked=true;
        Require(!Agent.Running && !Agent.HasWorker && visualStyle.Id==VisualStyle.Polar,"switch panels while rendering");
        Click(AnimateButton);
        Require(paused && spinSpeed==0, "pause motion");
        Click(AnimateButton);
        Click(SettingsButton);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Require(!settingsOpen && Power.IsHitTestVisible && Profiles.IsVisible && visualStyle.Id==VisualStyle.Polar, "return to selected design");
        Save(this,shots,"SmallMain");
        SceneBox.SelectedIndex=5;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await WaitForScene();
        Require(Planet.Ready && DialAssembly.IsVisible && Power.IsHitTestVisible && !engine.Running,"moon and active main power button");
        Require(ArtBoard.InputHitTest(new Point(320,215)) is DependencyObject target && Power.IsAncestorOf(target),
            "center of moon dispatches to main button");
        Require(ArtBoard.InputHitTest(new Point(143,320))==Planet,"orbit remains interactive on main page");
        Save(this,shots,"SmallMoon");
        Click(SettingsButton);
        Require(ShowAgent.IsChecked==true && !Planet.Running && !Planet.HasWorker,"gear stops the ring when agent opens");
        Click(SettingsButton);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await WaitForScene();
        Planet.Present(true,true,AgentColors.Lunar(edition));
    }

    private async Task CheckBelt(string? shots)
    {
        Planet.Present(true,true,AgentColors.Lunar(edition));
        var (id,point)=FrontStone(Planet.Orbit.Frame);
        float unit=BeltFrame.Unit(640,430);
        Planet.Press(new(320+point.X*unit,215-point.Y*unit));
        Planet.MoveTo(new(121,89));
        Require(Planet.Orbit.Holding,"real scene coordinates map to rocks");
        int start=Planet.DrawnFrames;
        for(int i=0;i<80 && Planet.DrawnFrames<start+3;i++)await Task.Delay(25);
        Require(Planet.Running && Planet.DrawnFrames>=start+3 && Planet.Orbit.Frame.Pick==id,"live orbital frames");
        Save(this,shots,"Grab");
        Planet.Release();
        Click(AnimateButton);
        Require(!Planet.Running && !Planet.Orbit.Tracking && Planet.Orbit.Frame.Pick==-1 && !engine.Running,
            "pause during throw clears mouse state");
        Click(AnimateButton);
    }

    private void CheckPrism(string? shots,Edition theme)
    {
        Crystals.Present(Loose,true,theme==Edition.Rgb,true);
        Require(ArtBoard.InputHitTest(new Point(99,135))==Crystals && !Crystals.Detach(new(320,215)),
            "only exposed facets receive pointer input");
        Require(Crystals.Whole==19 && !Crystals.Detach(new(2,2)),"transparent pixels are not grabbable");
        Require(Crystals.Detach(new(99,135)) && Crystals.Holding && Crystals.InFlight==1 && Crystals.Whole==18,
            "hand lifts a visible facet");
        Crystals.DragTo(new(133,51),.066);
        Crystals.Advance(.03);
        if(theme==Edition.Dark) Save(this,shots,"Shard");
        Crystals.ReleaseFacet();
        Require(Crystals.Detach(new(170,216)),"next piece can detach while the first is falling");
        Crystals.DragTo(new(67,80),.042);
        Crystals.ReleaseFacet();
        Require(Loose.Children.Count==2 && Crystals.Whole==17 && Crystals.ClockRunning,"two independently flying fragments");
        for(int i=0;i<31;i++)Crystals.Advance(.034);
        Require(Crystals.Whole==17 && Loose.Children.Count==0 && Crystals.InFlight==2,"shards fall before regrowth ends");
        if(theme==Edition.Dark) Save(this,shots,"Growth");
        for(int i=0;i<30;i++)Crystals.Advance(.034);
        Require(Crystals.Whole==19 && Crystals.InFlight==0 && !Crystals.ClockRunning,"all original crystals regrow");
        Require(Crystals.Detach(new(99,135)),"regrown crystal is selectable again");
        Crystals.Present(Loose,true,theme==Edition.Rgb,false);
        Require(Crystals.Whole==19 && !Crystals.Holding && Loose.Children.Count==0 && !Crystals.ClockRunning,
            "interruption restores crystal and clears loose overlay");
    }
}
