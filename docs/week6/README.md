# Week 6 evidence: security, quality, observability and the admin panel

This folder holds the evidence for the Week 6 deliverables. The deliverables themselves are at the repository root.

| Deliverable | Brief | Evidence in this folder |
|---|---|---|
| [QUALITY-REPORT.md](../../QUALITY-REPORT.md) | A1 SonarQube | [sonar/](sonar) (exported results of each analysis), `screenshots/sonar-*.png` |
| [SECURITY-FINDINGS.md](../../SECURITY-FINDINGS.md) | A2 SAST, A3 Burp | [security/](security) (scanner output), `screenshots/burp-*.png` |
| DEBUGGING-LOG.md | A4 debugging | `screenshots/debug-*.png` |
| [OBSERVABILITY.md](../../OBSERVABILITY.md) | A5 logging and telemetry | [observability/](observability) (log samples, the CA2254 check), `screenshots/obs-*.png` |
| MOBILE-SECURITY.md | courier client security | — |
| ADMIN-PANEL.md | Part B admin panel | `screenshots/admin-*.png` |

The viva and the step-by-step log are in [PRESENTATION.md](PRESENTATION.md).

## Scanner output

| File | Shows |
|---|---|
| [sonar/baseline/summary.md](sonar/baseline/summary.md) | The SonarQube baseline (version 5.0) in numbers; the JSON files next to it hold every issue |
| [sonar/baseline-apexpost-way/summary.md](sonar/baseline-apexpost-way/summary.md) | The same 5.0 code measured with the profile "ApexPost way" (adds cognitive complexity): the "before" column of the comparison |
| [sonar/after-fixes/summary.md](sonar/after-fixes/summary.md) | Version 6.0 after the S2 fixes: the gate "Apex" passes on the new code |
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

## Admin panel

| File | Shows |
|---|---|
| [admin/live-check-s7.md](admin/live-check-s7.md) | S7 in a real browser (headless Edge) against the real API: sign-in, the interactive page calling the API with the admin's token, sign-out, a tampered cookie and a refused token both ending in "Your session has expired", and no password or token in any log |

## Screenshots

| File | Shows |
|---|---|
| `screenshots/sonar-dashboard-before.png` | The SonarQube overview of the baseline (version 5.0), before any fix |
| `screenshots/sonar-dashboard-after.png` | The SonarQube overview after the fixes (version 6.0) |
| [screenshots/sonar-quality-gate-after.png](screenshots/sonar-quality-gate-after.png) | The quality gate passing on the new code since 5.0 (0 new issues, 88.3 % coverage of 119 new lines to cover, against 80 % required). It was taken after the S3 analysis, the latest version 6.0 run, so its numbers are those of [sonar/s3-sast](sonar/s3-sast/summary.md), not S2's. The "analysis has warnings" notice is SonarQube's "missing blame information for 10 files": the S3 files were not committed yet when it ran |
| [screenshots/sonar-vuln-demo-ef1003.png](screenshots/sonar-vuln-demo-ef1003.png) | The SQL injection of the demo (EF1003, `DemoProductSearch.cs`) in SonarQube, Closed (Fixed) after the fix commit |
| `screenshots/obs-log-line.png` | One structured request event on the console, with the correlation ID, courier ID and role, and no name or token |
| `screenshots/obs-trace.png` | One trace in the Aspire Dashboard from the courier app through the API to SQL Server, with the `UploadScans` span (OBSERVABILITY.md §7.6) |
| `screenshots/obs-metric.png` | The `apexpost.scans.uploaded` histogram in the dashboard |
| `screenshots/obs-trace-logs.png` | The structured logs of the same trace ID, next to the console line ending in `trace=<the same ID>` |
| `screenshots/admin-login.png` | The admin panel's sign-in page after a wrong password: the one generic message, and the password field empty |
| `screenshots/admin-home.png` | The panel signed in: "Signed in as", the session's end time, the shipment count from the API, and Sign out |
| `screenshots/admin-session-expired.png` | The sign-in page after the session ended, saying "Your session has expired. Sign in again to continue." |

## What is never committed here

- memory dumps (`*.dmp`);
- log files that could hold personal data;
- `.env` files;
- tokens or passwords.

Only screenshots, command output and exported summaries are committed.
