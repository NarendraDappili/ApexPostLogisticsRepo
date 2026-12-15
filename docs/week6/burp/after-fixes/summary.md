# Burp Suite: after-fixes

Exported 2026-12-14 from 74 requests saved in Burp Suite Community (2026.11.3), against localhost only. Tokens, cookies, keys and passwords are replaced by `<redacted>`. Every request and response is in [items.json](items.json); the test IDs are in [../README.md](../README.md).

| Test | Method | Path | Status | Cache-Control | X-Content-Type-Options | X-Frame-Options | Server |
|---|---|---|---|---|---|---|---|
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/api/v2/shipments` | 201 | no-store | nosniff | DENY | - |
| CK-01 | GET | `/login` | 200 | no-cache, no-store | nosniff | DENY | - |
| CK-01 | POST | `/login` | 302 | no-cache,no-store | nosniff | DENY | - |
| XSS-02 | GET | `/shipments/APX-24303174` | 200 | no-cache, no-store, max-age=0 | nosniff | DENY | - |
| CSRF-01 | POST | `/logout` | 400 | - | nosniff | DENY | - |
| CK-02 | GET | `/Account/Login` | 200 | no-cache, no-store | nosniff | DENY | - |
| CK-02 | POST | `/Account/Login` | 302 | no-cache,no-store | nosniff | DENY | - |
| WIDOR-01 | GET | `/Branch/Dashboard?branchCode=BR-SOUTH` | 302 | - | nosniff | DENY | - |
| WIDOR-02 | GET | `/Shipping/Label/SHP-0003` | 302 | - | nosniff | DENY | - |
| WIDOR-03 | GET | `/Shipping/Label/SHP-0001` | 200 | no-cache, no-store | nosniff | DENY | - |
| WIDOR-04 | GET | `/MoneyOrders/Verify/MO-0002` | 302 | - | nosniff | DENY | - |
| WIDOR-05 | GET | `/StaffAdmin` | 302 | - | nosniff | DENY | - |
| XSS-03 | GET | `/Catalogue?branchCode=%3Cscript%3Ealert(1)%3C%2Fscript%3E` | 302 | - | nosniff | DENY | - |
| CSRF-02 | POST | `/Account/Logout` | 400 | - | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/api/v2/shipments` | 201 | no-store | nosniff | DENY | - |
| PART-01 | GET | `/api/v2/partner/shipments/APX-24306506` | 401 | no-store | nosniff | DENY | - |
| PART-02 | GET | `/api/v2/partner/shipments/APX-24306506` | 401 | no-store | nosniff | DENY | - |
| PART-03 | GET | `/api/v2/partner/shipments/APX-24306506` | 401 | no-store | nosniff | DENY | - |
| PART-04 | GET | `/api/v2/partner/shipments/APX-24306506` | 200 | no-store | nosniff | DENY | - |
| PART-05 | GET | `/api/v2/shipments/APX-24306506` | 401 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/api/v2/shipments` | 201 | no-store | nosniff | DENY | - |
| AUTHZ-01 | POST | `/api/v2/shipments` | 403 | no-store | nosniff | DENY | - |
| AUTHZ-02 | DELETE | `/api/v2/shipments/APX-24307103` | 403 | no-store | nosniff | DENY | - |
| AUTHZ-03 | PATCH | `/api/v2/shipments/APX-24307103/status` | 403 | no-store | nosniff | DENY | - |
| AUTHZ-04 | POST | `/api/v2/shipments/APX-24307103/scans` | 403 | no-store | nosniff | DENY | - |
| IDOR-01 | POST | `/api/v2/shipments/APX-24307103/scans` | 403 | no-store | nosniff | DENY | - |
| IDOR-01 | GET | `/api/v2/shipments/APX-24307103/scans` | 200 | no-store | nosniff | DENY | - |
| IDOR-02 | POST | `/api/v2/shipments/APX-24307103/scans` | 403 | no-store | nosniff | DENY | - |
| IDOR-03 | POST | `/api/v2/shipments/APX-24307103/scans` | 403 | no-store | nosniff | DENY | - |
| IDOR-04 | POST | `/api/v2/shipments/APX-24307103/scans` | 403 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/api/v2/shipments` | 201 | no-store | nosniff | DENY | - |
| INJ-01 | GET | `/api/v2/shipments?city=%27%20OR%201%3D1--` | 200 | no-store | nosniff | DENY | - |
| INJ-02 | GET | `/api/v2/shipments?city=Portside%27%3B%20WAITFOR%20DELAY%20%270%3A0%3A5%27--` | 200 | no-store | nosniff | DENY | - |
| INJ-03 | GET | `/api/v2/shipments/APX-24000001'%20OR%20'1'%3D'1` | 404 | no-store | nosniff | DENY | - |
| INJ-04 | GET | `/api/v2/shipments?status=Created%20OR%201%3D1` | 400 | no-store | nosniff | DENY | - |
| INJ-05 | GET | `/api/v2/shipments/APX-24307839` | 200 | no-store | nosniff | DENY | - |
| INJ-06 | POST | `/api/v2/shipments` | 400 | no-store | nosniff | DENY | - |
| INJ-07 | POST | `/api/v2/shipments` | 400 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/api/v2/shipments` | 201 | no-store | nosniff | DENY | - |
| HDR-01 | GET | `/api/v2/shipments/APX-24308522` | 200 | no-store | nosniff | DENY | - |
| HDR-05 | OPTIONS | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| HDR-06 | GET | `/login` | 200 | no-cache, no-store | nosniff | DENY | - |
| HDR-08 | GET | `/Account/Login` | 200 | no-cache, no-store | nosniff | DENY | - |
| HDR-10 | GET | `/api/v2/shipments` | 307 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/dev/token` | 200 | no-store | nosniff | DENY | - |
| setup | POST | `/api/v2/shipments` | 201 | no-store | nosniff | DENY | - |
| AUTH-01 | GET | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| AUTH-02 | GET | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| AUTH-03 | POST | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| AUTH-04 | GET | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| AUTH-05 | GET | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| AUTH-06 | GET | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| AUTH-07 | GET | `/api/v2/shipments` | 401 | no-store | nosniff | DENY | - |
| AUTH-08 | GET | `/api/v2/shipments?access_token=%3Credacted%3E` | 401 | no-store | nosniff | DENY | - |
| AUTH-09 | POST | `/api/v2/auth/token` | 401 | no-store | nosniff | DENY | - |
| AUTH-09 | POST | `/api/v2/auth/token` | 401 | no-store | nosniff | DENY | - |
| AUTH-10 | POST | `/api/v2/auth/token` | 401 | no-store | nosniff | DENY | - |
| AUTH-10 | POST | `/api/v2/auth/token` | 401 | no-store | nosniff | DENY | - |
| AUTH-10 | POST | `/api/v2/auth/token` | 401 | no-store | nosniff | DENY | - |
| AUTH-10 | POST | `/api/v2/auth/token` | 429 | no-store | nosniff | DENY | - |
| AUTH-10 | POST | `/api/v2/auth/token` | 429 | no-store | nosniff | DENY | - |
| AUTH-10 | POST | `/api/v2/auth/token` | 429 | no-store | nosniff | DENY | - |
| AUTH-11 | POST | `/api/v2/auth/token` | 429 | no-store | nosniff | DENY | - |
