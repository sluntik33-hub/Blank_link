using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace BlankLink.Client;

public sealed class ProfileText : TextBlock
{
    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(ProfileText),
        new PropertyMetadata("", (element, change) => ((ProfileText)element).SetCaption(change.NewValue as string ?? "")));

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    private void SetCaption(string name)
    {
        Inlines.Clear();
        if (!name.EndsWith("<3", StringComparison.Ordinal))
        {
            Text = name;
            return;
        }
        Inlines.Add(new Run(name[..^2]));
        var heart = new Run("<3");
        heart.SetResourceReference(ForegroundProperty,"Accent");
        Inlines.Add(heart);
    }
}
