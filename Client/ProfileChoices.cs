using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace BlankLink.Client;

public partial class MainWindow
{
    private void ShowVariants(object sender, RoutedEventArgs e)
    {
        if (Busy || engine.Running || Selected is not { } row) return;
        var focus=BuildChoices(row);
        Variants.IsOpen=true;
        focus?.Focus();
    }

    private Button? BuildChoices(ProfileRow row)
    {
        VariantChoices.Children.Clear();
        Button? focus=null;
        foreach(var option in package.Candidates.Where(p=>p.Name==row.Name))
        {
            bool selected=option==row.Profile;
            var panel=new StackPanel();
            var title = new TextBlock { Text=option.Code + (selected ? "   ✓" : ""), FontSize=15,FontWeight=FontWeights.SemiBold };
            title.SetResourceReference(ForegroundProperty,selected ? "ChosenSub" : "Ink");
            panel.Children.Add(title);
            void Detail(string text)
            {
                if(string.IsNullOrEmpty(text))return;
                var label = new TextBlock { Text=text, Margin=new Thickness(0,4,0,0), TextWrapping=TextWrapping.Wrap, FontSize=12, FontWeight=FontWeights.Medium };
                label.SetResourceReference(ForegroundProperty,selected ? "ChosenSub" : "Sub");
                panel.Children.Add(label);
            }
            Detail(option.Sections.Length==0 ? "Правила исходного профиля" : option.Sections);
            Detail(row.StatusOf(option));
            panel.Width=305;
            var button=new Button { Content=panel, Padding=new Thickness(12,9,12,9), Margin=new Thickness(0,2,0,2) };
            if (row.DetailOf(option) is { } detail)
            {
                button.ToolTip=detail;
                AutomationProperties.SetHelpText(button,detail);
            }
            button.SetResourceReference(BackgroundProperty,selected ? "Selected" : "Surface");
            AutomationProperties.SetName(button,option.DisplayName + " " + row.StatusOf(option));
            button.Click+=(_,_)=>{
                Variants.IsOpen=false;
                if(Busy || engine.Running || closing || row!=Selected)return;
                row.Select(option);
                RankProfiles();
                if(!preview)SetStatus(Ranking.Save(rows) ? "" : "Вариант сохранён до закрытия окна.");
                Render();
                VariantButton.Focus();
            };
            VariantChoices.Children.Add(button);
            if(selected)focus=button;
        }
        return focus;
    }

    private void VariantKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape)
        {
            Variants.IsOpen=false;
            VariantButton.Focus();
            e.Handled=true;
        }
        else if(e.Key is Key.Up or Key.Down && Keyboard.FocusedElement is UIElement element)
        {
            element.MoveFocus(new TraversalRequest(e.Key==Key.Up?FocusNavigationDirection.Previous:FocusNavigationDirection.Next));
            e.Handled=true;
        }
    }
}
