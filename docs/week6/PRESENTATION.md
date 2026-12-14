# Week 6 viva: security, quality, observability and the admin panel

A five-minute talk with the evidence for each claim. The brief asks the viva to cover:
1. one vulnerability found, how it was fixed, and how the fix was proved;
2. the quality gate, and why those conditions;
3. one debugging investigation, from symptom to root cause;
4. how a single request is traced across components;
5. how the admin panel handles an expired token.

The talk track is written in the final step (S13), from the evidence collected in each step below.

## How it was achieved: the step log

Every step has its own branch (`week6-sNN-<topic>`), merged into `week6-security-admin` by a pull request with a merge commit. The deliberately vulnerable demo lives on `week6-vuln-demo`, which must not be merged. It was merged once by mistake (PR #80) and reverted the same day, before it reached master.

| Step | Brief | What was done | Evidence | Status |
|---|---|---|---|---|
| S1 Sonar baseline | A1 | Local SonarQube Community in Docker, in Standard Experience; coverlet (OpenCover) in every test project; scripts that set up, analyse and export. The baseline of the code as Week 5 left it, taken before any fix: gate passed, 0 bugs, 1 vulnerability, 0 hotspots, 96 code smells, 92.1 % coverage, 2.1 % duplication, 3 h 15 min debt (0.1 %). NuGet's audit also found a new transitive CVE that broke the zero-warning build; it is fixed by pinning the patched version (A2 evidence). CI now checks `week6-*` pull requests. | [QUALITY-REPORT.md §1](../../QUALITY-REPORT.md#1-baseline-before-any-fix), [sonar/baseline](sonar/baseline/summary.md), [security/](security) | ✓ done |
| S2 Quality gate and fixes | A1 | Scripted gate "Apex" (no new issue, new coverage ≥ 80 %, new duplication ≤ 3 %, every new hotspot reviewed, overall coverage ≥ 90 %). Found that the default profile in SonarQube 26 leaves out cognitive complexity (S3776), so a profile "ApexPost way" adds it at the standard threshold 15: 7 methods were over it (worst 26). All 7 refactored; every Blocker/Critical issue fixed (S2699, S6967 in Verify, which had lost the order details on an invalid form) or marked as a false positive with a scripted reason (S6418, 2 × S6967); 58 code smells fixed. 104 issues became 45, debt 237 → 45 min, vulnerabilities 1 → 0; the gate passes on 320 new lines with 88.6 % coverage. 8 new tests, 1,331 in all, green. | [QUALITY-REPORT.md §2–4](../../QUALITY-REPORT.md#2-quality-gate-and-quality-profile), [sonar/after-fixes](sonar/after-fixes/summary.md) | ✓ done |
| S3 SAST | A2 | Four tools: SonarQube's security rules, every .NET security analyzer switched on for all projects (`Directory.Build.props`, so CI's `-warnaserror` stops a new finding), the NuGet vulnerability scan, and gitleaks over all 135 commits and the files on disk. No real SQL injection, XSS or committed secret was found; tests now prove it (injection payloads stay parameter values, a stored script is shown as text under `script-src 'self'`, `/dev/token` is 404 outside Development). Fixed: data-protection keys encrypted at rest with DPAPI (they were plain XML), PBKDF2 raised to OWASP's 600,000, a predictable `Random` replaced, read-only pages limited to GET. False positives (244 gitleaks matches, CA2100 in a test helper, S6418) are recorded with their reasons; the unencrypted Couchbase Lite store, the Linux key ring and IP addresses in security events are accepted risks. 9 new tests, 1,340 in all, green; Sonar: 0 vulnerabilities, gate passed. | [SECURITY-FINDINGS.md](../../SECURITY-FINDINGS.md), [security/gitleaks-s3.md](security/gitleaks-s3.md), [sonar/s3-sast](sonar/s3-sast/summary.md) | ✓ done |
| S4 Vulnerable demo branch | A2 | There was no real SQL injection or XSS, so `week6-vuln-demo` (pushed; merged by mistake as PR #80 and reverted the same day, never on master) adds both to one labelled page, then fixes them. ad5d998 concatenates the search term into `SqlQueryRaw` and echoes it with `Html.Raw`. Caught by: the EF Core analyzer EF1003, which fails the `-warnaserror` build; two new Semgrep rules (`tools/semgrep`), the only scanner here that reads Razor views; and tests that fail with the leaked data on the page (`' OR 1=1 --` lists every product, a `UNION` lists staff). b8d9f5e fixes both (a SQL parameter with escaped wildcards; `@Model.Term`): build clean, Semgrep 0, 6 of 6 tests, EF1003 closed in Sonar. Lesson: SonarQube Community's own rules missed both, and its gate said OK on the first analysis; the build and Semgrep are the safety net. | [SECURITY-FINDINGS.md §5](../../SECURITY-FINDINGS.md#5-the-labelled-demo-week6-vuln-demo-kept-off-the-main-line), [security/vuln-demo/](security/vuln-demo), [screenshot](screenshots/sonar-vuln-demo-ef1003.png) | ✓ done |
| S5 Structured logging | A5 | | | |
| S6 Telemetry and tracing | A5 | | | |
| S7 Admin login | B1 | | | |
| S8 Admin CRUD | B2 | | | |
| S9 Errors, UX and docs | B3, B4 | | | |
| S10 Burp Suite | A3 | | | |
| S11 Debugging | A4 | | | |
| S12 Mobile security | A | | | |
| S13 Final run and viva | all | | | |
