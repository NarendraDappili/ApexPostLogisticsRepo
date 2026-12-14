# Repeater requests

Paste each block into **Repeater**, set the target to the host shown (HTTPS), and send. `{ADMIN_TOKEN}`, `{COURIER_TOKEN}`, `{PARTNER_KEY}` and `{TN}` are placeholders: no real token or key is written here.

## Getting what the requests need

- **Tokens (Development only).** Send these to `https://localhost:7245`. They return `accessToken`.

```http
POST /dev/token HTTP/2
Host: localhost:7245
Content-Type: application/json

{"name":"Burp tester","roles":["Admin"]}
```

```http
POST /dev/token HTTP/2
Host: localhost:7245
Content-Type: application/json

{"name":"Burp tester","roles":["Courier"],"courierId":"CR-1042"}
```

- **Partner key.** Before starting the API, set the environment variables `PartnerApi__Keys__0__Partner=burp-partner` and `PartnerApi__Keys__0__Key` to a value of 32 characters or more that you make up. Don't write it in any file in the repository.
- **A shipment.** Create one with the Admin token (INJ-05 below) and use its tracking number as `{TN}`, e.g. `APX-24303600`.
- **Web app.** Sign in through Burp's browser as `STF-CLERK-01-A` with the demo seed password you set for your local run. Then send the WIDOR requests from HTTP history to Repeater, so the cookie comes with them.

## Tokens (AUTH)

AUTH-01, no token:

```http
GET /api/v2/shipments HTTP/2
Host: localhost:7245
```

AUTH-03 and AUTH-04 use **Decoder**: copy the courier token, decode the middle part (Base64URL), change `"Courier"` to `"Admin"`, encode it again and put it back between the dots. For AUTH-04, also change the header part to `{"alg":"none","typ":"JWT"}` and remove the signature (keep the last dot). Send it as:

```http
DELETE /api/v2/shipments/{TN} HTTP/2
Host: localhost:7245
Authorization: Bearer {EDITED_TOKEN}
```

Expected: 401 `invalid_token` both times, and the shipment is still there.

AUTH-08, token in the query string:

```http
GET /api/v2/shipments?access_token={ADMIN_TOKEN} HTTP/2
Host: localhost:7245
```

AUTH-09 and AUTH-10: send this 6 times within a minute, then once with a user name that does not exist. `{ADMIN_USER}` is an admin account of your local database. Compare the bodies, then look for 429 and `Retry-After`:

```http
POST /api/v2/auth/token HTTP/2
Host: localhost:7245
Content-Type: application/json

{"userName":"{ADMIN_USER}","password":"not-the-password-123"}
```

## Partner key (PART)

```http
GET /api/v2/partner/shipments/{TN} HTTP/2
Host: localhost:7245
X-Api-Key: {PARTNER_KEY}
```

Send it without the header (PART-01), with a wrong key (PART-02), with `Authorization: Bearer {ADMIN_TOKEN}` instead (PART-03), and with the key on `/api/v2/shipments/{TN}` (PART-05).

## Roles and own data (AUTHZ, IDOR)

AUTHZ-03, Admin changes a status:

```http
PATCH /api/v2/shipments/{TN}/status HTTP/2
Host: localhost:7245
Authorization: Bearer {ADMIN_TOKEN}
Content-Type: application/json

{"status":"InTransit"}
```

IDOR-01, courier CR-1042 posts a scan as CR-2077 (change the `scanId` each time):

```http
POST /api/v2/shipments/{TN}/scans HTTP/2
Host: localhost:7245
Authorization: Bearer {COURIER_TOKEN}
Content-Type: application/json

{"scans":[{"scanId":"scan::burp-0001","scanType":"Pickup","location":"Portside depot","courierId":"CR-2077","scannedAtUtc":"2026-12-14T10:00:00Z"}]}
```

Then `GET /api/v2/shipments/{TN}/scans` with the Admin token: expected `[]`. For IDOR-02 use `cr-1042`, and for IDOR-04 put a second scan with `CR-1042` in the same array.

## Injection and input (INJ, XSS)

INJ-05 and XSS-01, create with a script in the name and a status that should be ignored:

```http
POST /api/v2/shipments HTTP/2
Host: localhost:7245
Authorization: Bearer {ADMIN_TOKEN}
Content-Type: application/json

{"trackingNumber":"{TN}","recipientName":"Ama <script>alert(1)</script> Mensah","recipientPhone":"+44 20 7946 0101","recipientAddress":"12 Harbour Road","city":"Portside","weightKg":2.5,"status":"Delivered"}
```

Expected: 201, `status` is `Created`, the response is `application/json`. Open the shipment in the admin panel: the name shows as text (XSS-02).

INJ-01 and INJ-02 (URL-encode the value with Ctrl+U in Repeater):

```http
GET /api/v2/shipments?city=' OR 1=1-- HTTP/2
Host: localhost:7245
Authorization: Bearer {ADMIN_TOKEN}
```

```http
GET /api/v2/shipments?city=x'; WAITFOR DELAY '0:0:5'-- HTTP/2
Host: localhost:7245
Authorization: Bearer {ADMIN_TOKEN}
```

Expected: 200 with no shipments, and no 5-second wait (see the response time at the bottom right).

INJ-06, malformed JSON: send the create request with the last `}` removed. Expected: 400 ProblemDetails, no stack trace.

## Headers (HDR), the fixes

Send `GET /api/v2/shipments/{TN}` with the Admin token, and look at the response headers. Before the fix: only `Content-Type`, `Date` and `Server: Kestrel`. After it:

```
Cache-Control: no-store
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
Content-Security-Policy: default-src 'none'; frame-ancestors 'none'
Referrer-Policy: no-referrer
```

and no `Server` header. Do the same for `GET /login` on `localhost:7249` (the full admin CSP) and `GET /Account/Login` on `localhost:7163` (`X-Frame-Options: DENY`, once).

## Web app (WIDOR, CSRF)

Signed in as the BR-NORTH clerk:

```http
GET /Shipping/Label/SHP-0003 HTTP/2
Host: localhost:7163
Cookie: ApexPost.Auth={FROM_HISTORY}
```

Expected: a redirect to `/Account/AccessDenied`. `SHP-0001` (own branch) answers 200. Also try `/Branch/Dashboard?branchCode=BR-SOUTH`, `/MoneyOrders/Verify/MO-0002` and `/StaffAdmin`.

CSRF-02: send the sign-out request from history to Repeater, remove the `__RequestVerificationToken` field, and send it. Expected: 400, and you are still signed in.

## Screenshots

The screenshots taken for these requests, and what each shows, are listed in [README.md](README.md#screenshots). Cover tokens and cookie values before adding a new one, and blur the machine name if it shows.
