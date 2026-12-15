# Week 6 test run

The final run of Week 6: the whole suite, from the command line on the developer's machine, after the last fixes (QUALITY-REPORT.md §5). It is the same run whose results SonarQube imported for the final analysis, so the test results and the coverage in [sonar/final/](sonar/final/summary.md) come from it.

| | |
|---|---|
| When | 15 December 2026, on `week6-s13-sonar-gate` with the S13 fixes ([a1d77bc](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/a1d77bc)) |
| Machine | Windows 11 Pro; .NET SDK 11.0.101 building the `net10.0` projects (the repository pins no SDK); the local SQL Server default instance, found automatically (`tests/Shared/TestSqlServer.cs`) |
| Build | `dotnet build ApexPost.slnx -c Release -warnaserror`, as CI builds: succeeded, 0 warnings |
| Command | `scripts/sonar/Invoke-SonarAnalysis.ps1 -Version 6.0`, which runs `dotnet test ApexPost.slnx --configuration Release --no-build --settings coverlet.runsettings --collect "XPlat Code Coverage" --logger trx` |
| Result | **1,676 passed, 0 failed, 0 skipped** |

## The summary lines, as printed

```text
Passed!  - Failed:     0, Passed:   702, Skipped:     0, Total:   702, Duration: 6 s - ApexPost.UnitTests.dll (net10.0)
Passed!  - Failed:     0, Passed:   193, Skipped:     0, Total:   193, Duration: 21 s - ApexPost.Admin.Tests.dll (net10.0)
Passed!  - Failed:     0, Passed:   135, Skipped:     0, Total:   135, Duration: 26 s - ApexPost.Courier.IntegrationTests.dll (net10.0)
Passed!  - Failed:     0, Passed:    94, Skipped:     0, Total:    94, Duration: 9 s - ApexPost.Courier.Offline.IntegrationTests.dll (net10.0)
Passed!  - Failed:     0, Passed:   316, Skipped:     0, Total:   316, Duration: 52 s - ApexPost.Api.IntegrationTests.dll (net10.0)
Passed!  - Failed:     0, Passed:    94, Skipped:     0, Total:    94, Duration: 23 s - ApexPost.Infrastructure.IntegrationTests.dll (net10.0)
Passed!  - Failed:     0, Passed:    23, Skipped:     0, Total:    23, Duration: 16 s - ApexPost.Specs.dll (net10.0)
Passed!  - Failed:     0, Passed:   119, Skipped:     0, Total:   119, Duration: 2 m 46 s - ApexPost.Web.IntegrationTests.dll (net10.0)
```

## By level

| Level | Project | Passed | Failed | Skipped |
|---|---|---|---|---|
| Unit | `ApexPost.UnitTests` | 702 | 0 | 0 |
| Unit (components and host, no database or network) | `ApexPost.Admin.Tests` | 193 | 0 | 0 |
| Integration | `ApexPost.Api.IntegrationTests` | 316 | 0 | 0 |
| Integration | `ApexPost.Courier.IntegrationTests` | 135 | 0 | 0 |
| Integration | `ApexPost.Courier.Offline.IntegrationTests` | 94 | 0 | 0 |
| Integration | `ApexPost.Infrastructure.IntegrationTests` | 94 | 0 | 0 |
| Integration | `ApexPost.Web.IntegrationTests` | 119 | 0 | 0 |
| Acceptance (Reqnroll) | `ApexPost.Specs`: 3 features | 23 scenario cases | 0 | 0 |
| **Total** | | **1,676** | **0** | **0** |

Unit 53.4 %, integration 45.2 %, acceptance 1.4 %. Week 5 ended at 1,323 ([docs/week5/TEST-RUN.md](../week5/TEST-RUN.md)), so Week 6 added 353: the new admin panel project (193), the security fixes of SECURITY-FINDINGS.md (each with its test), the logging and tracing checks of OBSERVABILITY.md, and the regression tests of DEBUGGING-LOG.md.

SonarQube reports 1,653 tests: it imports the TRX results of the xUnit projects, and the 23 Reqnroll scenarios are not among them (QUALITY-REPORT.md §1).

## Before this run

The run before it, on the same fixes, had one failure: `No_password_token_cookie_or_staff_detail_is_written_to_any_sink` counted 3 SQL spans where it expected 2. The extra span came from another test class running at the same time, because OpenTelemetry in .NET hears every span in the process. The test now counts only the spans of its own trace (QUALITY-REPORT.md §5). The test was not skipped or retried until green: it was changed and then passed in this run and in three runs of its class on their own.

CI repeats the build and the tests on Linux for the pull request of this change.
