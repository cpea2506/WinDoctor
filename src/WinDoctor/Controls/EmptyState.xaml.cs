using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Controls;

/// <summary>
/// Icon, title, one-line explanation and an optional next action. Used when a list has nothing to show.
/// </summary>
public sealed partial class EmptyState : UserControl
{
    /// <summary>
    /// Identifies the Glyph dependency property.
    /// </summary>
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(EmptyState), new PropertyMetadata("", (d, e) => ((EmptyState)d).GlyphIcon.Glyph = (string)e.NewValue));

    /// <summary>
    /// Identifies the Title dependency property.
    /// </summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(EmptyState), new PropertyMetadata("", (d, e) => ((EmptyState)d).TitleText.Text = (string)e.NewValue));

    /// <summary>
    /// Identifies the Message dependency property.
    /// </summary>
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(EmptyState), new PropertyMetadata("", (d, e) => ((EmptyState)d).MessageText.Text = (string)e.NewValue));

    /// <summary>
    /// Identifies the ActionText dependency property.
    /// </summary>
    public static readonly DependencyProperty ActionTextProperty = DependencyProperty.Register(
        nameof(ActionText), typeof(string), typeof(EmptyState), new PropertyMetadata("", (d, e) =>
        {
            var s = (EmptyState)d;
            var t = (string)e.NewValue;
            s.ActionButton.Content = t;
            s.ActionButton.Visibility = t.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }));

    /// <summary>
    /// Raised when the action button is clicked.
    /// </summary>
    public event RoutedEventHandler? ActionClick;

    /// <summary>
    /// Creates the control.
    /// </summary>
    public EmptyState() => InitializeComponent();

    /// <summary>
    /// Gets or sets the icon glyph.
    /// </summary>
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }

    /// <summary>
    /// Gets or sets the title text.
    /// </summary>
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>
    /// Gets or sets the message text.
    /// </summary>
    public string Message { get => (string)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }

    /// <summary>
    /// Gets or sets the action button text.
    /// </summary>
    public string ActionText { get => (string)GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }

    private void ActionButton_Click(object sender, RoutedEventArgs e) => ActionClick?.Invoke(this, e);
}
