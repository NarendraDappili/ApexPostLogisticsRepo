# Weeks 7 and 8 evidence: the ApexPost Branch App

Screenshots of the .NET MAUI app [`src/ApexPost.Branch`](../../src/ApexPost.Branch), on Windows and on the Android emulator (Pixel 7, API level 36), in the light and the dark theme. All were taken against the running API with its SQL Server database. The shipments and people in them are fictional: the same 34 shipments that [`scripts/branch/Add-SampleShipments.ps1`](../../scripts/branch/Add-SampleShipments.ps1) adds to a new database. The account `branch.test` was made for the test. The screenshots of the two forms were taken again when the form gained its Branch picker (step S16), and those that show the dashboard when its first card became Created (step S17).

The design is in [MAUI-DESIGN.md](../../MAUI-DESIGN.md). How to run the app is in the [README](../../README.md#branch-app-weeks-7-and-8).

**Build and test run:** [TEST-RUN.md](TEST-RUN.md) has the commands and their output.

**Git:** the brief's `main` is this repository's `master`. Every step had its own branch and pull request into `week7-8-maui` (#97 to #109 and #111 onwards), and `week7-8-maui` reaches `master` only by pull request (#110 for steps S1 to S13).

## The error cases the assignment asks for

| Case | What the app does | Windows, light | Windows, dark | Android, light | Android, dark |
|---|---|---|---|---|---|
| 400 validation error | marks each refused field with the API's message | [view](windows/light/11-create-400-validation.png) | [view](windows/dark/11-create-400-validation.png) | [view](android/light/11-create-400-validation.png) | [view](android/dark/11-create-400-validation.png) |
| 409 conflict, new shipment | shows the API's sentence about the duplicate tracking number | [view](windows/light/12-create-409-duplicate.png) | [view](windows/dark/12-create-409-duplicate.png) | [view](android/light/12-create-409-duplicate.png) | [view](android/dark/12-create-409-duplicate.png) |
| 409 conflict, edit | a Delivered shipment: shows the API's sentence that its details can no longer change | [view](windows/light/24-edit-409-delivered.png) | [view](windows/dark/24-edit-409-delivered.png) | [view](android/light/24-edit-409-delivered.png) | [view](android/dark/24-edit-409-delivered.png) |
| 409 conflict, delete | a shipment in transit: shows the API's sentence that only a Created shipment can be deleted | [view](windows/light/25-delete-409-in-transit.png) | [view](windows/dark/25-delete-409-in-transit.png) | [view](android/light/25-delete-409-in-transit.png) | [view](android/dark/25-delete-409-in-transit.png) |
| 403 refusal | says that the user may not change the status | [view](windows/light/14-edit-403-forbidden.png) | [view](windows/dark/14-edit-403-forbidden.png) | [view](android/light/14-edit-403-forbidden.png) | [view](android/dark/14-edit-403-forbidden.png) |
| Session expired (401) | returns to the sign-in page with the reason | [view](windows/light/21-session-expired-401.png) | [view](windows/dark/21-session-expired-401.png) | [view](android/light/21-session-expired-401.png) | [view](android/dark/21-session-expired-401.png) |

## Windows

| Screen | Light | Dark |
|---|---|---|
| Sign in | [view](windows/light/01-sign-in.png) | [view](windows/dark/01-sign-in.png) |
| Sign in, wrong password (401) | [view](windows/light/02-sign-in-401-wrong-password.png) | [view](windows/dark/02-sign-in-401-wrong-password.png) |
| Sign in, too many attempts (429) | [view](windows/light/22-sign-in-429-too-many-attempts.png) | [view](windows/dark/22-sign-in-429-too-many-attempts.png) |
| Dashboard | [view](windows/light/03-dashboard.png) | [view](windows/dark/03-dashboard.png) |
| Shipments | [view](windows/light/04-shipments.png) | [view](windows/dark/04-shipments.png) |
| Shipments, filtered by status | [view](windows/light/05-shipments-filter.png) | [view](windows/dark/05-shipments-filter.png) |
| Shipments, nothing found | [view](windows/light/06-shipments-empty.png) | [view](windows/dark/06-shipments-empty.png) |
| Shipments, unknown tracking number (404) | [view](windows/light/07-shipments-404-not-found.png) | [view](windows/dark/07-shipments-404-not-found.png) |
| Shipment details, Overview | [view](windows/light/08-details-overview.png) | [view](windows/dark/08-details-overview.png) |
| Shipment details, Scan history | [view](windows/light/09-details-scan-history.png) | [view](windows/dark/09-details-scan-history.png) |
| New shipment | [view](windows/light/10-create.png) | [view](windows/dark/10-create.png) |
| New shipment, the branch list | [view](windows/light/26-create-branch-picker.png) | [view](windows/dark/26-create-branch-picker.png) |
| Edit shipment | [view](windows/light/13-edit.png) | [view](windows/dark/13-edit.png) |
| Edit shipment, a Delivered shipment (409) | [view](windows/light/24-edit-409-delivered.png) | [view](windows/dark/24-edit-409-delivered.png) |
| Delete, the confirmation | [view](windows/light/15-delete-confirm.png) | [view](windows/dark/15-delete-confirm.png) |
| Delete, a shipment in transit (409) | [view](windows/light/25-delete-409-in-transit.png) | [view](windows/dark/25-delete-409-in-transit.png) |
| Settings | [view](windows/light/16-settings.png) | [view](windows/dark/16-settings.png) |
| Server not reachable | [view](windows/light/20-server-unreachable.png) | [view](windows/dark/20-server-unreachable.png) |
| Narrow window, dashboard | [view](windows/light/17-narrow-dashboard.png) | [view](windows/dark/17-narrow-dashboard.png) |
| Narrow window, menu | [view](windows/light/18-narrow-menu.png) | [view](windows/dark/18-narrow-menu.png) |
| Narrow window, shipments | [view](windows/light/19-narrow-shipments.png) | [view](windows/dark/19-narrow-shipments.png) |

## Android

| Screen | Light | Dark |
|---|---|---|
| Sign in | [view](android/light/01-sign-in.png) | [view](android/dark/01-sign-in.png) |
| Sign in, wrong password (401) | [view](android/light/02-sign-in-401-wrong-password.png) | [view](android/dark/02-sign-in-401-wrong-password.png) |
| Sign in, too many attempts (429) | [view](android/light/22-sign-in-429-too-many-attempts.png) | [view](android/dark/22-sign-in-429-too-many-attempts.png) |
| Dashboard | [view](android/light/03-dashboard.png) | [view](android/dark/03-dashboard.png) |
| Menu | [view](android/light/17-menu.png) | [view](android/dark/17-menu.png) |
| Shipments | [view](android/light/04-shipments.png) | [view](android/dark/04-shipments.png) |
| Shipments, filtered by status | [view](android/light/05-shipments-filter.png) | [view](android/dark/05-shipments-filter.png) |
| Shipments, nothing found | [view](android/light/06-shipments-empty.png) | [view](android/dark/06-shipments-empty.png) |
| Shipments, unknown tracking number (404) | [view](android/light/07-shipments-404-not-found.png) | [view](android/dark/07-shipments-404-not-found.png) |
| Shipment details, Overview | [view](android/light/08-details-overview.png) | [view](android/dark/08-details-overview.png) |
| Shipment details, Scan history | [view](android/light/09-details-scan-history.png) | [view](android/dark/09-details-scan-history.png) |
| New shipment | [view](android/light/10-create.png) | [view](android/dark/10-create.png) |
| New shipment, the branch list | [view](android/light/26-create-branch-picker.png) | [view](android/dark/26-create-branch-picker.png) |
| New shipment, refused fields (400) | [view](android/light/11-create-400-validation.png) | [view](android/dark/11-create-400-validation.png) |
| New shipment, duplicate number (409) | [view](android/light/12-create-409-duplicate.png) | [view](android/dark/12-create-409-duplicate.png) |
| Edit shipment | [view](android/light/13-edit.png) | [view](android/dark/13-edit.png) |
| Edit shipment, the status picker | [view](android/light/18-edit-status-picker.png) | [view](android/dark/18-edit-status-picker.png) |
| Edit shipment, status refused (403) | [view](android/light/14-edit-403-forbidden.png) | [view](android/dark/14-edit-403-forbidden.png) |
| Edit shipment, a Delivered shipment (409) | [view](android/light/24-edit-409-delivered.png) | [view](android/dark/24-edit-409-delivered.png) |
| Delete, the confirmation | [view](android/light/15-delete-confirm.png) | [view](android/dark/15-delete-confirm.png) |
| Delete, a shipment in transit (409) | [view](android/light/25-delete-409-in-transit.png) | [view](android/dark/25-delete-409-in-transit.png) |
| Settings | [view](android/light/16-settings.png) | [view](android/dark/16-settings.png) |
| Server not reachable | [view](android/light/20-server-unreachable.png) | [view](android/dark/20-server-unreachable.png) |
| Session expired (401) | [view](android/light/21-session-expired-401.png) | [view](android/dark/21-session-expired-401.png) |
| Landscape, dashboard | [view](android/light/19-landscape-dashboard.png) | [view](android/dark/19-landscape-dashboard.png) |
| Landscape, new shipment in three columns | [view](android/light/23-landscape-new-shipment.png) | [view](android/dark/23-landscape-new-shipment.png) |
