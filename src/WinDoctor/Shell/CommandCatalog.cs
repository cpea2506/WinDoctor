namespace WinDoctor.Shell;

/// <summary>
/// The entries the title-bar search offers: every page and tab, plus a few actions.
/// </summary>
public sealed class CommandCatalog(INavigationService nav, NavigationService sidebar, IThemeService theme, SystemModel system)
{
    /// <summary>
    /// Builds the full list of commands for the search box.
    /// </summary>
    public List<PaletteCommand> Build(Func<Task> exportReport)
    {
        var commands = new List<PaletteCommand>();
        var order = sidebar.SidebarTags;
        var action = Strings.Get("S_97c89a4d66", "Action");

        foreach (var d in NavMap.All)
        {
            var n = d.Key == d.NavTag ? order.ToList().IndexOf(d.Key) + 1 : 0;
            var hint = n is >= 1 and <= 9 ? $"Ctrl+{n}" : Strings.Get("S_15e97338c2", "Go to page");
            var key = d.Key;
            commands.Add(new PaletteCommand(NavMap.Title(d), d.Glyph, hint, Strings.Get("S_6c3b1b2140", "page open go ") + d.Keywords, () => nav.Go(key)));
        }

        commands.Add(new(Strings.Get("S_aeb0ca1594", "Scan now"), "\uE72C", action, Strings.Get("S_831f27a38b", "run checks health scan refresh"), () => { nav.Go("checks"); _ = system.RunChecksAsync(); }));
        commands.Add(new(Strings.Get("S_e08e8627ed", "Export health report"), "\uE78C", action, Strings.Get("S_ad64b91ce8", "save html report"), () => _ = exportReport()));
        commands.Add(new(Strings.Get("S_8f76986c3f", "Theme: Light"), "\uE706", action, Strings.Get("S_acfe1fdee8", "appearance light mode"), () => theme.Set("Light")));
        commands.Add(new(Strings.Get("S_53d0127362", "Theme: Dark"), "\uE708", action, Strings.Get("S_88fed78faa", "appearance dark mode"), () => theme.Set("Dark")));
        commands.Add(new(Strings.Get("S_759623ff32", "Theme: Match Windows"), "\uE7F4", action, Strings.Get("S_1a1923e797", "appearance system default"), () => theme.Set("System")));
        commands.Add(new(Strings.Get("S_0c20a29861", "Quit WinDoctor"), "\uE711", action, Strings.Get("S_b401a30aaa", "exit close"), nav.Quit));

        return commands;
    }
}
