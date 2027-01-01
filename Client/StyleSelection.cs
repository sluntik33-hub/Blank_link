using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace BlankLink.Client;

public partial class MainWindow
{
    private StyleInfo visualStyle=StyleInfo.All[0];
    private bool paused;
    private static readonly Geometry PauseIcon=Geometry.Parse("M2,1 H6 V15 H2 Z M10,1 H14 V15 H10 Z");
    private static readonly Geometry PlayIcon=Geometry.Parse("M3,1 L15,8 L3,15 Z");

    private void SceneChosen(object sender,SelectionChangedEventArgs args)
    {
        if(IsPhotoMode || SceneBox.SelectedItem is not StyleInfo choice || visualStyle==choice)return;
        visualStyle=choice;
        Palette.Apply(Resources,edition,choice);
        LoadDial();
        SyncScene();
        if(!preview && !Palette.SaveInt("Scene",(int)choice.Id))
            SetStatus("Windows не удалось сохранить оформление. Выбор действует до закрытия.",true);
    }

    private void LoadDial()
    {
        if(IsPhotoMode)
        {
            Cap.Visibility=MoonPlate.Visibility=Visibility.Collapsed;
            Power.Width=Power.Height=184;
            PowerLabel.FontSize=19;
            Dial.Source=null;
            return;
        }
        bool moon=visualStyle.Id==VisualStyle.Asteroids;
        Cap.Visibility=moon?Visibility.Collapsed:Visibility.Visible;
        MoonPlate.Visibility=moon?Visibility.Visible:Visibility.Collapsed;
        PowerLabel.FontSize=moon?16:20;
        Dial.Source=moon?null:LivingArt.Read(visualStyle.Id+"Dial"+(edition==Edition.Light?"Day":edition==Edition.Rgb?"Rgb":""));
        Power.Width=Power.Height=visualStyle.Id switch {
            VisualStyle.Circuit=>194,VisualStyle.Polar=>196,VisualStyle.Prism=>201,VisualStyle.Asteroids=>144,_=>205};
        double size=visualStyle.Id switch {
            VisualStyle.Circuit=>200,VisualStyle.Polar=>198,VisualStyle.Orbit=>207,
            VisualStyle.Prism=>210,VisualStyle.Flow=>204,_=>212};
        Glint.RenderTransformOrigin=new(.5,.5);
        Glint.RenderTransform=new ScaleTransform(size/212,size/212);
        Glint.StrokeThickness=2.55;
    }

    private void ToggleAnimation(object sender,RoutedEventArgs e)
    {
        paused=!paused;
        SyncScene();
        if(!preview && !Palette.SaveInt("MotionPaused",paused?1:0))
            SetStatus("Windows не удалось сохранить настройку анимации.",true);
    }

    private void UpdateSymbols(LinkPhase state)
    {
        bool allowed=SystemParameters.ClientAreaAnimation;
        AnimateButton.IsEnabled=allowed;
        AnimationGlyph.Data=paused||!allowed ? PlayIcon:PauseIcon;
        string label=!allowed ? "Анимация отключена в настройках Windows" :
            paused ? "Включить анимацию" : "Приостановить анимацию";
        AnimateButton.ToolTip=label;
        AnimationText.Text=!allowed?"Отключено":paused?"Продолжить":"Пауза";
        AutomationProperties.SetName(AnimateButton,label);
        PowerGlyph.Data=state switch
        {
            LinkPhase.Idle=> IsPhotoMode ? StyleInfo.All[1].Symbol : visualStyle.Symbol,
            LinkPhase.Running=>StyleInfo.Stop,
            _=>StyleInfo.Hour
        };
        bool solid=state==LinkPhase.Running || (!IsPhotoMode && state==LinkPhase.Idle &&
            visualStyle.Id is VisualStyle.Orbit or VisualStyle.Polar);
        PowerGlyph.Width=PowerGlyph.Height=state==LinkPhase.Running?38:IsPhotoMode?44:visualStyle.Id==VisualStyle.Asteroids?40:49;
        var ink=(Brush)Resources["PowerInk"];
        PowerGlyph.Stroke=solid?null:ink;
        PowerGlyph.Fill=solid?ink:null;
        PowerGlyph.StrokeThickness=IsPhotoMode?4.7:visualStyle.Id==VisualStyle.Flow?6:5;
        SymbolGlow.Opacity=IsPhotoMode?.16:visualStyle.Id is VisualStyle.Circuit or VisualStyle.Prism or VisualStyle.Asteroids ? .12:.78;
        if(!MotionEnabled)
        {
            SwitchScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            SwitchScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            SelectionLabel.BeginAnimation(OpacityProperty,null);
        }
    }
}
