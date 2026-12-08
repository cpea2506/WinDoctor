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