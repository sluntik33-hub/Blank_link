using System.IO;
using System.Windows;
using static BlankLink.Client.App;

namespace BlankLink.Client;

internal sealed partial class DownloadWindow
{
    internal static void CaptureTest(string mode,string folder)
    {
        var scene=new DownloadWindow();
        bool motion=mode!="download-still";
        void Save(string id)=>MotionChecks.Capture((FrameworkElement)scene.Content,482,570,Path.Combine(folder,id+".png"));
        try
        {
            scene.Update((1048576,null));
            Require(scene.Percent.Text=="…" && scene.Status.Text.Contains("МБ") && scene.target==0,"Unknown length never fakes a percentage");
            scene.Paint(0,motion);
            Save("unknown");
            int[] select=[0,12,30,63,90,120,165,204,238,254,265];
            const long size=92L*1024*1024;
            int samples=0;
            for(int i=0;i<270;i++)
            {
                if(i<=240) scene.Update((size*i/240,size));
                if(i==240)Require(scene.Percent.Text=="99%" && scene.Status.Text.Contains("Проверка"),"Signature and extraction not reported as finished");
                if(i==243)scene.MarkComplete();
                scene.pointer=(i>=126 && i<=209)?new(456+280*MathF.Sin((i-126)*.065f),229+73*MathF.Sin((i-126)*.1f)):null;
                scene.Paint(i/30f,motion);
                if(mode=="download-film" || select.Contains(i)) Save($"update{i:D3}");
                if(i>=30 && i<=231 && scene.portrait.Incoming.All(x=>x>0))samples++;
            }
            Require(motion?samples==202:samples==0,"Trails enter from all four sides or are completely off");
            Require(scene.portrait.Origins.All(v=>v==PortraitSurface.Count/4),"All four origin counts are identical");
            Require(scene.portrait.Settled==PortraitSurface.Count && !scene.portrait.InFlight,"All destinations reached");
            Require(scene.Percent.Text=="100%" && scene.Status.Text=="Загружено","Verified download shown as complete");
            scene.Update((97,100));
            Require(scene.Percent.Text=="100%" && scene.target==1,"Queued transfer callbacks cannot revert completion");
            Require(!scene.timer.IsEnabled,"No live timer when hidden");
            var burst=new UpdatePortrait();
            burst.Render(0,1,null,motion);
            Require(motion ? burst.InFlight : burst.Settled==PortraitSurface.Count,"Instant transfer honors motion settings");
            burst.Render(.38f,1,null,motion);
            Require(motion ? burst.Incoming.All(x=>x>20) : burst.Incoming.Sum()==0,"Burst distribution maintained");
            burst.Render(1.09f,1,null,motion);
            Require(!burst.InFlight && burst.Settled==PortraitSurface.Count,"Burst finishes before dismissal");
        }
        finally {scene.Close();}
    }
}
