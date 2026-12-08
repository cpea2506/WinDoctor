using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace WinDoctor.Controls;

/// <summary>
/// A Windows Settings-style row. Put the control (switch, combo box, button) inside it as content.
/// </summary>
[ContentProperty(Name = nameof(Action))]
public sealed partial class SettingsRow : UserControl
{
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(nameof(Header), typeof(string), typeof(SettingsRow),
        new PropertyMetadata("", (d, e) => ((SettingsRow)d).HeaderText.Text = (string)e.NewValue));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingsRow),
        new PropertyMetadata("", (d, e) =>
        {
            var r = (SettingsRow)d; var t = (string)e.NewValue;
            r.DescriptionText.Text = t;
            r.DescriptionText.Visibility = t.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }));
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(SettingsRow),
        new PropertyMetadata("", (d, e) =>
        {
            var r = (SettingsRow)d; var g = (string)e.NewValue;
            r.Icon.Glyph = g;
            r.Icon.Visibility = g.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }));
    public static readonly DependencyProperty ActionProperty = DependencyProperty.Register(nameof(Action), typeof(object), typeof(SettingsRow),
        new PropertyMetadata(null, (d, e) => ((SettingsRow)d).ActionHost.Content = e.NewValue));
    public static readonly DependencyProperty IsCardProperty = DependencyProperty.Register(nameof(IsCard), typeof(bool), typeof(SettingsRow),
        new PropertyMetadata(true, (d, e) =>
        {
            var r = (SettingsRow)d;

            if ((bool)e.NewValue)
            {
                return;
            }
            // Inside an Expander the row sits on the expander's own surface, so it drops its card chrome.
            r.Card.Background = null; r.Card.BorderThickness = new Thickness(0);
        }));

    public SettingsRow() => InitializeComponent();

    public string Header { get => (string)GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public object? Action { get => GetValue(ActionProperty); set => SetValue(ActionProperty, value); }
    public bool IsCard { get => (bool)GetValue(IsCardProperty); set => SetValue(IsCardProperty, value); }
}
