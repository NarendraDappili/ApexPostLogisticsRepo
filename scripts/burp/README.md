# Burp Suite report (Week 6, A3)

Burp Suite Community has no report export: the HTML report is a Professional feature and only lists scanner issues. So, as with SonarQube ([../sonar](../sonar/README.md)), a script turns what Burp can save into files kept in Git, in `docs/week6/burp/<name>/`:

| File | What it holds |
|---|---|
| `summary.md` | One row per request: test ID, method, path, status, and the security headers of the answer |
| `items.json` | Every request and response, with tokens, cookies, partner keys, passwords (also one a page renders back into a password field), antiforgery tokens and ASP.NET Core protected data (`CfDJ8…`, such as Blazor's component state) replaced by `<redacted>` |

The test matrix and what each test expects are in [docs/week6/burp/README.md](../../docs/week6/burp/README.md).

## Steps

1. Run the tests through Burp ([requests.md](../../docs/week6/burp/requests.md)), against localhost only.
2. **Label each request with its test ID.** A scripted run labels each request itself with two headers: `X-Test-Id` (the test ID, or `setup`) and `X-Test-Run` (`before` or `after` the fixes). For a request sent by hand, right-click it in **Proxy > HTTP history**, choose **Add comment**, and type the ID (`HDR-01`, `AUTH-03`, …). A comment takes precedence over the header.
3. **Save the items.** In HTTP history, filter to the items to keep (for example the regex `X-Test-Run: (before|after)\s`), select the rows (Ctrl+A), right-click, **Save items**. Keep "Base64-encode requests and responses" ticked. Save the XML **outside the repository**, for example in `Documents\burp\`. It holds every token and cookie in full.
4. **Export the report.** One file with both runs gives both reports, using `-Run` to keep one label:

   ```powershell
   .\scripts\burp\Export-BurpReport.ps1 -XmlPath "$env:USERPROFILE\Documents\burp\s10-runs.xml" -Name before-fixes -Run before
   .\scripts\burp\Export-BurpReport.ps1 -XmlPath "$env:USERPROFILE\Documents\burp\s10-runs.xml" -Name after-fixes -Run after
   ```

   Without `-Run`, every item is kept. The script refuses an XML inside the repository. It also writes nothing if a JWT, a `CfDJ8…` protected value or a filled-in password field is still there after redaction.
5. **Review** `summary.md` and `items.json` before committing. Then delete the XML files: Burp Community does not keep its project, so the XML is the only full copy of the tokens.

`.gitignore` ignores `*.burp` and any `.xml` under `docs/week6/burp/`, so a raw export copied there by mistake is not committed. gitleaks in CI is the second guard.
