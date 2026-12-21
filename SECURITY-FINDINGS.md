# ApexPost security findings (Week 6, A2: static analysis)

This file covers the static security review of the whole solution. It looks for SQL injection, cross-site scripting (XSS), insecure storage and hardcoded secrets, including in the Git history. It also covers dependency vulnerabilities. Every finding is in [the table in section 3](#3-findings) with its tool, its location, a severity and one of three outcomes: fixed, false positive or accepted risk. Fixes have a test that fails without them.

The code-quality side of the SonarQube work is in [QUALITY-REPORT.md](QUALITY-REPORT.md). The API's security design (JWT bearer tokens, roles, partner keys and HTTPS) is in [SECURITY.md](SECURITY.md). All evidence files are indexed in [docs/week6/README.md](docs/week6/README.md).

## 1. Tools and how they were run

| Tool | What it checks | How it ran | Evidence |
|---|---|---|---|
| SonarQube Community 26.11 | 34 vulnerability rules in the quality profile "ApexPost way", for example S2077 (SQL from strings), S2068 and S6418 (hardcoded credentials and secrets), S5344 (password hashing), S2092 and S3330 (cookie flags). It also checks security hotspots | `scripts/sonar/Invoke-SonarAnalysis.ps1` on every step. The quality gate "Apex" fails on any new issue and on any unreviewed hotspot. After the S3 fixes: 0 vulnerabilities, 0 hotspots, 0 new issues, gate passed | [docs/week6/sonar/s3-sast](docs/week6/sonar/s3-sast/summary.md) |
| .NET security analyzers (CA2100, CA3xxx, CA5xxx) | SQL built from strings, weak cryptography, insecure randomness, missing HTTP verb attributes, insecure deserialization and others | Every rule is on in every project through the root [Directory.Build.props](Directory.Build.props) (`AnalysisModeSecurity=All`). CI builds with `-warnaserror`, so a new finding fails the build | This file, section 3 |
| `dotnet list package --vulnerable --include-transitive` | Known CVEs in direct and transitive NuGet packages | Run on the baseline, after the fix and again for S3. NuGet audit also runs on every restore | [docs/week6/security/](docs/week6/security) |
| gitleaks 8.30 (Docker, `--redact`) | Secrets in every commit of the history, and in the files on disk | `gitleaks git` over all 135 commits, and `gitleaks dir` over `src`, `tests`, `docs`, `scripts`, `tools` and `.github`. False positives are recorded in [.gitleaks.toml](.gitleaks.toml) | [docs/week6/security/gitleaks-s3.md](docs/week6/security/gitleaks-s3.md) |
| Semgrep 1.188 (Docker, `--metrics=off`) with two project rules | Unencoded Razor output (`@Html.Raw`, `MarkupString`, `HtmlString`), which no other tool here reads, and raw EF Core SQL built from strings | `semgrep scan --config tools/semgrep --error` on the demo branch before and after the fix, and on the main line | [tools/semgrep/apexpost-security.yml](tools/semgrep/apexpost-security.yml), [docs/week6/security/vuln-demo/](docs/week6/security/vuln-demo) |
| Manual review | The four categories below, read file by file where a scanner has no rule (data at rest, logs, key storage) | Section 2 | Section 2 and the tests named there |

**Severity scale.** A Sonar issue keeps Sonar's severity. A CVE keeps its advisory's severity. Everything else is rated by what an attacker would gain in this app:

- **High** means another user's session or data.
- **Medium** means weaker protection that still needs a second weakness to exploit.
- **Low** means hardening, or a demo-only path.

## 2. Review by category

### SQL injection: no real instance

**What runs raw SQL.** There are two places, and in both the input becomes a parameter, never SQL text:

- [AuditedSetBasedWrites.cs:65](src/ApexPost.Infrastructure/Auditing/AuditedSetBasedWrites.cs#L65) uses `SqlQueryRaw` with a typed `SqlParameter` (`@CategoryCode`, `varchar(n)`).
- [EfStockAdjustments.cs:21](src/ApexPost.Infrastructure/Persistence/StoredProcedures/EfStockAdjustments.cs#L21) and [EfBranchReportQueries.cs:20, 31 and 42](src/ApexPost.Infrastructure/Queries/EfBranchReportQueries.cs#L20) call the stored procedures through `SqlQuery($"EXEC …")`. EF Core turns each interpolated value into a `DbParameter`.

**The procedures.** They use their parameters directly, and none of them builds SQL with `EXEC` or `sp_executesql`. The `EXEC(N'…')` lines in the migrations folder are EF Core's generated idempotent script, not runtime code.

**Everything else** goes through LINQ, which is always parameterized.

**Tests.** [SqlInjectionTests](tests/ApexPost.Infrastructure.IntegrationTests/Sql/SqlInjectionTests.cs) runs against a real SQL Server and records each command that EF sends:

| Test | Payload | What it shows |
|---|---|---|
| `The_raw_price_query_treats_an_injected_category_as_a_value_that_matches_no_product` | `' OR 1=1 --`, `x' OR 'a'='a` and `'; DELETE dbo.Products--` | No product is repriced and the price is unchanged. The command text stays `WHERE CategoryCode = @CategoryCode`, the payload is not in it, and the payload is the value of `@CategoryCode` |
| `The_stored_procedure_call_stores_an_injected_reason_verbatim_and_runs_nothing_else` | `Count'); DROP TABLE dbo.StockAdjustments; --` as the adjustment reason | The stock changes as asked and the reason is stored exactly as typed. The `EXEC` text contains no `DROP TABLE`, and the payload is a parameter value |

**Scanners.** SonarQube S2077, the EF Core analyzers EF1002 and EF1003 (part of every build) and the Semgrep rule `apexpost-ef-raw-sql-built-from-strings` report nothing on the main line.

- The .NET analyzers report one CA2100 warning, in a test helper (SF-11). It is a false positive.
- Because there is no real instance, a labelled demo was added on `week6-vuln-demo`, caught and then fixed (SF-D1, section 5).

### Cross-site scripting: no real instance

- **Encoding.** Every value on every page goes through Razor's HTML encoding. The solution has no `Html.Raw`, `HtmlString` or `MarkupString`, and `wwwroot/js/site.js` is empty, so no script writes HTML.
- **Content Security Policy.** `SecurityHeadersMiddleware` sends `script-src 'self'`, so an injected inline script would not run even if one got through. It also sends `nosniff`, `X-Frame-Options: DENY` and a `Referrer-Policy`.
- **Test.** `A_stored_script_in_a_staff_name_is_shown_as_text_and_the_policy_forbids_inline_script` in [AuthenticationTests](tests/ApexPost.Web.IntegrationTests/AuthenticationTests.cs) stores `<script>alert('xss')</script><img src=x onerror=alert(1)>` as a staff name.
  - The page shows it as encoded text.
  - The response carries `script-src 'self'`.
- **Scanner.** Semgrep with the project rule `apexpost-razor-unencoded-output` finds no `Html.Raw`, `MarkupString` or `HtmlString` on the main line ([semgrep-main.txt](docs/week6/security/vuln-demo/semgrep-main.txt)).
- **Demo.** Because there is no real instance, a labelled demo was added on `week6-vuln-demo`, caught and then fixed (SF-D2, section 5).

### Insecure storage: two fixed, three accepted

**Data-protection keys (SF-05, fixed).**

- **What they protect.** These keys sign and encrypt the sign-in cookie, the antiforgery tokens and TempData. Anyone who can read them can forge a signed-in session.
- **The finding.** The Web app wrote them to `App_Data/data-protection-keys` as plain XML, and each key file said "Warning: the key below is in an unencrypted form".
- **The fix.** On Windows they are now encrypted at rest with DPAPI ([Program.cs:108-109](src/ApexPost.Web/Program.cs#L108-L109)). Only the Windows account that runs the app can decrypt them.
- **The test.** `On_windows_the_data_protection_keys_are_encrypted_at_rest` reads the key file that the app writes.
  - It expects `<encryptedSecret decryptorType=` and the DPAPI decryptor, and no "unencrypted form".
  - It failed with the DPAPI line removed.
- **History.** The folder is git-ignored. `git log --all` shows that no key file was ever committed: commit 2682064 tracked only the JSON files.
- **The old key.** The plain key a developer already has on disk stays readable until it is deleted (SF-06).

**Password hashing work factor (SF-07, fixed).**

- **The finding.** `Pbkdf2PasswordHasher` used 210,000 iterations of PBKDF2-HMAC-SHA256. OWASP's Password Storage Cheat Sheet gives 600,000 for SHA-256; 210,000 is its figure for SHA-512.
- **The fix.** New hashes use 600,000 ([Pbkdf2PasswordHasher.cs:20](src/ApexPost.Infrastructure/Security/Pbkdf2PasswordHasher.cs#L20)).
- **Old hashes.** Each stored hash records its own iteration count (`PBKDF2-SHA256$iterations$salt$hash`), so hashes made with 210,000 still verify.
- **The test.** `The_default_work_factor_meets_the_owasp_figure_for_sha256_and_older_hashes_still_verify` checks the new default and that an old 210,000 hash still verifies.

**Courier offline database (SF-08, accepted risk).**

- **The finding.** The courier app keeps unsent scans in Couchbase Lite 4.1 Community, which is not encrypted ([CourierDatabase.cs:39](src/ApexPost.Courier.Offline/Storage/CourierDatabase.cs#L39)). Database encryption exists only in the Enterprise edition.
- **What it holds.** A scan holds a tracking number, scan type, courier ID, depot or location name, time and a free-text note of at most 500 characters. It holds no recipient name, address, password or token.
- **Where tokens are.** The access token is held in memory only (`InMemoryTokenStore`).
- **The mitigation.** The device's own disk encryption is the control.
- **Since S12.** A synced scan is purged from the device 7 days after the upload (SF-24), so the database holds only what is still to send, what the server refused, and the last week's work. The courier client's whole review is [MOBILE-SECURITY.md](MOBILE-SECURITY.md).

**Logs (SF-14, accepted risk).**

- **What is logged.** Request logs contain the path only. Data-change audits log column names, never values. Since S5 every log event is masked before it is written: passwords, tokens, API keys and personal data, including the values a database error quotes (SF-16). The rules and the tests that prove them are in [OBSERVABILITY.md](OBSERVABILITY.md).
- **The finding.** Security events (failed sign-ins, refused requests) log the client IP address ([AuditTrailLogger.cs:29](src/ApexPost.Infrastructure/Auditing/AuditTrailLogger.cs#L29)), and an IP address is personal data under GDPR.
- **Why it is kept.** It is needed to investigate an attack, so it is kept on purpose. Only Auditors and Administrators can see security events, on the audit log screen.

### Hardcoded secrets: none real, in code or in history

**Configuration files.** The six `appsettings*.json` files contain no secret.

- The connection strings for development are in user-secrets, outside the repository.
- CI generates the SQL Server `sa` password with `openssl rand` on each run and masks it.
- The tests generate their JWT signing keys with `RandomNumberGenerator.GetBytes(32)`.
- `TestPassword = "test-only-password"` and the partner key in `PartnerApiTests` are fictional constants that only work against the test host.

**The Git history.** gitleaks reported 244 matches across all 135 commits, every one of them false. None is a credential, so nothing needed rotating.

- 242 are the `key` fields of the Sonar exports under `docs/week6/sonar/` (SF-03).
- 2 are the truncated example token in an older SECURITY.md (SF-04).

Both cases are recorded in [.gitleaks.toml](.gitleaks.toml), and a rescan with it finds nothing.

**The files on disk.** gitleaks found one more match in the working tree, the plain local key file described above (SF-06). It is git-ignored and was never committed.

**SonarQube.** Sonar's one secret finding (S6418, SF-02) is the user-secrets ID, which is not a secret.

**The token endpoint.** `/dev/token` signs a token for any role. It is mapped only in Development ([Api/Program.cs:91-95](src/ApexPost.Api/Program.cs#L91-L95)), and `Outside_development_there_is_no_token_endpoint` in [DevelopmentTokenTests](tests/ApexPost.Api.IntegrationTests/Security/DevelopmentTokenTests.cs) shows that it answers 404 in Production and Staging.

## 3. Findings

"Fix commit" is the commit that made the change. For a false positive it is the commit that recorded the reason; for an accepted risk it is a dash.

| ID | Tool | Category | File:line | Severity | Status | Fix commit | Reasoning |
|---|---|---|---|---|---|---|---|
| SF-01 | `dotnet list package --vulnerable` (NuGet audit) | Vulnerable dependency | [ApexPost.Api.csproj:26](src/ApexPost.Api/ApexPost.Api.csproj#L26) (the test projects get the pin through their reference to the API) | High | Fixed | a83b068 | Transitive `Microsoft.Bcl.Cryptography` 10.0.2 (CVE-2026-128145, GHSA-jhxf-6qff-p2jg, denial of service) came in through JwtBearer. It is pinned to the patched 10.0.16. The S3 rescan finds no vulnerable package in any of the 18 projects ([vulnerable-packages-s3.txt](docs/week6/security/vulnerable-packages-s3.txt)) |
| SF-02 | SonarQube S6418 | Hardcoded secrets | [ApexPostDesignTimeDbContextFactory.cs:17](src/ApexPost.Infrastructure/Persistence/ApexPostDesignTimeDbContextFactory.cs#L17) | Blocker (Sonar) | False positive | 8af4ed7 | `WebUserSecretsId` is the UserSecretsId of ApexPost.Web: the name of the folder that holds the local user-secrets file, the same GUID that is in ApexPost.Web.csproj. It grants nothing. The secret itself is in that file, outside the repository. Resolved on the server with this reason by `scripts/sonar/Resolve-FalsePositives.ps1` |
| SF-03 | gitleaks `generic-api-key` (history) | Hardcoded secrets | `docs/week6/sonar/*/issues.json` and `gate.json`, 242 matches | None | False positive | fd51750 | The values are the `key` fields of Sonar's exported issues and gate conditions: server-side IDs (UUIDs) that identify a record and grant no access. The exports are allowlisted by path in `.gitleaks.toml` |
| SF-04 | gitleaks `generic-api-key` (history) | Hardcoded secrets | SECURITY.md:82 in commits 0cb619e and 29fcb06 | None | False positive | fd51750 | `"accessToken": "eyJhbGciOiJIUzI1NiIs..."` is a 25-character example: the start of a JWT header (`{"alg":"HS256",`) with no payload or signature. That exact text is allowlisted in `.gitleaks.toml` |
| SF-05 | Manual review, confirmed by gitleaks `dir` | Insecure storage | [ApexPost.Web/Program.cs:108](src/ApexPost.Web/Program.cs#L108) | High | Fixed | fd51750 | Data-protection keys, which sign the session cookie, were stored unencrypted. On Windows they are now protected with DPAPI. Test: `On_windows_the_data_protection_keys_are_encrypted_at_rest` |
| SF-06 | gitleaks `dir` (working tree) | Insecure storage | `src/ApexPost.Web/App_Data/data-protection-keys/key-9a5f8baa-….xml:2` (local, git-ignored) | Medium | Fixed (key rotated) | – (local file) | This is the plain key written before SF-05, on the developer machine only, and never committed. It is rotated by deleting it: the app writes a new, DPAPI-protected key on start. The only effect is that existing sign-ins end. The file was deleted after S3 (checked on 2026-12-14) |
| SF-07 | Manual review (OWASP Password Storage Cheat Sheet) | Insecure storage | [Pbkdf2PasswordHasher.cs:20](src/ApexPost.Infrastructure/Security/Pbkdf2PasswordHasher.cs#L20) | Medium | Fixed | fd51750 | PBKDF2-HMAC-SHA256 went from 210,000 to 600,000 iterations. Old hashes still verify, because the count is stored in each hash. Existing hashes are not upgraded when a user signs in: they move to 600,000 when the password is next set. Test: `The_default_work_factor_meets_the_owasp_figure_for_sha256_and_older_hashes_still_verify` |
| SF-08 | Manual review | Insecure storage | [CourierDatabase.cs:39](src/ApexPost.Courier.Offline/Storage/CourierDatabase.cs#L39) | Low | Accepted risk | – | Couchbase Lite Community cannot encrypt. The database holds scans: tracking number, courier ID, location, time and a short note. It holds no recipient data, password or token, and the token is kept in memory. The device's disk encryption is the control. Since S12 a synced scan is also removed from the device 7 days after the upload (SF-24). Revisit if notes start carrying personal data or the Enterprise edition is licensed. The full review of the courier client is [MOBILE-SECURITY.md](MOBILE-SECURITY.md) |
| SF-09 | .NET analyzers CA5394 | Insecure randomness | [ShipmentTour.cs:27](src/ApexPost.Client.Consumer/ShipmentTour.cs#L27) | Low | Fixed | fd51750 | The demo consumer made tracking numbers with `Random.Shared`, which is predictable. A guessable tracking number lets someone look up a stranger's parcel, so it now uses `RandomNumberGenerator.GetInt32` |
| SF-10 | .NET analyzers CA5395 (×3) | Missing HTTP verb (CSRF surface) | [HomeController.cs:9, 15 and 21](src/ApexPost.Web/Controllers/HomeController.cs#L9) | Low | Fixed | fd51750 | Index, Privacy and Error accepted every HTTP verb, although none of them changes anything. Accepting only GET keeps the surface to what is needed. They are now `[HttpGet]`. Test: `The_public_pages_render_for_a_visitor_and_the_error_page_shows_only_a_request_id` expects 405 for a POST to each |
| SF-11 | .NET analyzers CA2100 | SQL injection | [TrackingPersistenceTests.cs:353](tests/ApexPost.Infrastructure.IntegrationTests/Sql/TrackingPersistenceTests.cs#L353) | None | False positive | fd51750 | A test helper runs SQL text read from the repository's own scripts, or DDL built from a user name the test itself generated. No request input reaches it. It is suppressed on that one method with this justification; the rule stays on everywhere else |
| SF-14 | Manual review | Insecure storage (personal data in logs) | [AuditTrailLogger.cs:29](src/ApexPost.Infrastructure/Auditing/AuditTrailLogger.cs#L29) | Low | Accepted risk | – | Security events log the client IP address, which is personal data. It is kept on purpose, to investigate attacks, and only Auditors and Administrators can see security events. No other log holds personal data: since S5 that is tested ([OBSERVABILITY.md §5](OBSERVABILITY.md#5-what-is-never-logged)), and the one leak the tests found is SF-16 |
| SF-15 | Manual review | Insecure storage | [ApexPost.Web/Program.cs:109](src/ApexPost.Web/Program.cs#L109) | Low | Accepted risk | – | DPAPI exists only on Windows, so on Linux the key ring stays unencrypted. The app is developed and run on Windows. A Linux host would protect the ring with a certificate (`ProtectKeysWithCertificate`) or store it in a key vault |
| SF-16 | Manual review in S5 (the test runs' own log files) | Insecure storage (personal data in logs) | [SensitiveExceptionSink.cs:13](src/ApexPost.Observability/Logging/SensitiveExceptionSink.cs#L13) | Medium | Fixed | 2697317 | When SQL Server refused a duplicate staff email, EF Core logged the exception at Error, and its text quoted the value: "The duplicate key value is (admin@example.test)". It was found 8 times in one test run's files. Exception text bypassed every property-level control, before Serilog as well as with it. The exception is now masked before any sink writes it, and `MaskText` also masks the values SQL Server quotes (duplicate key, truncated value, failed conversion). Tests: `Data_that_a_SQL_Server_error_quotes_is_masked`, `An_exception_whose_text_holds_personal_data_is_written_masked_with_its_type_and_stack`, Web `No_password_token_cookie_or_staff_detail_is_written_to_any_sink`. See [OBSERVABILITY.md §5](OBSERVABILITY.md#5-what-is-never-logged) |
| SF-17 | NuGet audit (NU1903, at restore) in S7 | Vulnerable dependency | [ApexPost.Admin.Tests.csproj](tests/ApexPost.Admin.Tests/ApexPost.Admin.Tests.csproj) | High | Fixed | 956ea8b | The admin panel's new test project brought in bunit 2.15.2. Through `Microsoft.AspNetCore.Components.Forms` 10.0.13, bunit asks for `Microsoft.Extensions.Validation` 10.0.13, which is flagged by GHSA-rqwp-67g9-2w53. As with SF-01, the patched 10.0.16 is pinned, and `dotnet list package --vulnerable --include-transitive` then reports nothing for the project. The panel itself does not take the package (it uses the shared framework). CI's `-warnaserror` would have stopped the build otherwise |
| SF-18 | Burp Suite (S10, HDR-01 to HDR-03) | Missing security headers (personal data cached) | [ApiSecurityHeaders.cs](src/ApexPost.Api/Security/ApiSecurityHeaders.cs) | Medium | Fixed | [a931f64](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/a931f64) | The API sent no `Cache-Control`, `X-Content-Type-Options`, `X-Frame-Options` or CSP, including on answers with a recipient's name, phone and address, so a browser or shared cache could keep them. Every answer now gets `no-store` (unless it sets its own), `nosniff`, `DENY`, `default-src 'none'; frame-ancestors 'none'` (only `frame-ancestors` for Swagger UI) and `no-referrer`. Tests: `ResponseHeaderTests`. See [docs/week6/burp](docs/week6/burp/README.md) |
| SF-19 | Burp Suite (S10, HDR-04, HDR-07, HDR-09) | Information disclosure | `Program.cs` of the API, admin panel and Web app | Low | Fixed | [a931f64](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/a931f64) | All three answered with `Server: Kestrel`. Kestrel's `AddServerHeader` is now false. Tests: `Kestrel_sends_no_server_header` (API, admin) and `A_page_with_a_form_cannot_be_framed_at_all_and_names_no_server` (Web) |
| SF-20 | Burp Suite (S10, HDR-08) | Weakened framing protection | [ApexPost.Web/Program.cs](src/ApexPost.Web/Program.cs) | Low | Fixed | [a931f64](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/a931f64) | Antiforgery added `X-Frame-Options: SAMEORIGIN` to every page with a form, replacing the middleware's `DENY`. The existing test only looked at `/health`, which has no form. `SuppressXFrameOptionsHeader = true`; CSP `frame-ancestors 'none'` was already sent. Test: `A_page_with_a_form_cannot_be_framed_at_all_and_names_no_server` |
| SF-21 | Burp Suite (S10, HDR-06) | XSS defence in depth (weak CSP) | [AdminContentSecurityPolicy.cs](src/ApexPost.Admin/Security/AdminContentSecurityPolicy.cs) | Medium | Fixed | [a931f64](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/a931f64) | The admin panel's only CSP was Blazor's `frame-ancestors 'self'`. It now sends a `'self'`-only policy with no inline script or style. The two inline scripts it had (`<ImportMap />` and the nav menu's `onclick`) were removed; every screen was visited in Edge with 0 violations. Test: `Every_page_sends_the_strict_policy_and_has_no_inline_script_for_it_to_block` |
| SF-22 | Burp Suite (S10, the saved history of CK-01) | Sensitive data in a response (password echoed) | [PasswordInput.cs](src/ApexPost.Admin/Components/Shared/PasswordInput.cs), [Login.razor](src/ApexPost.Admin/Components/Pages/Login.razor) | Low | Fixed | [75a6f5e](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/75a6f5e) | Found while reviewing the history saved from Burp: the 302 after a successful admin sign-in carried the sign-in page as rendered from the posted form, with the password in the password field's `value`. A browser never shows that body, but a proxy or a log of answers keeps it. Cause: `NavigateTo` ends the response without throwing (`BlazorDisableThrowNavigationException`), so the page already rendered becomes the redirect's body. The tests had not seen it because their runtimeconfig lacked that switch and ran the other mode; the test project now sets it too. Fix: `PasswordInput` never renders a value. Tests: `The_password_is_never_sent_back_whether_the_sign_in_succeeds_or_not` (fails without the fix) and `PasswordInputTests` |
| SF-23 | Manual review (S12, MOBILE-SECURITY.md) | Cleartext traffic | [CourierAppHost.cs](src/ApexPost.Courier/CourierAppHost.cs) | Low | Fixed | [e138447](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/e138447) | The courier app checked that the API address uses HTTPS (plain HTTP only to this machine), but accepted any `http://` address for `Telemetry:OtlpEndpoint`. Its spans name tracking numbers, in their tags and in the URLs of the API calls, so a collector on another machine would have received them in clear text. The endpoint now follows the API address's rule. Tests: `An_otlp_endpoint_over_plain_http_to_another_machine_stops_the_start_with_its_reason`, `An_otlp_endpoint_over_https_or_on_this_machine_is_accepted` |
| SF-24 | Manual review (S12, MOBILE-SECURITY.md) | Insecure storage (data kept longer than needed) | [SyncService.cs](src/ApexPost.Courier.Core/Sync/SyncService.cs), [CouchbaseScanRepository.cs](src/ApexPost.Courier.Offline/Storage/CouchbaseScanRepository.cs) | Low | Fixed | [e138447](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/e138447) | Every synced scan stayed in the unencrypted device database for good (SF-08), with the location and note the courier typed, although the server already had it. A synced scan now records when it was uploaded, and after each sync the scans uploaded more than `Courier:Retention:KeepSyncedScansFor` ago (7 days) are purged. Pending and refused scans stay. SQLite can still hold the freed bytes until it reuses the space, which a test run showed; Couchbase Lite Community has no secure delete, so disk encryption stays the control. Tests: `ScanRetentionTests`, `Purging_removes_only_the_scans_the_server_took_before_the_cutoff` |
| SF-25 | Manual review (S12, MOBILE-SECURITY.md) | Authentication (offline sign-in) | [LoginScreen.cs](src/ApexPost.Courier/Screens/LoginScreen.cs) | Low | Accepted risk | – | Signing in offline takes a courier ID with no check, so whoever holds a device can record scans under another courier's ID. They are uploaded when that courier next signs in with a real token on the device. The server still accepts scans only under the token's own courier ID, and the courier sees them on Pending Scans first. Offline work without a server is the point of the app, so it is kept; a phone app would allow it only for the courier whose token was last verified on the device |
| SF-26 | SonarQube S6444 (the final run, S13) | Denial of service (regular expression without a timeout) | [ShipmentForms.cs](src/ApexPost.Admin/Shipments/ShipmentForms.cs) (`TrackingNumbers`) | Minor (Sonar) | Fixed | [a1d77bc](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/a1d77bc) | The admin panel matched the tracking number the admin types or pastes, in the form and in the open-by-number box, with a regex that had no match timeout. The pattern is anchored and simple, so no input found makes it slow, but an unbounded match on free text is the risk the rule names, and the fix costs nothing. The regex is now generated at build time (`[GeneratedRegex]`) with a 100 ms timeout, and the form's `[RegularExpression]` has the same timeout instead of the framework's 2 seconds. Found because the final SonarQube run covered the admin panel for the first time (QUALITY-REPORT.md §5). Tests: `Matching_a_tracking_number_is_bounded_in_time` (fails without the fix: 2,000 ms instead of 100), `A_very_long_pasted_text_is_refused_as_a_tracking_number` |
| SF-D1 | EF Core analyzer EF1003 (also in SonarQube as an external issue), Semgrep `apexpost-ef-raw-sql-built-from-strings`, demo tests | SQL injection (labelled demo) | `src/ApexPost.Infrastructure/VulnerableDemo/DemoProductSearch.cs:16` on `week6-vuln-demo` (added in ad5d998) | High | Fixed (demo branch) | b8d9f5e | There is no real instance, so a labelled one was added: a product search that concatenated the term into `SqlQueryRaw`. `' OR 1=1 --` returned every product, and a `UNION` put staff codes on the page. The fix uses `SqlQuery` with an interpolated string (a parameter) and escapes LIKE's wildcards. See section 5 |
| SF-D2 | Semgrep `apexpost-razor-unencoded-output`, demo tests | XSS (labelled demo) | `src/ApexPost.Web/Views/VulnerableDemo/ProductSearch.cshtml:22` on `week6-vuln-demo` (added in ad5d998) | High | Fixed (demo branch) | b8d9f5e | The same page echoed the term with `Html.Raw`, so `<img src=x onerror=…>` became markup. The fix is `@Model.Term`, which Razor encodes. The CSP blocks the inline handler, but the page was still open to HTML injection. Neither SonarQube nor the .NET analyzers read Razor markup, which is why the Semgrep rule exists. See section 5 |

SF-12 and SF-13 are not used. They were set aside for real SQL injection and XSS findings, and the review in section 2 found none.

## Burp testing (A3)

The running apps were tested on localhost with 54 requests, all sent through Burp Suite Community's proxy: tokens, partner keys, roles, a courier's own scans, injection, XSS, headers, cookies, CSRF and the Web app's branch checks. Against the code before the fixes (`524fd6a`), 48 passed. The 6 gaps were all response headers, and became SF-18 to SF-21. After the fixes all 54 pass. Tampered tokens and IDOR were also tried by hand in Repeater and Decoder. Reading the saved history afterwards showed one more issue that no test asked about: the admin sign-in's redirect echoed the password (SF-22, fixed on its own branch). The test matrix, both runs, the redacted reports saved from Burp's history and the screenshots are in [docs/week6/burp](docs/week6/burp/README.md).

## 4. Suppressions and allowlists

| Where | What | Why |
|---|---|---|
| [TrackingPersistenceTests.cs:353](tests/ApexPost.Infrastructure.IntegrationTests/Sql/TrackingPersistenceTests.cs#L353) | `[SuppressMessage("Security", "CA2100")]` on one test method | SF-11 |
| [.gitleaks.toml](.gitleaks.toml) | Path `^docs/week6/sonar/.+\.json$` | SF-03. The default rules still apply to every other file |
| [.gitleaks.toml](.gitleaks.toml) | The exact text `eyJhbGciOiJIUzI1NiIs...` | SF-04. A real token would be longer, so it would still be reported |
| SonarQube server | S6418 resolved as false positive, with a comment | SF-02, through `scripts/sonar/Resolve-FalsePositives.ps1` |
| [ApexPost.Branch.csproj](src/ApexPost.Branch/ApexPost.Branch.csproj) | `NoWarn` for CA5392 on the Windows target of the .NET MAUI app only | Added in Week 7. The rule reports `UndockedRegFreeWinRT-AutoInitializer.cs`, a start-up file that Microsoft's Windows App SDK package compiles into the app. The project itself has no P/Invoke. |

## 5. The labelled demo: `week6-vuln-demo` (kept off the main line)

The review found no real SQL injection or XSS. To show the scanners and tests would catch one, the branch [`week6-vuln-demo`](https://github.com/NarendraDappili/ApexPostLogisticsRepo/tree/week6-vuln-demo) adds both to one small page and then fixes them. It starts from `week6-security-admin` at 3d3e541. The branch is pushed so the two commits can be read. On 14 December 2026 it was merged into `week6-security-admin` by mistake (PR #80, merge commit 181b26b). By then the branch held only the fixed code, but the merge put the demo page into the app and the vulnerable commit into the integration branch's history. The merge was reverted the same day on `week6-s04-revert-demo-merge` (PR #81, a414bf9), before anything reached `master`. History is not rewritten on a shared branch, so once `week6-security-admin` is merged into `master`, both demo commits are in `master`'s history as well, with the merge and its revert after them. The demo page exists only in the commits between that merge and its revert: no commit on `master`'s own line (`git log --first-parent master`) has a `VulnerableDemo` file, before or after `week6-security-admin` is merged. Every demo file opens with a "VULNERABLE DEMO" banner.

| Commit | What it does |
|---|---|
| [ad5d998](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/ad5d998) (vulnerable) | Adds `GET /VulnerableDemo/ProductSearch?term=…` for any signed-in user. `DemoProductSearch` concatenates the term into `SqlQueryRaw` (SF-D1), and the view shows the term through `@Html.Raw` (SF-D2). It also adds `VulnerableDemoTests`, which state what a safe search must do |
| [b8d9f5e](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/b8d9f5e) (fixed) | `SqlQuery($"… LIKE {pattern} ESCAPE '\'")` sends the term as a parameter, with `%`, `_` and `[` escaped. The view writes `@Model.Term`. One test is added for the wildcards |

**What caught it, before and after the fix.** The evidence files are in [docs/week6/security/vuln-demo/](docs/week6/security/vuln-demo) and [docs/week6/sonar/](docs/week6/sonar).

| Check | ad5d998 (vulnerable) | b8d9f5e (fixed) |
|---|---|---|
| `dotnet build -warnaserror`, as in CI | **Fails**: `error EF1003` at `DemoProductSearch.cs(16,21)`, "Method 'SqlQueryRaw' inserts concatenated strings directly into the SQL" ([build-vulnerable.txt](docs/week6/security/vuln-demo/build-vulnerable.txt)) | 0 warnings, 0 errors ([build-fixed.txt](docs/week6/security/vuln-demo/build-fixed.txt)) |
| Semgrep, project rules | **2 blocking findings, exit code 1**: the SQL at `DemoProductSearch.cs:16-17` and `@Html.Raw` at `ProductSearch.cshtml:22` ([semgrep-vulnerable.txt](docs/week6/security/vuln-demo/semgrep-vulnerable.txt)) | 0 findings, exit code 0 ([semgrep-fixed.txt](docs/week6/security/vuln-demo/semgrep-fixed.txt)) |
| Demo tests (SQL Server, end to end) | **4 of 5 fail**. `' OR 1=1 --` lists PRD-001, both `UNION SELECT … FROM dbo.Staff` payloads put `STF-ADMIN-01` on the page, and the page contains `Results for <img src=x onerror=al…` ([tests-vulnerable.txt](docs/week6/security/vuln-demo/tests-vulnerable.txt)) | 6 of 6 pass ([tests-fixed.txt](docs/week6/security/vuln-demo/tests-fixed.txt)) |
| SonarQube, project `ApexPost_VulnDemo` | EF1003 is shown as an external issue at line 16 ([summary](docs/week6/sonar/vuln-demo-1-vulnerable/summary.md)) | EF1003 is **Closed (Fixed)** ([summary](docs/week6/sonar/vuln-demo-2-fixed/summary.md), [screenshot](docs/week6/screenshots/sonar-vuln-demo-ef1003.png)). 1,323 tests pass, and the 36 new lines have 100 % coverage |

**Lessons for the scanners.**

- **SonarQube Community did not find either flaw with its own rules.** S2077 did not fire on `SqlQueryRaw` with concatenation. Taint analysis (S3649, S5131) is not part of the Community edition, and no rule reads `Html.Raw` in Razor. It showed the SQL injection only because it imports Roslyn warnings, here EF Core's EF1003.
- **The quality gate said OK on the vulnerable analysis.** It was the demo project's first analysis, so there was no new code to judge. The gate is a check on changes, not a security scan.
- **The safety net is the build.** EF Core's analyzer plus `-warnaserror` would have stopped the SQL injection in CI. Nothing in the build reads Razor views, so the Semgrep rule closes that gap for XSS.
- **What is not done yet.** Semgrep is not in CI. The rules are in the repository so it can be added as a CI step; for now it is run by hand, as above.
- **The demo project's setup.** It used the server's default profile, "Sonar way core". "ApexPost way" is assigned only to `ApexPost_Project`, and S2077 is active in both. Its other issues are the main project's issues, because it is the same code. S6418 and the two S6967 show as open there because the false-positive script was run only on `ApexPost_Project`.

## AI usage

This document and the work it records were done with Claude Code, Anthropic's AI coding assistant, and reviewed and committed by the student. [README.md](README.md#ai-usage-week-6) says what Claude Code did in each step and what the student did.
