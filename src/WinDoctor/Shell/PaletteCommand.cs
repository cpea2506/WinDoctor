namespace WinDoctor.Shell;

/// <summary>
/// One entry in the title-bar search: a page to open or an action to run.
/// </summary>
public sealed record PaletteCommand(string Title, string Glyph, string Hint, string Keywords, Action Run);
