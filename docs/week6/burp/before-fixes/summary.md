# Burp Suite: before-fixes

Exported 2026-12-14 from 74 requests saved in Burp Suite Community (2026.11.3), against localhost only. Tokens, cookies, keys and passwords are replaced by `<redacted>`. Every request and response is in [items.json](items.json); the test IDs are in [../README.md](../README.md).

| Test | Method | Path | Status | Cache-Control | X-Content-Type-Options | X-Frame-Options | Server |
|---|---|---|---|---|---|---|---|
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/api/v2/shipments` | 201 | - | - | - | Kestrel |
| CK-01 | GET | `/login` | 200 | no-cache, no-store | nosniff | DENY | Kestrel |
| CK-01 | POST | `/login` | 302 | no-cache,no-store | nosniff | DENY | Kestrel |
| XSS-02 | GET | `/shipments/APX-24303127` | 200 | no-cache, no-store, max-age=0 | nosniff | DENY | Kestrel |
| CSRF-01 | POST | `/logout` | 400 | - | nosniff | DENY | Kestrel |
| CK-02 | GET | `/Account/Login` | 200 | no-cache, no-store | nosniff | SAMEORIGIN | Kestrel |
| CK-02 | POST | `/Account/Login` | 302 | no-cache,no-store | nosniff | DENY | Kestrel |
| WIDOR-01 | GET | `/Branch/Dashboard?branchCode=BR-SOUTH` | 302 | - | nosniff | DENY | Kestrel |
| WIDOR-02 | GET | `/Shipping/Label/SHP-0003` | 302 | - | nosniff | DENY | Kestrel |
| WIDOR-03 | GET | `/Shipping/Label/SHP-0001` | 200 | no-cache, no-store | nosniff | DENY | Kestrel |
| WIDOR-04 | GET | `/MoneyOrders/Verify/MO-0002` | 302 | - | nosniff | DENY | Kestrel |
| WIDOR-05 | GET | `/StaffAdmin` | 302 | - | nosniff | DENY | Kestrel |
| XSS-03 | GET | `/Catalogue?branchCode=%3Cscript%3Ealert(1)%3C%2Fscript%3E` | 302 | - | nosniff | DENY | Kestrel |
| CSRF-02 | POST | `/Account/Logout` | 400 | - | nosniff | DENY | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/api/v2/shipments` | 201 | - | - | - | Kestrel |
| PART-01 | GET | `/api/v2/partner/shipments/APX-24301369` | 401 | - | - | - | Kestrel |
| PART-02 | GET | `/api/v2/partner/shipments/APX-24301369` | 401 | - | - | - | Kestrel |
| PART-03 | GET | `/api/v2/partner/shipments/APX-24301369` | 401 | - | - | - | Kestrel |
| PART-04 | GET | `/api/v2/partner/shipments/APX-24301369` | 200 | - | - | - | Kestrel |
| PART-05 | GET | `/api/v2/shipments/APX-24301369` | 401 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/api/v2/shipments` | 201 | - | - | - | Kestrel |
| AUTHZ-01 | POST | `/api/v2/shipments` | 403 | - | - | - | Kestrel |
| AUTHZ-02 | DELETE | `/api/v2/shipments/APX-24302000` | 403 | - | - | - | Kestrel |
| AUTHZ-03 | PATCH | `/api/v2/shipments/APX-24302000/status` | 403 | - | - | - | Kestrel |
| AUTHZ-04 | POST | `/api/v2/shipments/APX-24302000/scans` | 403 | - | - | - | Kestrel |
| IDOR-01 | POST | `/api/v2/shipments/APX-24302000/scans` | 403 | - | - | - | Kestrel |
| IDOR-01 | GET | `/api/v2/shipments/APX-24302000/scans` | 200 | - | - | - | Kestrel |
| IDOR-02 | POST | `/api/v2/shipments/APX-24302000/scans` | 403 | - | - | - | Kestrel |
| IDOR-03 | POST | `/api/v2/shipments/APX-24302000/scans` | 403 | - | - | - | Kestrel |
| IDOR-04 | POST | `/api/v2/shipments/APX-24302000/scans` | 403 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/api/v2/shipments` | 201 | - | - | - | Kestrel |
| INJ-01 | GET | `/api/v2/shipments?city=%27%20OR%201%3D1--` | 200 | - | - | - | Kestrel |
| INJ-02 | GET | `/api/v2/shipments?city=Portside%27%3B%20WAITFOR%20DELAY%20%270%3A0%3A5%27--` | 200 | - | - | - | Kestrel |
| INJ-03 | GET | `/api/v2/shipments/APX-24000001'%20OR%20'1'%3D'1` | 404 | - | - | - | Kestrel |
| INJ-04 | GET | `/api/v2/shipments?status=Created%20OR%201%3D1` | 400 | - | - | - | Kestrel |
| INJ-05 | GET | `/api/v2/shipments/APX-24302654` | 200 | - | - | - | Kestrel |
| INJ-06 | POST | `/api/v2/shipments` | 400 | - | - | - | Kestrel |
| INJ-07 | POST | `/api/v2/shipments` | 400 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/api/v2/shipments` | 201 | - | - | - | Kestrel |
| HDR-01 | GET | `/api/v2/shipments/APX-24303369` | 200 | - | - | - | Kestrel |
| HDR-05 | OPTIONS | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| HDR-06 | GET | `/login` | 200 | no-cache, no-store | nosniff | DENY | Kestrel |
| HDR-08 | GET | `/Account/Login` | 200 | no-cache, no-store | nosniff | SAMEORIGIN | Kestrel |
| HDR-10 | GET | `/api/v2/shipments` | 307 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/dev/token` | 200 | - | - | - | Kestrel |
| setup | POST | `/api/v2/shipments` | 201 | - | - | - | Kestrel |
| AUTH-01 | GET | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| AUTH-02 | GET | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| AUTH-03 | POST | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| AUTH-04 | GET | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| AUTH-05 | GET | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| AUTH-06 | GET | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| AUTH-07 | GET | `/api/v2/shipments` | 401 | - | - | - | Kestrel |
| AUTH-08 | GET | `/api/v2/shipments?access_token=%3Credacted%3E` | 401 | - | - | - | Kestrel |
| AUTH-09 | POST | `/api/v2/auth/token` | 401 | no-store | - | - | Kestrel |
| AUTH-09 | POST | `/api/v2/auth/token` | 401 | no-store | - | - | Kestrel |
| AUTH-10 | POST | `/api/v2/auth/token` | 401 | no-store | - | - | Kestrel |
| AUTH-10 | POST | `/api/v2/auth/token` | 401 | no-store | - | - | Kestrel |
| AUTH-10 | POST | `/api/v2/auth/token` | 401 | no-store | - | - | Kestrel |
| AUTH-10 | POST | `/api/v2/auth/token` | 429 | - | - | - | Kestrel |
| AUTH-10 | POST | `/api/v2/auth/token` | 429 | - | - | - | Kestrel |
| AUTH-10 | POST | `/api/v2/auth/token` | 429 | - | - | - | Kestrel |
| AUTH-11 | POST | `/api/v2/auth/token` | 429 | - | - | - | Kestrel |
