# Week 6 evidence: security, quality, observability and the admin panel

This folder holds the evidence for the Week 6 deliverables. The deliverables themselves are at the repository root.

| Deliverable | Brief | Evidence in this folder |
|---|---|---|
| [QUALITY-REPORT.md](../../QUALITY-REPORT.md) | A1 SonarQube | [sonar/](sonar) (exported results of each analysis), `screenshots/sonar-*.png` |
| [SECURITY-FINDINGS.md](../../SECURITY-FINDINGS.md) | A2 SAST, A3 Burp | [security/](security) (scanner output), `screenshots/burp-*.png` |
| [DEBUGGING-LOG.md](../../DEBUGGING-LOG.md) | A4 debugging | [debugging/](debugging) (the dump analysis, the leak patch, the requests), `screenshots/dbg*.png` |
| [OBSERVABILITY.md](../../OBSERVABILITY.md) | A5 logging and telemetry | [observability/](observability) (log samples, the CA2254 check), `screenshots/obs-*.png` |
| [MOBILE-SECURITY.md](../../MOBILE-SECURITY.md) | courier client security | — (the evidence is the tests it names; SF-23 to SF-25 are in SECURITY-FINDINGS.md) |
| [ADMIN-PANEL.md](../../ADMIN-PANEL.md) | Part B admin panel | [admin/](admin) (the live checks), `screenshots/admin-*.png` |

The viva and the step-by-step log are in [PRESENTATION.md](PRESENTATION.md). The final test run, with the summary line of every test project, is in [TEST-RUN.md](TEST-RUN.md).

## Scanner output

| File | Shows |
|---|---|
| [sonar/baseline/summary.md](sonar/baseline/summary.md) | The SonarQube baseline (version 5.0) in numbers; the JSON files next to it hold every issue |
| [sonar/baseline-apexpost-way/summary.md](sonar/baseline-apexpost-way/summary.md) | The same 5.0 code measured with the profile "ApexPost way" (adds cognitive complexity): the "before" column of the comparison |
| [sonar/after-fixes/summary.md](sonar/after-fixes/summary.md) | Version 6.0 after the S2 fixes: the gate "Apex" passes on the new code |
| [sonar/final/summary.md](sonar/final/summary.md) | The final run of the week (15 December), all the Week 6 code as new code: the gate passes with 0 new issues and 0 vulnerabilities, after the first final run had failed it with 10 (QUALITY-REPORT.md §5) |
| [sonar/s3-sast/summary.md](sonar/s3-sast/summary.md) | Version 6.0 again after the S3 security fixes: 0 vulnerabilities, 0 hotspots, 0 new issues, and the gate still passes |
| [security/vulnerable-packages-before.txt](security/vulnerable-packages-before.txt) | `dotnet list package --vulnerable --include-transitive` before the fix: `Microsoft.Bcl.Cryptography` 10.0.2 (high, CVE-2026-128145) in four projects |
| [security/vulnerable-packages-after.txt](security/vulnerable-packages-after.txt) | The same command after pinning 10.0.16: no vulnerable package in any of the 18 projects |
| [security/vulnerable-packages-s3.txt](security/vulnerable-packages-s3.txt) | The same command again in S3, with every .NET security analyzer on: still no vulnerable package |
| [security/gitleaks-s3.md](security/gitleaks-s3.md) | gitleaks over all 135 commits and the files on disk: what each match was and why none is a secret, then a clean rescan with [.gitleaks.toml](../../.gitleaks.toml) |
| [security/vuln-demo/](security/vuln-demo) | The labelled demo on `week6-vuln-demo` (SF-D1, SF-D2), before (ad5d998) and after (b8d9f5e) the fix: the `-warnaserror` build (EF1003), Semgrep, and the demo tests with the text each attack put on the page. `semgrep-main.txt` is the same rules on the main line, with no finding |
| [sonar/vuln-demo-1-vulnerable/summary.md](sonar/vuln-demo-1-vulnerable/summary.md) | The demo analysed as a separate SonarQube project, `ApexPost_VulnDemo`, on the vulnerable commit: EF1003 shows as an issue, and Sonar's own rules found neither flaw |
| [sonar/vuln-demo-2-fixed/summary.md](sonar/vuln-demo-2-fixed/summary.md) | The same project on the fix commit: EF1003 closed, 1,323 tests green |

## Log samples

| File | Shows |
|---|---|
| [observability/log-sample-api.json](observability/log-sample-api.json) | The API's rolling file (CLEF), run locally in Development against a throwaway database: request events with the correlation ID, courier ID and role; no token, name, address or partner key. The requests are listed in OBSERVABILITY.md §6 |
| [observability/log-sample-web.json](observability/log-sample-web.json) | The same for the Web app (the events of the sample requests): a refused and an accepted sign-in, a new staff member with an email already in use, and EF Core's error with the duplicate value masked |
| [observability/test-run-log-scan.md](observability/test-run-log-scan.md) | Every password, token, name, address and email the test suites send, searched for in the log files of a whole test run: 8 leaked emails before SF-16 was fixed, none after |
| [observability/ca2254-check.txt](observability/ca2254-check.txt) | The `-warnaserror` build failing with CA2254 on a deliberately interpolated log call, which was then removed |

## Telemetry

| File | Shows |
|---|---|
| [../../tools/observability/docker-compose.yml](../../tools/observability/docker-compose.yml) | The Aspire Dashboard used locally: UI on 18888, OTLP on 4317 (gRPC) and 4318 (HTTP), bound to 127.0.0.1. How to run it is in OBSERVABILITY.md §7.1 |

## Burp Suite

| File | Shows |
|---|---|
| [burp/README.md](burp/README.md) | S10: the 54-test matrix, the 4 findings with fix and re-test, how Burp was set up (localhost only), and the 16 Burp screenshots |
| [burp/requests.md](burp/requests.md) | The requests for Repeater and Decoder, with placeholders for tokens and keys |
| [burp/run-before.txt](burp/run-before.txt) | Every test sent through Burp against the code before the fixes (`524fd6a`): 48 of 54 as expected, the 6 gaps all response headers |
| [burp/run-after.txt](burp/run-after.txt) | The same run after the fixes: 54 of 54 |
| [burp/before-fixes/summary.md](burp/before-fixes/summary.md), [burp/after-fixes/summary.md](burp/after-fixes/summary.md) | The two runs as saved in Burp's HTTP history, made into a redacted report by [scripts/burp](../../scripts/burp/README.md): one row per request with its status and security headers; every request and response in `items.json` |

## Debugging

| File | Shows |
|---|---|
| [debugging/dump-analysis.md](debugging/dump-analysis.md) | Investigation 3: the `dotnet-dump` commands and their output. The heap from 13 MB to 1,030 MB, 20,030 kept `DbContext`s in `dumpheap -stat`, the `gcroot` chain to the singleton options monitor, `dumpobj` on its change delegate, the threads from `clrstack -all`, and the regression test with and without the leak. No dump is committed |
| [debugging/leak-demo.patch](debugging/leak-demo.patch) | The leak reproduced on purpose for investigation 3: a scoped service that subscribes to `IOptionsMonitor.OnChange` and drops the subscription. It was applied for the run with `git apply` and never committed to the code |
| [debugging/investigation-1.http](debugging/investigation-1.http) | Investigation 1's requests for Visual Studio's HTTP client: page 1, the last page that fits, the first that overflowed, and `int.MaxValue` |

## Admin panel

| File | Shows |
|---|---|
| [admin/live-check-s9.md](admin/live-check-s9.md) | S9 against the real API: each error the panel shows. The 400 under its field, by its label. The 409 on create, with a link to the shipment that has the number. The 404 page. The 409 on save while a courier delivers the shipment, with Reload. The API stopped and started again, with Try again. Also what could not be shown live (the 403) and why, and the log review |
| [admin/live-check-s8.md](admin/live-check-s8.md) | S8 against the real API: create (with the API's 400 shown at the phone field), list, filter, open by number, edit, scan history, delete with confirmation, and 409 and 404 shown in plain words; 15 of 15 checks. Its log section was corrected in S9 |
| [admin/live-check-s7.md](admin/live-check-s7.md) | S7 in a real browser (headless Edge) against the real API: sign-in, the interactive page calling the API with the admin's token, sign-out, a tampered cookie and a refused token both ending in "Your session has expired", and no password or token in any log |

## Screenshots

| File | Shows |
|---|---|
| `screenshots/sonar-dashboard-before.png` | The SonarQube overview of the baseline (version 5.0), before any fix |
| `screenshots/sonar-dashboard-after.png` | The SonarQube overview after the fixes (version 6.0) |
| [screenshots/sonar-quality-gate-after.png](screenshots/sonar-quality-gate-after.png) | The quality gate passing on the new code since 5.0 (0 new issues, 88.3 % coverage of 119 new lines to cover, against 80 % required). It was taken after the S3 analysis, the latest version 6.0 run, so its numbers are those of [sonar/s3-sast](sonar/s3-sast/summary.md), not S2's. The "analysis has warnings" notice is SonarQube's "missing blame information for 10 files": the S3 files were not committed yet when it ran |
| [screenshots/sonar-dashboard-final.png](screenshots/sonar-dashboard-final.png) | The overview of the final run (taken by the student): gate Passed, 91.5 % coverage, 1.7 % duplication. Its 47 issues are the 44 open ones and the 3 resolved as false positives |
| [screenshots/sonar-quality-gate-final.png](screenshots/sonar-quality-gate-final.png) | The projects page after the final run (taken by the student): ApexPost passes the gate "Apex" with 0 vulnerabilities, 0 bugs and 44 code smells. The second project is the labelled demo, kept separate |
| [screenshots/sonar-vuln-demo-ef1003.png](screenshots/sonar-vuln-demo-ef1003.png) | The SQL injection of the demo (EF1003, `DemoProductSearch.cs`) in SonarQube, Closed (Fixed) after the fix commit |
| [screenshots/obs-log-line.png](screenshots/obs-log-line.png) | One structured request event on the API console, with the correlation ID, courier ID and role, no name and no token, ending in `trace=9bb7c7b6…`. The machine name is covered. |
| [screenshots/obs-trace.png](screenshots/obs-trace.png) | That same trace in the Aspire Dashboard: from the courier app, through the API, to SQL Server, with the `UploadScans` span (OBSERVABILITY.md §7.6) |
| [screenshots/obs-metric.png](screenshots/obs-metric.png) | The `apexpost.scans.uploaded` histogram in the dashboard |
| [screenshots/obs-trace-logs.png](screenshots/obs-trace-logs.png) | The API's structured logs filtered by the same trace ID |
| [screenshots/dbg1-condition.png](screenshots/dbg1-condition.png) | Investigation 1 in Visual Studio: the tracepoint in `EfTrackingQueries.ListAsync` and the breakpoint with the condition `(query.Page - 1) * query.PageSize < 0` |
| [screenshots/dbg1-stopped.png](screenshots/dbg1-stopped.png) | Stopped by that condition on page 107374184: the Watch window shows the `int` offset -2147483636 and the `long` one 2147483660 |
| [screenshots/dbg1-exception.png](screenshots/dbg1-exception.png) | The `SqlException` that followed: "The offset specified in a OFFSET clause may not be negative" |
| [screenshots/dbg1-output.png](screenshots/dbg1-output.png) | The tracepoint's three lines in the Output window (offsets 0, 2147483640, -2147483636), then the exception |
| [screenshots/dbg2-prerender-break.png](screenshots/dbg2-prerender-break.png) | Investigation 2: the dashboard's `LoadAsync` stopped in the prerender, `RendererInfo.Name` "Static", not interactive |
| [screenshots/dbg2-interactive-break.png](screenshots/dbg2-interactive-break.png) | The same line stopped again on the circuit, "Server", interactive |
| [screenshots/dbg2-diagnostic-events.png](screenshots/dbg2-diagnostic-events.png) | Diagnostic Tools, Events tab: the two stops on `Home.razor` line 59 in one visit, the second 836 ms after the first |
| [screenshots/admin-login.png](screenshots/admin-login.png) | The admin panel's sign-in page after a wrong password, coming from a sign-out: the one generic message only, and the password field empty. Retaken in S8 ([how](admin/live-check-s8.md#screenshots)) |
| [screenshots/admin-home.png](screenshots/admin-home.png) | The panel signed in (S7): "Signed in as", the session's end time, the shipment count from the API, and Sign out. Since S8 the home page is the dashboard (`admin-dashboard.png`) |
| [screenshots/admin-session-expired.png](screenshots/admin-session-expired.png) | The sign-in page after the session ended, saying "Your session has expired. Sign in again to continue." |
| [screenshots/admin-dashboard.png](screenshots/admin-dashboard.png) | The dashboard: 5 shipments, with the count per status, each tile linking to the filtered list. The S8 screenshots were taken with headless Edge as the throwaway admin `live.admin`, on fictional data ([how](admin/live-check-s8.md#screenshots)) |
| [screenshots/admin-list.png](screenshots/admin-list.png) | The shipments list (QuickGrid) filtered to the city Portside: 2 shipments, the pager, and the open-by-tracking-number box. Retaken in S9, without QuickGrid's empty padding rows ([how](admin/live-check-s9.md#what-each-step-shows)) |
| [screenshots/admin-details.png](screenshots/admin-details.png) | APX-24100002, In transit: its details, Delete disabled with the reason, and its scan history of two courier scans |
| [screenshots/admin-create-validation.png](screenshots/admin-create-validation.png) | The new-shipment form after the API refused the phone number `12` (400): the alert with the reference, and the API's message under the phone field, naming the field by its label ("Phone must have…"). Retaken in S9 |
| [screenshots/admin-edit.png](screenshots/admin-edit.png) | The edit form of APX-24100001, filled from the API |
| [screenshots/admin-delete-confirm.png](screenshots/admin-delete-confirm.png) | The confirmation dialog before deleting APX-24100005, a shipment still in Created status |
| [screenshots/admin-conflict.png](screenshots/admin-conflict.png) | A 409 on create in plain words, with the API's reason and the reference: the tracking number APX-24200001, typed as ` apx-24200001 `, is already in use. "Nothing was created", with a link to that shipment. Retaken in S9 |
| [screenshots/admin-not-found.png](screenshots/admin-not-found.png) | APX-24299999, which does not exist: the "Shipment not found" page, with the API's 404 and the reference, the likely reasons and a way back |
| [screenshots/admin-edit-conflict.png](screenshots/admin-edit-conflict.png) | A 409 on save: a courier delivered APX-24200002 while its edit form was open. The API's reason, "Your changes were not saved", the form as typed, and "Reload the shipment" |
| [screenshots/admin-edit-reloaded.png](screenshots/admin-edit-reloaded.png) | After Reload: the shipment is delivered, which is final, so the page says so and shows no form |
| [screenshots/admin-api-down.png](screenshots/admin-api-down.png) | The dashboard with the API stopped: "The ApexPost API cannot be reached. Nothing was changed…", with Try again |
| `screenshots/burp-*.png` (16) | S10 in Burp Suite: the listener, the labelled history, the headers before and after each fix (API, Web login, admin CSP), the token changed in Decoder and refused, `alg: none` refused, IDOR in Repeater, SQL injection, branch access and the sign-in limit. Each one is listed in [burp/README.md](burp/README.md#screenshots). Tokens and cookies are covered |

## What is never committed here

- memory dumps (`*.dmp`);
- log files that could hold personal data;
- `.env` files;
- tokens or passwords.

Only screenshots, command output and exported summaries are committed.
