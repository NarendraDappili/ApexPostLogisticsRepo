# Weeks 7 and 8 evidence: the ApexPost Branch App

Screenshots of the .NET MAUI app [`src/ApexPost.Branch`](../../src/ApexPost.Branch), in the light and the dark theme. All were taken against the running API with its SQL Server database. The shipments and people in them are fictional, and the account `branch.test` was made for the test.

The design is in [MAUI-DESIGN.md](../../MAUI-DESIGN.md). How to run the app is in the [README](../../README.md#branch-app-weeks-7-and-8).

## The error cases the assignment asks for

| Case | What the app does | Windows, light | Windows, dark |
|---|---|---|---|
| 400 validation error | marks each refused field with the API's message | [view](windows/light/11-create-400-validation.png) | [view](windows/dark/11-create-400-validation.png) |
| 409 conflict | shows the API's sentence about the duplicate tracking number | [view](windows/light/12-create-409-duplicate.png) | [view](windows/dark/12-create-409-duplicate.png) |
| 403 refusal | says that the user may not change the status | [view](windows/light/14-edit-403-forbidden.png) | [view](windows/dark/14-edit-403-forbidden.png) |
| Session expired (401) | returns to the sign-in page with the reason | [view](windows/light/21-session-expired-401.png) | [view](windows/dark/21-session-expired-401.png) |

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
| Edit shipment | [view](windows/light/13-edit.png) | [view](windows/dark/13-edit.png) |
| Delete, the confirmation | [view](windows/light/15-delete-confirm.png) | [view](windows/dark/15-delete-confirm.png) |
| Settings | [view](windows/light/16-settings.png) | [view](windows/dark/16-settings.png) |
| Server not reachable | [view](windows/light/20-server-unreachable.png) | [view](windows/dark/20-server-unreachable.png) |
| Narrow window, dashboard | [view](windows/light/17-narrow-dashboard.png) | [view](windows/dark/17-narrow-dashboard.png) |
| Narrow window, menu | [view](windows/light/18-narrow-menu.png) | [view](windows/dark/18-narrow-menu.png) |
| Narrow window, shipments | [view](windows/light/19-narrow-shipments.png) | [view](windows/dark/19-narrow-shipments.png) |
