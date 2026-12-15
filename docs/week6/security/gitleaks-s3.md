# gitleaks scan, Week 6 S3

The scanner was gitleaks 8.30.1, run from the `zricethezav/gitleaks` Docker image with `--redact`, so no matched value is printed. Its raw JSON reports are not committed, because they contain each commit's author name and email. This file keeps only the counts and the paths. The findings are SF-03, SF-04 and SF-06 in [SECURITY-FINDINGS.md](../../../SECURITY-FINDINGS.md).

## 1. The history, with gitleaks' default rules only

```
docker run --rm -v "<repo>:/repo" zricethezav/gitleaks:latest git /repo --redact --no-banner --report-format json --report-path /repo/TestResults/gitleaks-history.json
```

The scan covered 135 commits and reported 244 matches, all from the rule `generic-api-key`:

| File | Matches | What matched | Verdict |
|---|---|---|---|
| `docs/week6/sonar/baseline-apexpost-way/issues.json` | 98 | The `key` field of each exported Sonar issue (a UUID) | False positive (SF-03) |
| `docs/week6/sonar/baseline/issues.json` | 92 | The same | False positive (SF-03) |
| `docs/week6/sonar/after-fixes/issues.json` | 44 | The same | False positive (SF-03) |
| `docs/week6/sonar/*/gate.json` | 8 | The key of each quality-gate condition | False positive (SF-03) |
| `SECURITY.md`, line 82, in commits 0cb619e and 29fcb06 | 2 | `"accessToken": "eyJhbGciOiJIUzI1NiIs..."`, a 25-character example with no payload or signature | False positive (SF-04) |

No real secret was ever committed, so nothing had to be rotated or removed from the history.

## 2. The history, with the repository's configuration

[.gitleaks.toml](../../../.gitleaks.toml) keeps every default rule and adds two allowlist entries:

- the path of the Sonar exports;
- the exact example text.

gitleaks picks the file up from the repository root:

```
docker run --rm -v "<repo>:/repo" zricethezav/gitleaks:latest git /repo --redact --no-banner --config /repo/.gitleaks.toml
```

Result: `135 commits scanned`, `no leaks found`, exit code 0.

## 3. The files on disk (`gitleaks dir`)

| Folder | Result |
|---|---|
| `src` | 1 match: `src/ApexPost.Web/App_Data/data-protection-keys/key-….xml`, line 2. This is the local, unencrypted data-protection key (SF-06). It is git-ignored and was never committed. It is rotated by deleting it, and after the SF-05 fix the new key is encrypted with DPAPI |
| `tests`, `scripts`, `tools`, `.github` | No leaks found |
| `docs` | Only the 242 Sonar export keys of section 1. The allowlist path is written relative to the repository root, so it does not match when one folder is scanned on its own |
