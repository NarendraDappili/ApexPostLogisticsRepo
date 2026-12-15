# SonarQube results: final

Exported from the local SonarQube server by `scripts/sonar/Export-SonarReport.ps1`. Do not edit by hand.

| | |
|---|---|
| Server | SonarQube 26.11.0.134175 (Community Build) |
| Analysis | 2026-12-15T07:12:38+0000, project version 6.0 |
| Quality gate | **OK** (Apex) |

## Overall code

| Measure | Value |
|---|---|
| Bugs | 0 (reliability A) |
| Vulnerabilities | 0 (security A) |
| Security hotspots | 0, reviewed n/a (review A) |
| Code smells | 44 (maintainability A) |
| Technical debt | 45min (45 min) |
| Debt ratio | 0.0 % |
| Coverage | 91.5 % (lines 95.9 %, branches 82.0 %) |
| Lines to cover / uncovered | 6325 / 260 |
| Duplications | 1.7 % (360 lines, 4 blocks) |
| Size | 14909 lines of code, 376 files, 1583 functions |
| Complexity | cyclomatic 3376, cognitive 1439 |
| Tests | 1653 run, 0 failed, 0 errors, 0 skipped |

## New code (since the previous version)

| Measure | Value |
|---|---|
| New lines | 8642 |
| New bugs | 0 |
| New vulnerabilities | 0 |
| New code smells | 0 |
| New security hotspots | 0 |
| New hotspots reviewed | n/a |
| New code coverage | 88.0 % |
| New duplications | 0.0 % |
| New debt ratio | 0.0 % |

## Quality gate conditions

| Metric | Condition | Actual | Status |
|---|---|---|---|
| new_coverage | fails if it is less than 80 | 88.0 | OK |
| coverage | fails if it is less than 90 | 91.5 | OK |
| new_duplicated_lines_density | fails if it is greater than 3 | 0.0 | OK |
| new_violations | fails if it is greater than 0 | 0 | OK |

## Open issues by type and severity (44 in total)

| Type | BLOCKER | CRITICAL | MAJOR | MINOR | INFO | Total |
|---|---|---|---|---|---|---|
| BUG | 0 | 0 | 0 | 0 | 0 | 0 |
| VULNERABILITY | 0 | 0 | 0 | 0 | 0 | 0 |
| CODE_SMELL | 0 | 0 | 9 | 0 | 35 | 44 |

## Most frequent rules

| Rule | Name | Type | Count |
|---|---|---|---|
| external_roslyn:CA1873 | Avoid potentially expensive logging | CODE_SMELL | 21 |
| external_roslyn:SYSLIB1045 | Convert to 'GeneratedRegexAttribute'. | CODE_SMELL | 12 |
| csharpsquid:S6964 | Value type property used as input in a controller action should be nullable, required or annotated with the JsonRequiredAttribute to avoid under-posting. | CODE_SMELL | 9 |
| external_roslyn:CA1822 | Mark members as static | CODE_SMELL | 2 |

## Every Blocker and Critical issue

None.

## Cognitive complexity over the threshold (csharpsquid:S3776)

None.

## Security hotspots (0)

None.
