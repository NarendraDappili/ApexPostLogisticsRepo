# SonarQube results: baseline

Exported from the local SonarQube server by `scripts/sonar/Export-SonarReport.ps1`. Do not edit by hand.

| | |
|---|---|
| Server | SonarQube 26.11.0.134175 (Community Build) |
| Analysis | 2026-12-12T12:38:04+0000, project version 5.0 |
| Quality gate | **OK** (Sonar way) |

## Overall code

| Measure | Value |
|---|---|
| Bugs | 0 (reliability A) |
| Vulnerabilities | 1 (security E) |
| Security hotspots | 0, reviewed n/a (review A) |
| Code smells | 96 (maintainability A) |
| Technical debt | 3h 15min (195 min) |
| Debt ratio | 0.1 % |
| Coverage | 92.1 % (lines 96.7 %, branches 82.0 %) |
| Lines to cover / uncovered | 5347 / 178 |
| Duplications | 2.1 % (360 lines, 4 blocks) |
| Size | 12775 lines of code, 317 files, 1428 functions |
| Complexity | cyclomatic 2864, cognitive 1200 |
| Tests | 1300 run, 0 failed, 0 errors, 0 skipped |

## New code (since the previous version)

| Measure | Value |
|---|---|
| New lines | 0 |
| New bugs | 0 |
| New vulnerabilities | 0 |
| New code smells | 0 |
| New security hotspots | 0 |
| New hotspots reviewed | n/a |
| New code coverage | n/a |
| New duplications | n/a |
| New debt ratio | 0.0 % |

## Quality gate conditions

| Metric | Condition | Actual | Status |
|---|---|---|---|
| new_violations | fails if it is greater than 0 | 0 | OK |

## Open issues by type and severity (97 in total)

| Type | BLOCKER | CRITICAL | MAJOR | MINOR | INFO | Total |
|---|---|---|---|---|---|---|
| BUG | 0 | 0 | 0 | 0 | 0 | 0 |
| VULNERABILITY | 1 | 0 | 0 | 0 | 0 | 1 |
| CODE_SMELL | 1 | 3 | 34 | 0 | 58 | 96 |

## Most frequent rules

| Rule | Name | Type | Count |
|---|---|---|---|
| csharpsquid:S6966 | Awaitable method should be used | CODE_SMELL | 25 |
| external_roslyn:CA1873 | Avoid potentially expensive logging | CODE_SMELL | 22 |
| external_roslyn:SYSLIB1045 | Convert to 'GeneratedRegexAttribute'. | CODE_SMELL | 12 |
| csharpsquid:S6964 | Value type property used as input in a controller action should be nullable, required or annotated with the JsonRequiredAttribute to avoid under-posting. | CODE_SMELL | 9 |
| external_roslyn:CA1859 | Use concrete types when possible for improved performance | CODE_SMELL | 5 |
| external_roslyn:CA1861 | Avoid constant arrays as arguments | CODE_SMELL | 5 |
| external_roslyn:CA2208 | Instantiate argument exceptions correctly | CODE_SMELL | 4 |
| external_roslyn:xUnit2032 | Type assertions based on 'assignable from' are confusingly named | CODE_SMELL | 4 |
| csharpsquid:S6967 | ModelState.IsValid should be called in controller actions | CODE_SMELL | 3 |
| external_roslyn:CA1822 | Mark members as static | CODE_SMELL | 2 |
| external_roslyn:ASP0027 | Unnecessary public Program class declaration | CODE_SMELL | 2 |
| csharpsquid:S2699 | Tests should include assertions | CODE_SMELL | 1 |
| csharpsquid:S6418 | Secrets should not be hard-coded | VULNERABILITY | 1 |
| external_roslyn:CA1512 | Use ArgumentOutOfRangeException throw helper | CODE_SMELL | 1 |
| external_roslyn:ASP0025 | Use AddAuthorizationBuilder | CODE_SMELL | 1 |

## Every Blocker and Critical issue

| Severity | Type | Rule | File:line | Message |
|---|---|---|---|---|
| BLOCKER | VULNERABILITY | csharpsquid:S6418 | src/ApexPost.Infrastructure/Persistence/ApexPostDesignTimeDbContextFactory.cs:17 | "WebUserSecretsId" detected here, make sure this is not a hard-coded secret. |
| CRITICAL | CODE_SMELL | csharpsquid:S6967 | src/ApexPost.Web/Controllers/CatalogueController.cs:49 | ModelState.IsValid should be checked in controller actions. |
| CRITICAL | CODE_SMELL | csharpsquid:S6967 | src/ApexPost.Web/Controllers/CatalogueController.cs:64 | ModelState.IsValid should be checked in controller actions. |
| CRITICAL | CODE_SMELL | csharpsquid:S6967 | src/ApexPost.Web/Controllers/MoneyOrdersController.cs:64 | ModelState.IsValid should be checked in controller actions. |
| BLOCKER | CODE_SMELL | csharpsquid:S2699 | tests/ApexPost.Web.IntegrationTests/DemoSeedHostedServiceTests.cs:50 | Add at least one assertion to this test case. |

## Cognitive complexity over the threshold (csharpsquid:S3776)

None.

## Security hotspots (0)

None.
