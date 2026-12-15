# SonarQube results: vuln-demo-2-fixed

Exported from the local SonarQube server by `scripts/sonar/Export-SonarReport.ps1`. Do not edit by hand.

| | |
|---|---|
| Server | SonarQube 26.11.0.134175 (Community Build) |
| Analysis | 2026-12-14T04:34:06+0000, project version demo-2-fixed |
| Quality gate | **OK** (Apex) |

## Overall code

| Measure | Value |
|---|---|
| Bugs | 0 (reliability A) |
| Vulnerabilities | 1 (security E) |
| Security hotspots | 0, reviewed n/a (review A) |
| Code smells | 48 (maintainability A) |
| Technical debt | 55min (55 min) |
| Debt ratio | 0.0 % |
| Coverage | 92.1 % (lines 96.6 %, branches 82.1 %) |
| Lines to cover / uncovered | 5372 / 181 |
| Duplications | 2.0 % (360 lines, 4 blocks) |
| Size | 12873 lines of code, 320 files, 1450 functions |
| Complexity | cyclomatic 2889, cognitive 1162 |
| Tests | 1323 run, 0 failed, 0 errors, 0 skipped |

## New code (since the previous version)

| Measure | Value |
|---|---|
| New lines | 36 |
| New bugs | 0 |
| New vulnerabilities | 0 |
| New code smells | 0 |
| New security hotspots | 0 |
| New hotspots reviewed | n/a |
| New code coverage | 100.0 % |
| New duplications | 0.0 % |
| New debt ratio | 0.0 % |

## Quality gate conditions

| Metric | Condition | Actual | Status |
|---|---|---|---|
| new_coverage | fails if it is less than 80 | 100.0 | OK |
| coverage | fails if it is less than 90 | 92.1 | OK |
| new_duplicated_lines_density | fails if it is greater than 3 | 0.0 | OK |
| new_violations | fails if it is greater than 0 | 0 | OK |

## Open issues by type and severity (49 in total)

| Type | BLOCKER | CRITICAL | MAJOR | MINOR | INFO | Total |
|---|---|---|---|---|---|---|
| BUG | 0 | 0 | 0 | 0 | 0 | 0 |
| VULNERABILITY | 1 | 0 | 0 | 0 | 0 | 1 |
| CODE_SMELL | 0 | 2 | 9 | 0 | 37 | 48 |

## Most frequent rules

| Rule | Name | Type | Count |
|---|---|---|---|
| external_roslyn:CA1873 | Avoid potentially expensive logging | CODE_SMELL | 22 |
| external_roslyn:SYSLIB1045 | Convert to 'GeneratedRegexAttribute'. | CODE_SMELL | 13 |
| csharpsquid:S6964 | Value type property used as input in a controller action should be nullable, required or annotated with the JsonRequiredAttribute to avoid under-posting. | CODE_SMELL | 9 |
| external_roslyn:CA1822 | Mark members as static | CODE_SMELL | 2 |
| csharpsquid:S6967 | ModelState.IsValid should be called in controller actions | CODE_SMELL | 2 |
| csharpsquid:S6418 | Secrets should not be hard-coded | VULNERABILITY | 1 |

## Every Blocker and Critical issue

| Severity | Type | Rule | File:line | Message |
|---|---|---|---|---|
| BLOCKER | VULNERABILITY | csharpsquid:S6418 | src/ApexPost.Infrastructure/Persistence/ApexPostDesignTimeDbContextFactory.cs:17 | "WebUserSecretsId" detected here, make sure this is not a hard-coded secret. |
| CRITICAL | CODE_SMELL | csharpsquid:S6967 | src/ApexPost.Web/Controllers/CatalogueController.cs:49 | ModelState.IsValid should be checked in controller actions. |
| CRITICAL | CODE_SMELL | csharpsquid:S6967 | src/ApexPost.Web/Controllers/CatalogueController.cs:64 | ModelState.IsValid should be checked in controller actions. |

## Cognitive complexity over the threshold (csharpsquid:S3776)

None.

## Security hotspots (0)

None.
