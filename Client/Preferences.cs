using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
namespace BlankLink.Client;

public partial class MainWindow
{
    bool settingsOpen;
    private AgentMode mode;
    private static readonly string[] Effects=["Слежение","Внимание","Мысль","Волна","Сетка","Сканер",
        "Спектр","Взгляд","Речь","Рассеивание","Сбой","Сон"];
    Geometry? gearGeometry;
    static readonly Geometry Back=Geometry.Parse("M22,12 H2 L11,3 M2,12 L11,21");

    private void UpdateSamples()
    {
        foreach(var style in StyleInfo.All)style.ShowSample(edition);
    }

    private void ToggleSettings(object sender,RoutedEventArgs e)=>OpenSettings(!settingsOpen);
    private void KeyPressed(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape&&settingsOpen || e.Key==Key.OemComma && Keyboard.Modifiers==ModifierKeys.Control)
        {
            e.Handled=true;OpenSettings(!settingsOpen);
        }
    }

    internal void OpenSettings(bool show)
    {
        if(show==settingsOpen)return;
        if(show)ShowAgent.IsChecked=true;
        settingsOpen=show;
        if(show)UpdateSamples();
        var primary=show?Visibility.Collapsed:Visibility.Visible;
        var settings=show?Visibility.Visible:Visibility.Collapsed;
        ProfilePanel.Visibility=ActiveTitle.Visibility=Metrics.Visibility=MetricsShadow.Visibility=primary;
        Appearance.Visibility=ArtTitle.Visibility=ArtControls.Visibility=settings;
        gearGeometry??=Gear.Data;
        Gear.Data=show?Back:gearGeometry;
        string label=show?"Вернуться к профилям":"Настройки";
        AutomationProperties.SetName(SettingsButton,label);
        SettingsButton.ToolTip=label+(show?" (Esc)":" (Ctrl+,)");
        Power.Focusable=Power.IsHitTestVisible=!show;
        Render();
        // Off-screen gallery windows must not move keyboard focus or sample
        // the transient scale of the gear halfway through a focus change.
        if(!preview)
        {
            if(show)SceneBox.Focus();
            else SettingsButton.Focus();
        }
        if(MotionEnabled)
        {
            Motion.Ease(show?Appearance:ProfilePanel,OpacityProperty,.72,1,135);
            Motion.Ease(show?ArtTitle:ActiveTitle,OpacityProperty,.66,1,155);
        }
    }

    private void ViewChanged(object sender,RoutedEventArgs args)
    {
        if(settingsOpen)SyncScene();
    }

    private void StageResized(object sender,SizeChangedEventArgs args)=>Planet?.Remeasure();

    private void ChooseBackground(object sender,MouseButtonEventArgs e)
    {
        if(settingsOpen && e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(SceneBox,source) is ListBoxItem)
            ShowBackground.IsChecked=true;
    }

    private void SceneKey(object sender,KeyEventArgs e)
    {
        if(settingsOpen && e.Key is Key.Return or Key.Space)
        {
            ShowBackground.IsChecked=true;
            e.Handled=true;
        }
    }

    private void TrackCursor(object sender,MouseEventArgs e)
    {
        if(settingsOpen&&ShowAgent.IsChecked==true)Agent.Follow(e.GetPosition(Agent));
    }
    private void LeaveWindow(object sender,MouseEventArgs e)=>Agent.Follow(null);

    private void ChangeMode(object sender,RoutedEventArgs e)
        =>SetMode((AgentMode)(((int)mode+(sender==NextMode?1:Effects.Length-1))%Effects.Length));

    internal void SetMode(AgentMode value)
    {
        mode=value;
        SyncScene();
    }

    internal Task WaitForScene()=>Task.WhenAll(Agent.WaitForFrame(),Planet.WaitForFrame());

    private bool PresentScenes(LinkPhase phase)
    {
        bool silhouette=settingsOpen && ShowAgent.IsChecked==true;
        bool planet=visualStyle.Id==VisualStyle.Asteroids;
        bool visible=!closing&&IsVisible&&WindowState!=WindowState.Minimized;
        bool motion=MotionEnabled;
        SceneStage.Visibility=silhouette?Visibility.Collapsed:Visibility.Visible;
        DialAssembly.Visibility=settingsOpen && planet?Visibility.Collapsed:Visibility.Visible;
        Agent.Present(visible&&silhouette,motion,AgentColors.From(edition,visualStyle),mode);
        Planet.Present(visible&&!silhouette&&planet,motion,AgentColors.Lunar(edition));
        Crystals.Present(Loose,visible&&!silhouette&&visualStyle.Id==VisualStyle.Prism,edition==Edition.Rgb,motion);
        bool play=motion&&!silhouette&&!planet;
        Artwork.Update(visualStyle.Id,edition,phase,play);
        if(settingsOpen)
        {
            ModeBar.Visibility=silhouette?Visibility.Visible:Visibility.Collapsed;
            SceneName.Visibility=silhouette?Visibility.Collapsed:Visibility.Visible;
            ModeName.Text=Effects[(int)mode];
            ModeIndex.Text=$"{(int)mode+1:00} / {Effects.Length:00}";
            ArtHint.Text=!SystemParameters.ClientAreaAnimation?"Анимация отключена в настройках Windows":
                paused?"Анимация приостановлена":
                silhouette?mode==AgentMode.Idle?"Двигайте мышью или нажмите на силуэт":
                    "Нажмите на силуэт, чтобы пустить волну":
                visualStyle.Id switch{
                    VisualStyle.Asteroids=>"Тяните за фон, чтобы наклонить кольцо, или бросьте камень",
                    VisualStyle.Prism=>"Потяните за кристалл и отпустите. Он вырастет снова",
                    _=>"Так будет выглядеть кнопка подключения"
                };
        }
        return play;
    }
}
