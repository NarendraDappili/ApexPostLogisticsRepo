# S7 live check: admin sign-in, sign-out and session expiry in a real browser

Run on 2026-12-14 on the developer machine. The API (`https://localhost:7245`) and the admin panel (`https://localhost:7249`) ran in Development against a throwaway database, `ApexPostDb_AdminLive`, created from the migrations and dropped afterwards. The admin account `live.admin` had a throwaway password. Its PBKDF2 hash was made by `scripts/admin/Set-AdminAccount.ps1 -HashOnly`, and the API got the account and a throwaway signing key through environment variables. No user-secret was read or changed.

A script drove headless Microsoft Edge through the DevTools protocol, as a person would: it opened pages, filled in the form and clicked the buttons.

## What the browser saw

```text
anonymous / -> /login
after sign-in and 5 s of circuit -> / | count: 0 | signed in as: live.admin
after sign-out -> /login?signedOut=true | You have signed out.
home after sign-out -> /login
anonymous / -> /login
after sign-in and 5 s of circuit -> / | count: 0 | signed in as: live.admin
tampered cookie -> /login?returnUrl=%2F%3Ftab%3D2&expired=true | Your session has expired. Sign in again to continue.
```

The count is 0 because the throwaway database holds no shipments.

**The API refuses the token.** The browser signed in, and the API was then restarted with a different signing key, so the session's token, still within its hour, no longer validated:

```text
after the API refused the token -> /login?returnUrl=%2F%3Ftab%3D3&expired=true | Your session has expired. Sign in again to continue.
```

## What the API logged

The API's request events show who called it (abridged: correlation IDs and the rest of the properties left out):

```text
13:40:24 Admin live.admin signed in
13:40:24 HTTP POST /api/v2/auth/token responded 200
13:40:27 HTTP GET /api/v2/shipments responded 200   Role=Admin   (the page rendered on the server)
13:40:27 HTTP GET /api/v2/shipments responded 200   Role=Admin   (the same page once interactive, in its circuit)
...
13:41:27 HTTP GET /api/v2/shipments responded 401                (after the restart with another key)
```

Each sign-in is followed by two calls with the admin's token. The second comes from the interactive circuit, which gets the token through `CircuitServicesAccessor`. This is the one path that the automated tests cannot reach without a browser.

## What was not in any log

The throwaway password, and anything shaped like a JWT, were searched for in the console output of both apps and in their log files (`logs/apexpost-api-*.json`, `logs/apexpost-admin-*.json`). There were no matches.
