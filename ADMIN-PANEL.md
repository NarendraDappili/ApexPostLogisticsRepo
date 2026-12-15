# ApexPost admin panel

The back office's admin panel, [`src/ApexPost.Admin`](src/ApexPost.Admin), is a Blazor Web App. Its only backend is the ApexPost API, which it calls through the generated typed client `ApexPost.Client`. With it, an admin signs in, sees the shipments by status, finds a shipment, reads its scan history, and creates, edits and deletes shipments. Each refusal from the API is shown in plain words.

This document records the decisions and their reasons (B4), how the panel is built, how it handles each API error (B3), and how a session ends (B1). Security details are in [SECURITY.md](SECURITY.md#admin-sign-in-and-the-admin-panels-session). The evidence is in [docs/week6/admin](docs/week6/admin).

**Contents:**
1. [Run it](#1-run-it)
2. [Decisions](#2-decisions)
3. [Structure](#3-structure)
4. [Screens](#4-screens)
5. [Errors: what the admin sees](#5-errors-what-the-admin-sees)
6. [When the session ends](#6-when-the-session-ends)
7. [Tests](#7-tests)
8. [Limits and what is not done](#8-limits-and-what-is-not-done)

## 1. Run it

1. **Create an admin account, once per machine.** The script asks for the password twice without showing it, and stores only a PBKDF2 hash in the API's user-secrets:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File ./scripts/admin/Set-AdminAccount.ps1 -UserName back.office
   ```

2. **Start the API, then the panel**, each in its own terminal:

   ```powershell
   dotnet run --project src/ApexPost.Api --launch-profile https       # https://localhost:7245
   dotnet run --project src/ApexPost.Admin --launch-profile https     # https://localhost:7249
   ```

3. Open `https://localhost:7249` and sign in.

The panel finds the API at `ApexPostApi:BaseAddress`, which is `https://localhost:7245/` by default. The address must use HTTPS; plain HTTP is allowed only to this machine. The panel keeps no data of its own and needs no database.

## 2. Decisions

The plan's decisions D3 to D7, as built:

| # | Decision | Why | What else was considered |
|---|---|---|---|
| D3 | **Sign-in at the API, `POST /api/v2/auth/token`.** It takes a user name and password and returns the same JWT as every other caller gets, with the `Admin` role. Accounts are PBKDF2 hashes in configuration, and the endpoint is rate limited with one generic error | The panel needs a real "user name and password → JWT". `/dev/token` gives any role to anyone, and exists only in Development. The endpoint is in v2, not v1 as first planned, because v1 is deprecated and gets no new operations ([VERSIONING.md](VERSIONING.md), row 9) | An external identity provider (Entra ID, or Duende IdentityServer): right for production ([SECURITY.md](SECURITY.md#oauth2-how-couriers-and-partners-would-get-tokens-in-production)), but too much to stand up for one back office |
| D4 | **Blazor Web App on the server: static rendering for the sign-in page, Interactive Server for the rest** | The API's token stays on the server, inside the encrypted, HttpOnly `__Host-` session cookie. It never reaches the browser's script or storage, which is the "insecure storage" trap that A2 looks for. The sign-in form is a plain form post, so the cookie is set by an ordinary HTTP response | WebAssembly: the token would have to live in the browser, and the generated client would run there, so the panel would need CORS and a token store in the browser |
| D5 | **Plain Bootstrap, which ships with the template, and QuickGrid, Microsoft's first-party grid** | No third-party component library to scan, license or justify. QuickGrid pages through an `ItemsProvider`, so the API does the paging. The few other components the panel needs (a confirmation dialog, status badges, the error alert) are small and its own | MudBlazor, Radzen or Fluent UI: richer, but each is a large dependency for six screens |
| D6 | **The Week 4 NSwag client `ApexPost.Client`, with its bearer handler** | One contract (`contracts/v2.json`) for the API and its callers. The handler adds the admin's token to every request and refuses plain HTTP to another machine. With every call going through one interface, `IApexPostClient`, an architecture test can prove that the panel has no other way to its data | A hand-written `HttpClient` wrapper: more code, and nothing would stop a page from calling a URL the contract does not have |
| D7 | **A test project of its own, `tests/ApexPost.Admin.Tests`, with bUnit, xUnit and Moq** | bUnit renders each page with the API client mocked, so the redirect, the expiry and each error can be proven without a browser. A host test runs the real pipeline in memory, with the API stubbed | Browser tests (Playwright): slower and more fragile. The live checks in [docs/week6/admin](docs/week6/admin) use a real browser instead, once per step |

Decisions made while building:
- **The status is not set from the panel.** The API lets only couriers change a status, through their scans or `PATCH …/status`. The back office reads the status and its history. Giving admins that power would be an API change, with its own rules and audit questions, so the panel does not offer it.
- **Filters go in the address** (`/shipments?status=InTransit&city=Portside`), sent by a plain GET form. A filtered list can then be bookmarked, and each dashboard tile links straight to its list.
- **No sorting in the grid.** The API pages the list but has no sort parameter. Sorting only the 20 rows on screen would suggest an order across all pages that is not there.
- **The dashboard asks the API for counts**, with seven `pageSize=1` list calls sent together and their `totalCount` read. It needs no new endpoint.

## 3. Structure

```text
src/ApexPost.Admin/
  Program.cs                   logging, telemetry, authentication, the API client, security headers
  Security/                    sign-in and session (B1)
    AdminSignIn.cs               asks POST /api/v2/auth/token, builds the principal with the token in it
    AdminAuthentication.cs       the cookie, deny by default, sign-out, /session-expired, the API client's registration
    AdminAccessTokens.cs         gives the API client the token of the signed-in admin, also inside a circuit
    AdminClaims.cs, ReturnUrls.cs  the claims kept in the cookie; return addresses that stay on the panel
  Api/                         how API errors are read (B3)
    ApiError.cs                  any failure → status, title in plain words, the API's reason, field errors, reference
    FieldMessages.cs             "recipientPhone must…" → "Phone must…"
  Shipments/ShipmentForms.cs   the form models, their checks, and the status rules the pages need
  Components/
    AdminPage.cs                 base of every page that calls the API: runs each call, turns a failure into Error, ends the session on a 401
    Pages/                       Login, the dashboard (Home), AccessDenied, NotFound, Error
    Pages/Shipments/             List, Details, Create, Edit, the shared fields and ShipmentLoadProblem
    Shared/                      ApiErrorAlert, ServerValidation, ConfirmDialog, StatusBadge, GridMessages
    Layout/                      the layout, the menu and Blazor's reconnect dialog
```

**How a page calls the API.** Every page that calls the API inherits `AdminPage` and puts each call through `CallApiAsync`:

```csharp
_shipment = await CallApiAsync(cancellationToken => Api.GetShipmentAsync(TrackingNumber, cancellationToken));
```

That one method gives every page the same behaviour:
- A 401 ends the session and comes back to the page (section 6).
- Any other failure becomes `Error`, an `ApiError`, which the page shows with `ApiErrorAlert`.
- A failure the admin cannot fix (no answer, or a 5xx) is logged at Warning with its reference. A refusal (4xx) is not logged: the API has already recorded it.
- Leaving the page cancels its calls.

**What a page shows on opening is read once.** A page opened by its address renders twice: on the server for the first response (the prerender), then again when the browser's circuit starts. So the reads a page makes on opening go through `ReadApiOnceAsync`, which runs `CallApiAsync` in the prerender and passes the answer on to the circuit with `PersistentComponentState`:

```csharp
_shipment = await ReadApiOnceAsync($"shipment:{TrackingNumber}", cancellationToken => Api.GetShipmentAsync(TrackingNumber, cancellationToken));
```

Before this, the dashboard sent 14 requests per visit instead of 7, and each other page twice its reads ([DEBUGGING-LOG.md](DEBUGGING-LOG.md), investigation 2). An answer is taken only once, so Retry and the reload after a save still ask the API. A failure is not passed on.

**The API is the only backend.** Architecture tests check this on every build:
- `ApexPost.Admin.deps.json` contains no Entity Framework, no SQL client and no Dapper. The only ApexPost libraries in it are Admin, Client and Observability.
- No source file creates an `HttpClient`, asks for `IHttpClientFactory`, or names a `DbContext`, `SqlConnection`, `SqlCommand` or `FromSql`.
- Every component that injects `IApexPostClient` inherits `AdminPage`, so no call can skip the 401 handling.
- Every page needs the Admin role, except Login, AccessDenied, Error and NotFound, which say `[AllowAnonymous]`.

## 4. Screens

| Screen | Address | What it does | API calls |
|---|---|---|---|
| Sign in | `/login` | User name and password. Says "You have signed out" and "Your session has expired" when they apply. One message for any refusal | `POST /api/v2/auth/token` |
| Dashboard | `/` | Total shipments and the count per status. Each tile opens the list filtered by that status | 7 × `GET /api/v2/shipments?pageSize=1[&status=…]` |
| Shipments | `/shipments` | QuickGrid, 20 a page, paged by the API. Filters by status and city. Has a box to open a shipment by tracking number, which is checked before any call | `GET /api/v2/shipments?page=…&pageSize=20&status=…&city=…` |
| Shipment | `/shipments/{trackingNumber}` | Details, status, scan history oldest first, Edit and Delete. Each is disabled when the status does not allow it, with the reason. Delete asks first | `GET …/{trackingNumber}`, `GET …/{trackingNumber}/scans`, `DELETE …/{trackingNumber}` |
| New shipment | `/shipments/new` | The tracking number and the recipient's details. Spaces are trimmed and the tracking number is upper-cased | `POST /api/v2/shipments` |
| Edit | `/shipments/{trackingNumber}/edit` | The recipient's details and the weight. For a delivered or failed shipment, the page says it is final and shows no form | `GET`, then `PUT …/{trackingNumber}` |

Screenshots: [the S8 screens](docs/week6/admin/live-check-s8.md#screenshots) and [the S9 errors](docs/week6/admin/live-check-s9.md#what-each-step-shows), all in [docs/week6/screenshots](docs/week6/screenshots).

## 5. Errors: what the admin sees

The API answers every error with ProblemDetails, and a refused form with ValidationProblemDetails ([API-NOTES.md](API-NOTES.md)). `ApiError.From` turns the client's exception into an `ApiError`:
- the status;
- a title in plain words;
- the API's own reason (its `detail`), shown for a 4xx but not for a 5xx;
- the field errors;
- the reference: the request's W3C trace ID, which leads to the API's log lines and to the trace in the Aspire Dashboard ([OBSERVABILITY.md](OBSERVABILITY.md)).

| Situation | What the admin sees | Offered | Tests |
|---|---|---|---|
| **The form's own checks fail** (empty field, tracking number not `APX-` and eight digits, weight outside 0.1 to 70 kg) | A message under each field. Nothing is sent | Correct and submit | `An_incomplete_form_is_not_sent`, `ShipmentFormsTests` |
| **400 ValidationProblemDetails** | "Some details need correcting." with the reference. Each API message appears under its field, with the field named by its label ("Phone must have…" where the API wrote `recipientPhone`). An error for a field the form has no input for is listed in the alert. A message goes away when its field is edited | Correct and submit | `The_apis_validation_errors_appear_next_to_their_fields`, `FieldMessagesTests` |
| **401** (the token expired or was refused) | The sign-in page: "Your session has expired. Sign in again to continue." After signing in, the admin comes back to the same page | Sign in | `A_401_on_the_dashboard_…`, `A_401_on_save_…`, host tests |
| **403 when opening a shipment** | A page of its own, "Not allowed", with the API's reason, the reference and a way back. No form | Back to the list | `A_shipment_the_account_may_not_open_…` (2) |
| **403 on a change** | "Your account is not allowed to do this." with the API's reason. The form keeps what was typed | — | `A_refused_save_keeps_the_form_and_says_why` |
| **404** | A page of its own, "Shipment not found", with the API's reason, the likely causes and a way back. A mistyped number in the "open" box is caught before any call | Back to the list | `An_unknown_tracking_number_shows_not_found`, `A_missing_shipment_…`, `A_mistyped_tracking_number_…` |
| **409 on create** (tracking number in use) | "This change conflicts with the shipment's current state." with the API's reason, "Nothing was created", and a link to the shipment that has the number | Open it | `A_tracking_number_in_use_links_to_the_shipment_that_has_it` |
| **409 on save** (someone changed it, or a courier delivered it meanwhile) | The same title and the API's reason. "Your changes were not saved." The form keeps what was typed | "Reload the shipment": the form then shows the shipment as it is now, or, if it is now final, says so with no form | `A_save_refused_with_409_…`, `Reloading_after_a_409_…` |
| **409 on delete** (a courier picked it up meanwhile) | The API's reason, "Nothing was deleted", and the shipment reloaded with its new status, Delete now disabled | — | `A_delete_refused_with_409_…` (2) |
| **5xx** | "The API could not complete the request. Try again. If it keeps happening, report the reference below." The server's own detail is not shown | "Try again" where a page loads data | `A_server_error_on_the_list_…`, `The_list_asks_for_the_page_again_…` |
| **The API cannot be reached** (refused, timed out) | "The ApexPost API cannot be reached. Nothing was changed. Check your connection and try again in a moment." | "Try again" where a page loads data | `A_dashboard_that_cannot_reach_the_api_says_so`, `The_dashboard_loads_again_on_try_again_…`, `A_shipment_that_could_not_be_loaded_…` |
| **The browser loses the panel** (the circuit's connection) | Blazor's reconnect dialog, which retries by itself | Retry, or reload | (the framework's) |
| **No page at this address** | "Page not found", with a link to the dashboard (HTTP 404) | Go to the dashboard | `An_address_the_panel_has_no_page_for_…` |
| **A signed-in account without the Admin role** | "Not allowed: your account is signed in, but it is not allowed to use the admin panel." | — | `AdminComponentTests` |

**Rules behind the table:**
- **"Try again" only where it can help:** after no answer or a 5xx. A refusal (4xx) would only be refused again, so it gets no retry button (`ApiErrorAlertTests`).
- **Colour:** a 403 or 404 is shown in amber (the request was understood, and the answer is "no" or "not there"). Everything else is red.
- **Screen readers:** each alert has `role="alert"`, so it is read out; a success notice has `role="status"`.
- **Every error that reached the API carries its reference,** so a report can be matched to the API's logs.

## 6. When the session ends

The viva asks how the panel handles an expired token. The session lasts exactly as long as the token:

1. **Sign-in.** The panel posts the user name and password to `POST /api/v2/auth/token`. It keeps the JWT, and the time it expires, inside the session cookie. The cookie is encrypted with data protection, HttpOnly, Secure, SameSite=Strict, and named `__Host-apexpost-admin`. The cookie's ticket ends when the token does, and is never extended (`AllowRefresh = false`, no sliding expiry).
2. **Each API call** takes the token from the signed-in admin and sends it as `Authorization: Bearer`. Inside an interactive page, that is the circuit's user (`AdminAccessTokens`).
3. **After the hour, on the next page request:** the cookie no longer authenticates. The cookie handler deletes it and redirects to `/login?returnUrl=<the page>&expired=true`, which says "Your session has expired".
4. **After the hour, with a page left open:** an interactive page keeps running without a new request, so its next API call is sent with the expired token. The API answers 401. `AdminPage` then sends the browser to `/session-expired?returnUrl=<this page>` with a full page load. That endpoint signs out and redirects to the sign-in page with the same message. The API can also refuse a token for other reasons, such as a key rotation or an account removed from configuration; the same path handles those.
5. **Signing in again** returns to `returnUrl`. A return address is followed only if it is a path on the panel itself, so the sign-in page is not an open redirect.

Tests: `After_an_hour_the_session_expires_and_the_sign_in_page_says_so` moves a manual clock past the hour. `When_the_api_refuses_the_token_the_admin_is_signed_out_and_sent_back_to_sign_in`. `A_401_on_the_dashboard_ends_the_session_and_comes_back`. `A_401_on_save_ends_the_session_and_comes_back_to_the_edit_page`. The S7 live check ([live-check-s7.md](docs/week6/admin/live-check-s7.md)) shows it in a browser.

## 7. Tests

`tests/ApexPost.Admin.Tests`: 178 tests, none needing a database, a network or a browser. CI runs them in their own step.

| Class | Tests | What it proves |
|---|---|---|
| `Host/AdminPanelTests` | 24 | The real pipeline in memory, with the API stubbed:<br>• the redirect to sign in;<br>• the cookie's attributes;<br>• the token sent to the API;<br>• the generic refusal;<br>• the return address;<br>• expiry after the hour;<br>• a refused token;<br>• sign-out needing its antiforgery token;<br>• the headers;<br>• the 404 page;<br>• no password, token or cookie in the logs |
| `Components/AdminComponentTests` | 8 | Anonymous visitors are redirected on every route, a non-admin is refused, and the admin's menu and sign-out form are shown |
| `Shipments/ShipmentPagesTests` | 27 | Each screen (B2): the calls it makes, with which arguments, and what it shows |
| `Shipments/ErrorHandlingTests` | 14 | Each error path of section 5 (B3): 403 and 404 pages, 409 with reload, Try again, a 401 during a save |
| `Shipments/ApiErrorTests`, `ApiErrorAlertTests`, `FieldMessagesTests` | 32 | The error mapping, when Try again is offered, and the field labels |
| `Shipments/ShipmentFormsTests` | 14 | The form checks, trimming and the status rules |
| `Security/*` | 54 | Sign-in results, claims, return addresses, the API's address and the token source |
| `Architecture/AdminArchitectureTests` | 5 | Section 3: no database access, the typed client only, a role on every page |

Every page test runs against a **strict** mock of `IApexPostClient`. A call the test did not expect fails the test, so each test also proves which calls a page makes, and that it makes no others.

## 8. Limits and what is not done

- **A 403 cannot be shown live.** The API gives the Admin role every operation the panel offers, so an admin never meets a 403 there. The handling is in place for the day the API's rules change, and the tests prove it. No screenshot was faked ([live-check-s9.md](docs/week6/admin/live-check-s9.md#what-was-not-tested-live)).
- **No search by recipient, and no sorting.** The API's list filters only by status and city, and does not sort. Either would be an API change first.
- **One kind of admin.** Every account has the same rights. Roles inside the back office, such as read-only support staff, would need the API to issue other roles.
- **No audit view.** The API keeps an audit trail of changes (Week 3), but has no endpoint to read it, so the panel cannot show who changed what.
- **The session is not extended.** An admin who works past the hour signs in again. Refresh tokens would avoid this, but need the API to issue and revoke them.
- **Known framework noise.** Once, while S8's script was killing headless Edge, QuickGrid's own disposal logged an unhandled circuit exception, after the browser had already gone. It could not be reproduced ([live-check-s8.md](docs/week6/admin/live-check-s8.md#logs)).

## AI usage

This document and the work it records were done with Claude Code, Anthropic's AI coding assistant, and reviewed and committed by the student. [README.md](README.md#ai-usage-week-6) says what Claude Code did in each step and what the student did.
