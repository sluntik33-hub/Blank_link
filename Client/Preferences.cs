using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
namespace BlankLink.Client;

public partial class MainWindow
{
    bool settingsOpen;
    Geometry? gearGeometry;
    static readonly Geometry Back=Geometry.Parse("M22,12 H2 L11,3 M2,12 L11,21");

    private void UpdateSamples()
    {
        foreach(var style in StyleInfo.All)style.ShowSample(edition);
    }

    private void ToggleSettings(object sender,RoutedEventArgs e)=>OpenSettings(!settingsOpen);
    private void KeyPressed(object sender,KeyEventArgs e)
    {
        if (intro is not null && e.Key != Key.System)
        {
            intro.Finish();
            e.Handled = true;
            return;
        }
        if (settingsOpen && IsPhotoMode &&
            (e.Key == Key.F11 || (PhotoReview.Visibility == Visibility.Visible && e.Key == Key.Escape)))
        {
            ShowPhotoReview(PhotoReview.Visibility != Visibility.Visible);
            e.Handled = true;
            return;
        }
        if(e.Key==Key.Escape&&settingsOpen || e.Key==Key.OemComma && Keyboard.Modifiers==ModifierKeys.Control)
        {
            e.Handled=true;OpenSettings(!settingsOpen);
        }
    }

    internal void OpenSettings(bool show)
    {
        if(show==settingsOpen)return;
        if(!show && PhotoReview.Visibility == Visibility.Visible) ShowPhotoReview(false);
        settingsOpen=show;
        if(show && !IsPhotoMode)UpdateSamples();
        var primary=show?Visibility.Collapsed:Visibility.Visible;
        var settings=show?Visibility.Visible:Visibility.Collapsed;
        ProfilePanel.Visibility=ActiveTitle.Visibility=Metrics.Visibility=MetricsShadow.Visibility=primary;
        Appearance.Visibility=ArtControls.Visibility=settings;
        if(show && IsPhotoMode)PhotoPicker.SelectPhoto(CurrentPhoto);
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
            if(show && IsPhotoMode)PhotoPicker.FocusSelection();
            else if(show)SceneBox.Focus();
            else SettingsButton.Focus();
        }
        if(MotionEnabled)
        {
            Motion.Ease(show?Appearance:ProfilePanel,OpacityProperty,.72,1,135);
            Motion.Ease(show?ArtControls:ActiveTitle,OpacityProperty,.66,1,155);
        }
    }

    private void ChangePhotoView(object sender, RoutedEventArgs e) => ShowPhotoReview(sender == ExpandPhoto);
    private void ReviewClicked(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource == PhotoReview) ShowPhotoReview(false);
    }

    private void ShowPhotoReview(bool enabled)
    {
        if (!settingsOpen || !IsPhotoMode) return;
        PhotoReview.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        TitleShade.Opacity = enabled ? 0 : 1;
        WindowBar.Visibility = SettingsBoard.Visibility = enabled ? Visibility.Hidden : Visibility.Visible;
        if (!preview) (enabled ? ReturnToGallery : ExpandPhoto).Focus();
    }

    private void StageResized(object sender,SizeChangedEventArgs args)=>Planet?.Remeasure();

    internal Task WaitForScene()=>Planet.WaitForFrame();

    private bool PresentScenes(LinkPhase phase)
    {
        if(IsPhotoMode)
        {
            Planet.Present(false,false,AgentColors.Lunar(edition));
            Crystals.Present(Loose,false,edition==Edition.Rgb,false);
            Artwork.ReleaseLayers();
            Dial.Source=null;
            DialAssembly.Visibility=Visibility.Visible;
            PresentWallpaper();
            return false;
        }
        bool planet=visualStyle.Id==VisualStyle.Asteroids;
        bool visible=!closing&&IsVisible&&WindowState!=WindowState.Minimized;
        bool motion=MotionEnabled;
        DialAssembly.Visibility=settingsOpen && planet?Visibility.Collapsed:Visibility.Visible;
        Planet.Present(visible&&planet,motion,AgentColors.Lunar(edition));
        Crystals.Present(Loose,visible&&visualStyle.Id==VisualStyle.Prism,edition==Edition.Rgb,motion);
        if (!visible && !preview)
        {
            Artwork.ReleaseLayers();
            Dial.Source=null;
            return false;
        }
        if (!planet && Dial.Source==null) LoadDial();
        bool play=motion&&!planet;
        Artwork.Update(visualStyle.Id,edition,phase,play);
        if(settingsOpen)
        {
            ArtHint.Text=!SystemParameters.ClientAreaAnimation?"Анимация отключена в настройках Windows":
                paused?"Анимация приостановлена":
                visualStyle.Id switch{
                    VisualStyle.Asteroids=>"Тяните за фон, чтобы наклонить кольцо, или бросьте камень",
                    VisualStyle.Prism=>"Потяните за кристалл и отпустите. Он вырастет снова",
                    _=>"Так будет выглядеть кнопка подключения"
                };
        }
        return play;
    }
}
