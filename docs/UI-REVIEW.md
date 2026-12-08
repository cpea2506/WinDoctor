# UI review

A page-by-page review against Fluent and WinUI 3 guidance, done from the app's own screenshots (dark theme, default width) and the XAML. Severity: high breaks use, medium hurts clarity or consistency, low is polish.

| Page | Issue | Severity | Fix | Status |
| --- | --- | --- | --- | --- |
| Review lists | Rows gave no visible selection state (extended selection hid the checkbox). | High | Multiple selection: a checkbox on every row, plus row names and ids for screen readers. | Fixed |
| Review lists | Four action buttons did not fit one footer row and crowded the selection text. | Medium | Two-row footer; the buttons scroll sideways when narrow. | Fixed |
| Review lists | The destructive action was the accent button (the page had two accent buttons). | Medium | The top-right Scan stays the single accent button; the footer action is a normal button and never the default. | Fixed |
| Settings | Two rows had no icon, so their text did not line up with the others. | Low | Added icons to the notification and check-now rows. | Fixed |
| All pages | A failed load on page open could crash the app (async void handlers). | Medium | Page loads now run through a guard that logs to native.log. | Fixed |
| Startup, Apps, Permissions | Refresh is a normal button while Checks, Diagnostics and Review use the accent style for their main button. | Low | Left: on these pages the list, not the refresh, is the task, so no button should be the accent. | Left |
| Tab strip | Uses a custom SelectorBar-style strip; it looks right and works by keyboard, so no change. | Low | None needed. | Left |
| Window | Minimum size 640 by 480 keeps the footer usable; text scaling to 200 percent and high contrast were not tested in this pass. | Medium | Needs a manual pass on a machine with those settings. | Left |
| Light theme | Reviewed in dark only. | Medium | Needs a manual pass. | Left |

Screenshots for the before and after comparison are kept outside the repository (tests\ui\artifacts is ignored by git).