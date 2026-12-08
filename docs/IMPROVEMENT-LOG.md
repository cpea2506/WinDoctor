# Improvement log

Each round audits the app from one angle, ranks the findings by value and risk, fixes the medium and higher ones, and records the rest.

## Round 1: security and reliability

- Found: a service .reg backup sits in a user-writable folder and is imported with administrator rights on restore (medium).
- Found: page-open loads were `async void` without a guard, so one exception could end the app (medium).
- Fixed: restore refuses a .reg file that touches anything except that service's own key (tests added). Page loads go through `UiGuard` and are logged.
- Rejected: validating the exported task XML. There is no reliable way to tell a tampered task from a real one, so the limit is documented instead: restore only recreates entries the user ticked, behind the Windows UAC prompt.
- Rejected: restricting the folder's access rules. The elevated script creates the files, and a stricter ACL would also block the user's own restore.

## Round 2: correctness on non-English Windows

- Found: the Wi-Fi reader returned nothing on a localized Windows because it needed the English "State" and "Signal" labels (medium).
- Fixed: the SSID key (the same in every language) and the percent value now identify a connection. Rates and channel still need English labels and are simply omitted (tests added).
- Rejected: running netsh in an English culture. It has no switch for that.

## Round 3: performance and memory

- Checked startup (about 510 ms warm), idle working set (193 MB) and list virtualization (ListView). Checkboxes add no measurable cost. Nothing at medium value.

## Round 4: documentation accuracy

- Found: the keyboard shortcut table did not mention Space on review rows (low). Fixed. README feature table and Safety section were updated with the removal feature earlier. Nothing at medium value.

Stopped after round 4: rounds 3 and 4 found nothing of medium or higher value.
## Code review (winui-code-review checklist, whole solution)

- Checked: hard-coded colours (none), UI types in view models (none; converters hold the Visibility helpers), blocking calls (none; the `.Result` hits were enum members), raw `FontSize` (only on icons), unlocalised text (only the app name), event unsubscription (page handlers are removed on hide; the rest are singletons), HttpClient (one static instance with a timeout).
- Fixed: six interactive controls had no AutomationId (the report buttons, the Settings links, the Apps link). The update check now refuses a reply over 1 MB.
- Rejected: AutomationIds on the Reveal button and Expander inside list rows. A template cannot give each row a unique id; the buttons already have localized names.
- Rejected: replacing `x:Bind` OneTime on commands and static texts. They never change.
- Rejected: a Native AOT check. The app ships self-contained, not AOT.

## Round 5: runtime (every page, resize, hand-off, idle)

- Ran the app and did: 48 rapid page switches, a scan, a scan abandoned by leaving the page, four window sizes from 640 by 480 to 1400 by 900, and second launches with `--scan` and `--clean`. The app never hung, native.log stayed empty, and every second launch exited and handed over.
- Idle for 160 s: 0.13% CPU, working set steady at 265 MB.
- The scan finishes in under a second on this PC, so the Stop button could not be pressed in time; cancellation is covered by the Core cancellation tests.
- Nothing at medium value.

## Round 6: runtime (memory under navigation)

- 18 full cycles through all 12 pages: working set 253, 268, 273 MB after 2, 10 and 18 cycles, flattening out, with 66 threads and about 1500 handles. No leak shown. Nothing at medium value.

## Backup integrity (open risk from round 1)

- Decision: implemented a SHA-256 per backup file, written to manifest.json after the backup is made and checked before a restore. It catches a damaged or edited backup and never blocks the user's own restore. A backup made without hashes is still allowed (and still goes through the .reg check).
- Limit: a program running as the same user can rewrite both the file and the manifest, so this is not protection against that. No key the user's own session cannot read exists to sign with.

Stopped after round 6: rounds 5 and 6 found nothing of medium or higher value.