using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BlankLink.Client;

public static class Zoom
{
    public static readonly DependencyProperty FactorProperty=DependencyProperty.RegisterAttached(
        "Factor",typeof(double),typeof(Zoom),new PropertyMetadata(1d,Observe));
    public static void SetFactor(DependencyObject target,double value)=>target.SetValue(FactorProperty,value);
    public static double GetFactor(DependencyObject target)=>(double)target.GetValue(FactorProperty);
    static void Observe(DependencyObject target,DependencyPropertyChangedEventArgs e)
    {
        if(target is not FrameworkElement item)return;
        if((double)e.OldValue>1)
        {
            item.MouseEnter-=Change;item.MouseLeave-=Change;
            item.GotKeyboardFocus-=Change;item.LostKeyboardFocus-=Change;
        }
        if((double)e.NewValue<=1)return;
        item.RenderTransformOrigin=new Point(.5,.5);
        item.RenderTransform=new ScaleTransform();
        item.MouseEnter+=Change;item.MouseLeave+=Change;
        item.GotKeyboardFocus+=Change;item.LostKeyboardFocus+=Change;
    }
    static void Change(object sender,RoutedEventArgs args)
    {
        if(sender is not FrameworkElement item || item.RenderTransform is not ScaleTransform zoom)return;
        bool active=item.IsMouseOver||item.IsKeyboardFocusWithin;
        Panel.SetZIndex(item,active?2:0);
        double value=active?GetFactor(item):1;
        double from=zoom.ScaleX;
        zoom.BeginAnimation(ScaleTransform.ScaleXProperty,null);zoom.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        zoom.ScaleX=zoom.ScaleY=value;
        if(!SystemParameters.ClientAreaAnimation)return;
        var tween=new DoubleAnimation(from,value,TimeSpan.FromMilliseconds(active?146:103)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        zoom.BeginAnimation(ScaleTransform.ScaleXProperty,tween);zoom.BeginAnimation(ScaleTransform.ScaleYProperty,tween);
    }
}
