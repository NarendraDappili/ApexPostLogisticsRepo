# Week 6 evidence: security, quality, observability and the admin panel

This folder holds the evidence for the Week 6 deliverables. The deliverables themselves are at the repository root.

| Deliverable | Brief | Evidence in this folder |
|---|---|---|
| [QUALITY-REPORT.md](../../QUALITY-REPORT.md) | A1 SonarQube | [sonar/](sonar) (exported results of each analysis), `screenshots/sonar-*.png` |
| SECURITY-FINDINGS.md | A2 SAST, A3 Burp | [security/](security) (scanner output), `screenshots/burp-*.png` |
| DEBUGGING-LOG.md | A4 debugging | `screenshots/debug-*.png` |
| OBSERVABILITY.md | A5 logging and telemetry | `screenshots/obs-*.png` |
| MOBILE-SECURITY.md | courier client security | — |
| ADMIN-PANEL.md | Part B admin panel | `screenshots/admin-*.png` |

The viva and the step-by-step log are in [PRESENTATION.md](PRESENTATION.md).

## Scanner output

| File | Shows |
|---|---|
| [sonar/baseline/summary.md](sonar/baseline/summary.md) | The SonarQube baseline (version 5.0) in numbers; the JSON files next to it hold every issue |
| [security/vulnerable-packages-before.txt](security/vulnerable-packages-before.txt) | `dotnet list package --vulnerable --include-transitive` before the fix: `Microsoft.Bcl.Cryptography` 10.0.2 (high, CVE-2026-128145) in four projects |
| [security/vulnerable-packages-after.txt](security/vulnerable-packages-after.txt) | The same command after pinning 10.0.16: no vulnerable package in any of the 18 projects |

## Screenshots

| File | Shows |
|---|---|
| `screenshots/sonar-dashboard-before.png` | The SonarQube overview of the baseline (version 5.0), before any fix |

## What is never committed here

- memory dumps (`*.dmp`);
- log files that could hold personal data;
- `.env` files;
- tokens or passwords.

Only screenshots, command output and exported summaries are committed.
