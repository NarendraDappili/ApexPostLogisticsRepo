# Burp Suite testing (Week 6, A3)

Everything here runs against **localhost only**: the API on `https://localhost:7245`, the admin panel on `https://localhost:7249` and the Web app on `https://localhost:7163`, each started locally in Development against a throwaway database. The data is fictional.

All 54 requests below went through Burp Suite Community's proxy (2026.11.3, listener on `127.0.0.1:8081`). A script sent them, compared each answer with the expected one, and labelled every request with two headers: `X-Test-Run` (`before` or `after`) and `X-Test-Id` (the test ID, or `setup`). The same requests were run twice:

| Run | Code | Result | Log | Saved from Burp (redacted) |
|---|---|---|---|---|
| Before the fixes | `524fd6a`, the S9 merge | 48 of 54 as expected. The 6 gaps are all response headers | [run-before.txt](run-before.txt) | [before-fixes/summary.md](before-fixes/summary.md) |
| After the fixes | This branch | 54 of 54 | [run-after.txt](run-after.txt) | [after-fixes/summary.md](after-fixes/summary.md) |

Each run used its own throwaway database. The token, IDOR and injection requests were also sent by hand in Repeater, and the token was changed in Decoder ([requests.md](requests.md)). The [screenshots](#screenshots) show both.

## Findings

| ID | Test | Before | Fix | Re-test |
|---|---|---|---|---|
| SF-18 | HDR-01 to HDR-03: the API's answers, including ones with a recipient's name, phone and address | No `Cache-Control`, no `X-Content-Type-Options`, no `X-Frame-Options` and no CSP. A shared or browser cache could keep personal data, and a response could be sniffed as HTML or framed | [ApiSecurityHeaders.cs](../../../src/ApexPost.Api/Security/ApiSecurityHeaders.cs): every answer gets `Cache-Control: no-store` (unless it already sets its own), `nosniff`, `X-Frame-Options: DENY`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` and `Referrer-Policy: no-referrer`. Swagger UI gets only `frame-ancestors 'none'`, so its page still runs | HDR-01 to HDR-03 pass. Tests: `ResponseHeaderTests` (a 201 with personal data, 401, 404, 400, `/health`, Swagger UI, the sign-in's own `no-store`). With the middleware removed, 6 of its 8 tests fail |
| SF-19 | HDR-04, HDR-07, HDR-09: server software | `Server: Kestrel` on the API, the admin panel and the Web app. It tells an attacker what to look up | `AddServerHeader = false` in Kestrel's options in all three `Program.cs` files | Pass. Tests: `Kestrel_sends_no_server_header` (API and admin), and the Web test below checks the option and the header |
| SF-20 | HDR-08: the Web app's login page | `X-Frame-Options: SAMEORIGIN`. Antiforgery adds it to every page with a form, and it replaced the middleware's `DENY`. The existing test only checked `/health`, which has no form | `SuppressXFrameOptionsHeader = true` in [ApexPost.Web/Program.cs](../../../src/ApexPost.Web/Program.cs). The middleware's `DENY` and CSP `frame-ancestors 'none'` stay | Login now sends `DENY`. Test: `A_page_with_a_form_cannot_be_framed_at_all_and_names_no_server`. With the option set back to false it fails with `SAMEORIGIN` |
| SF-21 | HDR-06: the admin panel's CSP | Only `frame-ancestors 'self'` (set by Blazor). Nothing would stop an injected script from running | [AdminContentSecurityPolicy.cs](../../../src/ApexPost.Admin/Security/AdminContentSecurityPolicy.cs): `default-src 'self'; script-src 'self'; style-src 'self'; …; frame-ancestors 'none'`. The panel's two inline scripts were removed so it works under that policy: `<ImportMap />` (not needed, no modules are mapped) and the nav menu's `onclick`, now in `wwwroot/nav-menu.js` | Every screen visited in Edge with 0 CSP violations (dashboard, list, details, new, edit, delete dialog, open by number). Test: `Every_page_sends_the_strict_policy_and_has_no_inline_script_for_it_to_block` (sign-in and a signed-in page). With `<ImportMap />` put back, it fails |
| SF-22 | Found in the saved history, not by a test: the answer to CK-01's sign-in `POST /login` | The 302 after a successful admin sign-in carried the sign-in page as rendered from the posted form, with the password in the password field's `value` (in [after-fixes/items.json](after-fixes/items.json) it shows as `<redacted>`). A browser never shows that body, but a proxy or a log of answers keeps it. `NavigateTo` ends the response without throwing in this app (`BlazorDisableThrowNavigationException`), so the page rendered before the sign-in becomes the redirect's body. The panel's tests ran without that switch, so they had never seen it | [PasswordInput.cs](../../../src/ApexPost.Admin/Components/Shared/PasswordInput.cs): binds like `InputText` but never writes a `value`; the sign-in page uses it. The test project now sets the same switch as the app, so its in-memory panel behaves like the real one | Test: `The_password_is_never_sent_back_whether_the_sign_in_succeeds_or_not`, which failed with the password found in the 302 before the fix, and `PasswordInputTests`. All 183 other panel tests pass in the app's navigation mode |

The order matters: the sign-in tests (AUTH-09 to AUTH-11) run last, because they use up the sign-in limit, and a panel sign-in after them gets the "too many attempts" page, which is correct.

## Test matrix

"Before" is the run against `524fd6a`. Rows without a finding passed both times.

| ID | Area | Request | Expected | Before |
|---|---|---|---|---|
| AUTH-01 | Token | `GET /api/v2/shipments` with no token | 401, `WWW-Authenticate: Bearer` | Pass |
| AUTH-02 | Token | Expired token, correctly signed | 401 "The token expired" | Pass |
| AUTH-03 | Token | Courier token, role changed to Admin in Decoder, old signature | 401 | Pass |
| AUTH-04 | Token | `alg: none`, no signature | 401 | Pass |
| AUTH-05 | Token | Signed with another key | 401 | Pass |
| AUTH-06 | Token | Another audience | 401 | Pass |
| AUTH-07 | Token | Another issuer | 401 | Pass |
| AUTH-08 | Token | Token in the query string, not the header | 401 | Pass |
| AUTH-09 | Sign-in | Wrong password, and an unknown user | Both 401 with the same body | Pass |
| AUTH-10 | Sign-in | 6 more guesses in a minute (Repeater or Intruder) | 429 with `Retry-After` | Pass |
| AUTH-11 | Sign-in | Right password while limited | Still 429 | Pass |
| PART-01 | Partner | Partner route without a key | 401 | Pass |
| PART-02 | Partner | Wrong key | 401 | Pass |
| PART-03 | Partner | Admin bearer token, no key | 401 | Pass |
| PART-04 | Partner | Right key | 200, no phone or address | Pass |
| PART-05 | Partner | Key on the bearer-only route | 401 | Pass |
| AUTHZ-01 | Roles | Courier creates a shipment | 403 | Pass |
| AUTHZ-02 | Roles | Courier deletes a shipment | 403 | Pass |
| AUTHZ-03 | Roles | Admin changes a status (Courier only) | 403 | Pass |
| AUTHZ-04 | Roles | Admin uploads scans (Courier only) | 403 | Pass |
| IDOR-01 | Own data | Courier CR-1042 uploads a scan as CR-2077 | 403, nothing stored | Pass |
| IDOR-02 | Own data | CR-1042 uploads as `cr-1042` | 403 | Pass |
| IDOR-03 | Own data | Courier token without a courierId | 403 | Pass |
| IDOR-04 | Own data | One own scan and one of another courier | 403 for the whole upload | Pass |
| INJ-01 | Injection | `city=' OR 1=1--` | 200, no shipments | Pass |
| INJ-02 | Injection | Time-based SQL in `city` | No delay | Pass |
| INJ-03 | Injection | SQL in the tracking number of the path | 404 | Pass |
| INJ-04 | Injection | Unknown `status` | 400 | Pass |
| INJ-05 | Mass assignment | Create with `"status":"Delivered"` | Starts as Created | Pass |
| INJ-06 | Input | Malformed JSON | 400, no stack trace | Pass |
| INJ-07 | Input | Name too long, negative weight | 400 naming both fields | Pass |
| XSS-01 | XSS | Name `<script>alert(1)</script>` through the API | Returned as JSON, never HTML | Pass |
| XSS-02 | XSS | The same name shown in the admin panel | Encoded | Pass |
| XSS-03 | XSS | `branchCode=<script>…` in the Web catalogue | Not reflected | Pass |
| HDR-01 | Headers | API: caching | `no-store` | **Gap, SF-18** |
| HDR-02 | Headers | API: sniffing | `nosniff` | **Gap, SF-18** |
| HDR-03 | Headers | API: framing | `DENY` or `frame-ancestors 'none'` | **Gap, SF-18** |
| HDR-04 | Headers | API: `Server` | None | **Gap, SF-19** |
| HDR-05 | Headers | CORS preflight from another site | No `Access-Control-Allow-Origin` | Pass |
| HDR-06 | Headers | Admin CSP | A CSP | Pass, but weak: **SF-21** |
| HDR-07 | Headers | Admin `Server` | None | **Gap, SF-19** |
| HDR-08 | Headers | Web headers on the login page | CSP, nosniff, DENY | Pass, but `SAMEORIGIN`: **SF-20** |
| HDR-09 | Headers | Web `Server` | None | **Gap, SF-19** |
| HDR-10 | Transport | API over plain HTTP | 307 to HTTPS | Pass |
| CK-01 | Cookies | Admin session cookie | `__Host-`, Secure, HttpOnly, Strict | Pass |
| CK-02 | Cookies | Web sign-in cookie | Secure, HttpOnly, Strict | Pass |
| CK-03 | Cookies | Web antiforgery cookie | Secure, HttpOnly, Strict | Pass |
| CSRF-01 | CSRF | Admin sign-out without the token | 400 | Pass |
| CSRF-02 | CSRF | Web sign-out without the token | 400 | Pass |
| WIDOR-01 | Branch | BR-NORTH clerk opens the BR-SOUTH dashboard | Access denied | Pass |
| WIDOR-02 | Branch | Label of SHP-0003 (BR-EAST) | Access denied | Pass |
| WIDOR-03 | Branch | Label of SHP-0001 (own branch), the control | 200 | Pass |
| WIDOR-04 | Branch | Money order MO-0002 (BR-SOUTH) | Access denied | Pass |
| WIDOR-05 | Branch | Clerk opens staff administration | Access denied | Pass |

## Setting up Burp

1. Install Burp Suite Community and start a temporary project with the defaults.
2. **Proxy → Proxy settings:** keep the listener on loopback only. Here it is `127.0.0.1:8081`, because another program already used 8080.
3. Turn Intercept off and use **HTTP history**. A browser goes through Burp with Burp's own browser (**Proxy → Intercept → Open browser**), which trusts Burp's CA. A script goes through it with `HTTPS_PROXY=http://127.0.0.1:8081` and Burp's CA (from `http://burp/cert`) given to that process only. Nothing is installed in Windows' certificate store.
4. **History filter:** "Show only in-scope items", or, as here, a regex on the label: `X-Test-Run: (before|after)\s`, so only the two runs are listed and saved.
5. Use no other targets. Burp's active scanner is not in Community, and no scan is run.

Getting tokens and keys, and each request ready to paste into Repeater: [requests.md](requests.md).

## The report in the repository

Burp Community cannot export a report. Both runs were saved from HTTP history in one XML file, outside the repository, and turned into a redacted report by [scripts/burp/Export-BurpReport.ps1](../../../scripts/burp/README.md), the counterpart of the SonarQube export. `-Run before` and `-Run after` pick each run by its label:

| Folder | Holds |
|---|---|
| [before-fixes/](before-fixes/summary.md) | 74 requests: 18 setup (tokens, a test shipment) and 56 labelled with 47 test IDs. The other 7 tests are read from another test's answer: HDR-02 to HDR-04 from HDR-01's, HDR-07 from HDR-06's, HDR-09 from HDR-08's, CK-03 from CK-02's and XSS-01 from the shipment created in setup. `summary.md` shows the API with no `Cache-Control`, `X-Content-Type-Options` or `X-Frame-Options`, `Server: Kestrel` everywhere, and `X-Frame-Options: SAMEORIGIN` on the Web login |
| [after-fixes/](after-fixes/summary.md) | The same 74 requests after the fixes: `no-store`, `nosniff` and `DENY` on every API answer, and no `Server` header |

`items.json` in each folder has every request and response. Bearer tokens, cookies, the partner key, passwords, antiforgery tokens and Blazor's protected state are replaced by `<redacted>`. The bodies are cut at 2,000 characters. The XML was deleted after the export.

## Screenshots

Taken in Burp during the two runs, in [../screenshots/](../screenshots/). Bearer tokens and cookie values are covered with a grey "redacted" box. The tokens in `burp-tampered-token.png` and `burp-alg-none.png` are left visible: they are the evidence, and neither is accepted.

| File | Shows |
|---|---|
| [burp-proxy-listener.png](../screenshots/burp-proxy-listener.png) | The proxy listener, on `127.0.0.1:8081` only |
| [burp-history.png](../screenshots/burp-history.png) | HTTP history, filtered to the labelled runs |
| [burp-headers-before.png](../screenshots/burp-headers-before.png) | HDR-01 before: a recipient's name, phone and address with `Server: Kestrel` and none of the security headers |
| [burp-headers-after.png](../screenshots/burp-headers-after.png) | HDR-01 after: `no-store`, `nosniff`, `DENY`, CSP, `no-referrer`, no `Server` (SF-18, SF-19) |
| [burp-web-xfo-before.png](../screenshots/burp-web-xfo-before.png) | HDR-08 before: the Web login with `X-Frame-Options: SAMEORIGIN` |
| [burp-web-xfo-after.png](../screenshots/burp-web-xfo-after.png) | HDR-08 after: `DENY` (SF-20) |
| [burp-admin-csp-before.png](../screenshots/burp-admin-csp-before.png) | HDR-06 before: the admin CSP is only `frame-ancestors 'self'` |
| [burp-admin-csp-after.png](../screenshots/burp-admin-csp-after.png) | HDR-06 after: the full policy (SF-21) |
| [burp-decoder-jwt.png](../screenshots/burp-decoder-jwt.png) | Decoder: a courier token's claims decoded, the role changed to Admin, encoded again |
| [burp-tampered-token.png](../screenshots/burp-tampered-token.png) | AUTH-03: the changed token refused, 401 `invalid_token` |
| [burp-alg-none.png](../screenshots/burp-alg-none.png) | AUTH-04: an `alg: none` token refused, 401 |
| [burp-repeater-idor.png](../screenshots/burp-repeater-idor.png) | Repeater: courier CR-1042 posts a scan as CR-2077, 403 with the reason |
| [burp-idor-scan.png](../screenshots/burp-idor-scan.png) | IDOR-01 from the run: 403 |
| [burp-sqli.png](../screenshots/burp-sqli.png) | INJ-01: `city=' OR 1=1--` returns no shipments |
| [burp-widor.png](../screenshots/burp-widor.png) | WIDOR-02: the BR-NORTH clerk sent to Access denied for a BR-EAST label |
| [burp-rate-limit.png](../screenshots/burp-rate-limit.png) | AUTH-10: 429 with `Retry-After: 60` |
