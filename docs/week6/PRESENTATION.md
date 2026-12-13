# Week 6 viva: security, quality, observability and the admin panel

A five-minute talk with the evidence for each claim. The brief asks the viva to cover:
1. one vulnerability found, how it was fixed, and how the fix was proved;
2. the quality gate, and why those conditions;
3. one debugging investigation, from symptom to root cause;
4. how a single request is traced across components;
5. how the admin panel handles an expired token.

The talk track is written in the final step (S13), from the evidence collected in each step below.

## How it was achieved: the step log

Every step has its own branch (`week6-sNN-<topic>`), merged into `week6-security-admin` by a pull request with a merge commit. The deliberately vulnerable demo lives on `week6-vuln-demo` and is never merged.

| Step | Brief | What was done | Evidence | Status |
|---|---|---|---|---|
| S1 Sonar baseline | A1 | Local SonarQube Community in Docker, in Standard Experience; coverlet (OpenCover) in every test project; scripts that set up, analyse and export. The baseline of the code as Week 5 left it, taken before any fix: gate passed, 0 bugs, 1 vulnerability, 0 hotspots, 96 code smells, 92.1 % coverage, 2.1 % duplication, 3 h 15 min debt (0.1 %). NuGet's audit also found a new transitive CVE that broke the zero-warning build; it is fixed by pinning the patched version (A2 evidence). CI now checks `week6-*` pull requests. | [QUALITY-REPORT.md §1](../../QUALITY-REPORT.md#1-baseline-before-any-fix), [sonar/baseline](sonar/baseline/summary.md), [security/](security) | ✓ done |
| S2 Quality gate and fixes | A1 | | | |
| S3 SAST | A2 | | | |
| S4 Vulnerable demo branch | A2 | | | |
| S5 Structured logging | A5 | | | |
| S6 Telemetry and tracing | A5 | | | |
| S7 Admin login | B1 | | | |
| S8 Admin CRUD | B2 | | | |
| S9 Errors, UX and docs | B3, B4 | | | |
| S10 Burp Suite | A3 | | | |
| S11 Debugging | A4 | | | |
| S12 Mobile security | A | | | |
| S13 Final run and viva | all | | | |
