# SonarQube analysis (Week 6)

These scripts run a local SonarQube Community analysis of the whole solution, including the Week 5 test suite and its coverlet coverage. They write the results into `docs/week6/sonar/` so they are kept in Git. [QUALITY-REPORT.md](../../QUALITY-REPORT.md) explains the results.

## Prerequisites

- Docker Desktop, running.
- The .NET SDK. The scanner itself is a local tool pinned in `dotnet-tools.json`; it downloads its own Java runtime from the server, so Java does not need to be installed.
- SQL Server for the integration tests, found as in Week 5 (`tests/Shared/TestSqlServer.cs`).

## One-time setup

1. Start the server and wait until it is ready:

   ```powershell
   .\scripts\sonar\Start-SonarQube.ps1
   ```

2. Open http://localhost:9000 and log in as `admin` / `admin`. SonarQube asks for a new password at once. Keep that password in your password manager, not in the repository.
3. Create a token: **My Account → Security → Generate Tokens**. Choose type **User token** (the scripts also create the quality gate, which a project analysis token is not allowed to do). Set an expiry, for example 30 days.
4. Save the token for your Windows user. It is never written to a file in the repository:

   ```powershell
   [Environment]::SetEnvironmentVariable('SONAR_TOKEN', '<paste the token>', 'User')
   ```

   The scripts read `$env:SONAR_TOKEN` first, then this saved value, so you do not need to reopen the terminal.
5. Set up the project:

   ```powershell
   .\scripts\sonar\Initialize-SonarProject.ps1
   ```

   This switches to Standard Experience (bugs, vulnerabilities, code smells), creates the project `ApexPost_Project`, and sets its new code period to "previous version".
6. Create the quality gate and the quality profile, and assign them to the project:

   ```powershell
   .\scripts\sonar\New-QualityGate.ps1      # the gate "Apex" (QUALITY-REPORT.md section 2)
   .\scripts\sonar\New-QualityProfile.ps1   # "ApexPost way": Sonar way core plus cognitive complexity (S3776, threshold 15)
   ```

   Both scripts are safe to run again. They take effect at the next analysis.

## Each analysis

```powershell
.\scripts\sonar\Invoke-SonarAnalysis.ps1 -Version 5.0     # the baseline: the code as Week 5 left it
.\scripts\sonar\Export-SonarReport.ps1 -Name baseline     # with the default profile; with "ApexPost way": baseline-apexpost-way

.\scripts\sonar\Invoke-SonarAnalysis.ps1 -Version 6.0     # every analysis after Week 6 changes
.\scripts\sonar\Export-SonarReport.ps1 -Name after-fixes  # or: final
```

The analysis builds the solution and runs every test project with `coverlet.runsettings` (OpenCover). It takes a few minutes. The export writes `gate.json`, `measures.json`, `issues.json`, `hotspots.json` and `summary.md`.

## What is never committed

- the token and the admin password;
- `.sonarqube/` (the scanner's working folder);
- `TestResults/` (TRX and coverage files).

`.gitignore` covers the folders.

## Stop or remove the server

```powershell
docker compose -f tools/sonarqube/docker-compose.yml stop      # keeps the analyses
docker compose -f tools/sonarqube/docker-compose.yml down -v   # deletes everything, including the analyses
```
