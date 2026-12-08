# UI review

A page-by-page review against Fluent and WinUI 3 guidance, done from the app's own screenshots (dark theme, default width) and the XAML. Severity: high breaks use, medium hurts clarity or consistency, low is polish.

| Page | Issue | Severity | Fix | Status |
| --- | --- | --- | --- | --- |
| Review lists | Rows gave no visible selection state (extended selection hid the checkbox). | High | Multiple selection: a checkbox on every row, plus row names and ids for screen readers. | Fixed |
| Review lists | Four action buttons did not fit one footer row and crowded the selection text. | Medium | Two-row footer; the buttons scroll sideways when narrow. | Fixed |
| Review lists | The destructive action was the accent button (the page had two accent buttons). | Medium | The top-right Scan stays the single accent button; the footer action is a normal button and never the default. | Fixed |
| Settings | Two rows had no icon, so their text did not line up with the others. | Low | Added icons to the notification and check-now rows. | Fixed |
| All pages | A failed load on page open could crash the app (async void handlers). | Medium | Page loads now run through a guard that logs to native.log. | Fixed |
| Startup, Apps | Refresh was a plain button while Checks, Diagnostics and Review use the accent style. | Low | Refresh is now the single accent button in the header on Startup and Apps. Permissions has no header button. | Fixed |
| Tab strip | Decided: SelectorBar stays. It is meant for 2 to 4 sibling views inside one page; Pivot is the older equivalent and TabView is for documents. Its text sat 12 px right of the page title. | Low | Margin reduced so tab text and title line up (checked in light, dark and high contrast). | Fixed |
| Review lists | At 200% text size the fourth footer button was cut off and the main action could not be seen. | High | Restore, Re-enable and Remove moved into a "More actions" menu; Select all, Select none, More actions and the main action always fit. | Fixed |
| Overview | At 200% text size the score and "out of 100" spilled over the ring. | Medium | The score sits in a Viewbox sized to the ring. | Fixed |
| Overview | In high contrast the CPU and memory sparklines and the space-freed bars were not drawn (the accent fill is not drawn as a line). | High | A SparklineBrush resource with its own HighContrast entry. | Fixed |
| Title bar | At 200% the search hint was cut off. | Low | The search box may grow wider (420 to 560). | Fixed |
| Window | 200% text size, light theme and high contrast (Black) checked with real screenshots of Overview, Checks, Clean, Startup, Tasks, Apps and Settings; the Windows text size and contrast settings were restored afterwards. | Medium | None needed beyond the fixes above. | Done |
| Sidebar | At 200% the "Startup and tasks" label touches the pane edge. | Low | Left: the pane width is fixed by NavigationView, and the label is still readable. | Left |
| High contrast | Only High Contrast Black was checked; the other three contrast themes were not. | Low | Left: all use the same system brushes. | Left |
Screenshots for the before and after comparison are kept outside the repository (tests\ui\artifacts is ignored by git).