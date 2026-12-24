using Avalonia;
using Avalonia.Controls.Primitives;

namespace RemkeepStudio.App.Controls;

/// <summary>
/// A bold caption followed by a line to the right edge: the "Connection Properties  ──────" labels
/// that group fields in the dialogs. Template in Themes/Controls.axaml.
/// </summary>
public class SectionHeader : TemplatedControl
{
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<SectionHeader, string>(nameof(Text));

    /// <summary>Shown after the line, at the right edge: e.g. a Server | Sentinel choice (<c>ToggleButton.segment</c>).</summary>
    public static readonly StyledProperty<object> RightContentProperty =
        AvaloniaProperty.Register<SectionHeader, object>(nameof(RightContent));

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public object RightContent
    {
        get => GetValue(RightContentProperty);
        set => SetValue(RightContentProperty, value);
    }
}
