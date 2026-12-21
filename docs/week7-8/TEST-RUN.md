# Weeks 7 and 8 test run

The final run of Weeks 7 and 8: the back end, the whole test suite and both builds of the Branch App, from the command line on the developer's machine. It uses the commands that CI runs ([.github/workflows/ci.yml](../../.github/workflows/ci.yml)) on the code of all steps up to S14.

| | |
|---|---|
| When | 21 December 2026, on `week7-8-maui` at [11cc14a](https://github.com/NarendraDappili/ApexPostLogisticsRepo/commit/11cc14a) (steps S1 to S14) |
| Machine | Windows 11 Pro; .NET SDK 11.0.101 building the `net10.0` projects (the repository pins no SDK); workloads `android` 37.2.29 and `maui-windows` 11.0.0 (manifests 11.0.100); the local SQL Server default instance, found automatically (`tests/Shared/TestSqlServer.cs`) |
| Back end build | `dotnet build ApexPost.BackEnd.slnf --configuration Release -warnaserror`: succeeded, 0 warnings, 0 errors (1 min 2 s) |
| Tests | `dotnet test ApexPost.BackEnd.slnf --configuration Release --no-build --logger trx` |
| Branch App, Windows | `dotnet build src/ApexPost.Branch -f net10.0-windows10.0.19041.0 --configuration Debug -warnaserror`: succeeded, 0 warnings, 0 errors (24 s) |
| Branch App, Android | `dotnet build src/ApexPost.Branch -f net10.0-android --configuration Debug -warnaserror`: succeeded, 0 warnings, 0 errors (1 min 59 s) |
| Result | **1,676 passed, 0 failed, 0 skipped**, in two full runs one after the other, after one failure in the first run (below) |

## The summary lines, as printed

The first of the two passing runs:

```text
Passed! - Failed: 0, Passed: 702, Skipped: 0, Total: 702, Duration: 6 s - ApexPost.UnitTests.dll (net10.0)
Passed! - Failed: 0, Passed: 135, Skipped: 0, Total: 135, Duration: 11 s - ApexPost.Courier.IntegrationTests.dll (net10.0)
Passed! - Failed: 0, Passed: 193, Skipped: 0, Total: 193, Duration: 17 s - ApexPost.Admin.Tests.dll (net10.0)
Passed! - Failed: 0, Passed: 94, Skipped: 0, Total: 94, Duration: 10 s - ApexPost.Courier.Offline.IntegrationTests.dll (net10.0)
Passed! - Failed: 0, Passed: 23, Skipped: 0, Total: 23, Duration: 17 s - ApexPost.Specs.dll (net10.0)
Passed! - Failed: 0, Passed: 94, Skipped: 0, Total: 94, Duration: 30 s - ApexPost.Infrastructure.IntegrationTests.dll (net10.0)
Passed! - Failed: 0, Passed: 316, Skipped: 0, Total: 316, Duration: 46 s - ApexPost.Api.IntegrationTests.dll (net10.0)
Passed! - Failed: 0, Passed: 119, Skipped: 0, Total: 119, Duration: 2 m 45 s - ApexPost.Web.IntegrationTests.dll (net10.0)
```

The second run printed the same counts. Its result files (TRX) also total 1,676 passed and 0 failed.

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

The total is the same as at the end of Week 6 ([docs/week6/TEST-RUN.md](../week6/TEST-RUN.md)). Weeks 7 and 8 added the Branch App and did not change the API or its tests: the app uses API v2 as it was.

The Branch App has no test project. It is checked by the two builds above, which compile the XAML pages (XamlC, so a mistake in a page fails the build) and treat every warning as an error, and by the runs against the live API behind the screenshots in [README.md](README.md). Those runs cover every screen and each error case, on Windows and on Android.

## During this run

The first full run had one failure, in `ApexPost.Courier.IntegrationTests`:

```text
Failed!  - Failed:     1, Passed:   134, Skipped:     0, Total:   135, Duration: 20 s - ApexPost.Courier.IntegrationTests.dll (net10.0)
```

The other seven projects passed, and so did the build. That run printed only the summary line, so the name of the failing test was not kept. The project was then run on its own and passed 135 of 135. Then the whole suite was run twice more, this time writing result files: 1,676 of 1,676 passed both times.

The failure happened once, only while all eight test projects ran at the same time. This suggests a test that depends on timing. Some tests in this project wait for a set time, for example the retry and timeout tests (`ResilienceTests`) and the background sync tests (`AutoSyncTests`), and a busy machine can make those waits too short. No test was changed, skipped or retried until green to get this result. Without the test's name there is nothing to fix yet. If it fails again, the result file will name the test, and it will be fixed the way the span-counting test was fixed in Week 6 ([docs/week6/TEST-RUN.md](../week6/TEST-RUN.md), "Before this run").

CI repeats the build, the tests and both app builds on its own machines for every pull request.
