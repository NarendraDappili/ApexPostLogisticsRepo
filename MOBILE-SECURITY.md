# Courier client security

A security review of the courier client, the "mobile" part of Week 6, Part A. It covers:
- where the courier's token is kept;
- what the device stores, and for how long;
- how the client talks to the API;
- what its logs and telemetry contain;
- how it maps to the OWASP Mobile Application Security Verification Standard (MASVS v2);
- the risks accepted, with reasons.

It was done in step S12 by reading every source file of the four courier projects and running their tests. It found three gaps: two are fixed with tests (SF-23, SF-24), and one is accepted (SF-25). They are in [SECURITY-FINDINGS.md](SECURITY-FINDINGS.md) with the solution's other findings.

## 1. What the courier client is

| Project | Role |
|---|---|
| [ApexPost.Courier.Offline](src/ApexPost.Courier.Offline) | The device's scan store (Couchbase Lite 4.1.2 Community), the scan model and the outbox that uploads Pending scans |
| [ApexPost.Courier.Core](src/ApexPost.Courier.Core) | What every app head shares: the typed v2 API client, its token handler and resilience, the uploader, automatic sync, the session |
| [ApexPost.Courier](src/ApexPost.Courier) | The app head: a console program that plays the phone. It supplies what depends on the device: the token store, the network status, the data folder and the screens |
| [ApexPost.Courier.Offline.Harness](src/ApexPost.Courier.Offline.Harness) | The Part A demo console. It uses a stand-in server, with no network and no token |

There is no MAUI project. Core is written so that a MAUI head could reuse it (ADR 0032), and section 8 lists what such a head must supply.

## 2. Summary

| Area | What the client does | Finding |
|---|---|---|
| Token storage | In memory only. Never in a file, setting, log or span | — |
| Token lifetime | Not sent once expired; cleared on a 401 for that token and on sign-out | — |
| Device database | Holds scans: tracking number, scan type, courier ID, typed location, time, an optional note. No recipient data, password or token. Not encrypted | SF-08 (accepted, S3) |
| Data retention | Synced scans are purged 7 days after the upload | **SF-24, fixed** |
| Transport to the API | HTTPS only; plain HTTP only to this machine. The token is refused over plain HTTP to another host. No certificate bypass | — |
| Transport for telemetry | The OTLP endpoint now follows the same rule | **SF-23, fixed** |
| Device logs | The screen only, never a file. No token, request body, location or note | — |
| Offline sign-in | A courier ID with no check, so scans can be recorded under another courier's ID | **SF-25, accepted** |
| Input | Tracking number, courier ID and text lengths checked; SQL++ takes values only as parameters | — |

## 3. The courier's token (MASVS-STORAGE-1, MASVS-AUTH-1)

**Where it lives.** `ITokenStore` ([TokenStore.cs](src/ApexPost.Courier.Core/Api/TokenStore.cs)) is the only place the token is kept. The console head supplies `InMemoryTokenStore` ([InMemoryTokenStore.cs](src/ApexPost.Courier/Api/InMemoryTokenStore.cs)):
- the token lives in this process's memory only, so closing the app ends the sign-in;
- the token and its expiry are replaced together, so a reader never sees one without the other;
- `ToString()` of the stored token and of a pasted `AcceptedToken` prints `****`, in case one ever reaches a log or a debugger display.

A console program has no secure store of its own. On a phone, the same interface would be backed by `SecureStorage` (the Keychain on iOS, the Keystore on Android).

**How it is obtained.** At Login the courier either presses Enter or pastes a token:
- **Enter** asks the API's `POST /dev/token`. That endpoint exists only in Development; outside Development it answers 404, which the API test `Outside_development_there_is_no_token_endpoint` checks.
- **A pasted token** (for example from `dotnet user-jwts`) is read for its expiry, `courierId` and Courier role, so the courier is told at once about a token the server would refuse. The app does not check the signature: it has no key, and needs none, because the server checks every token.

When the input is a real console, the token prompt prints `*` for each character, not the token.

**How long it is used** ([AuthHeaderHandler.cs](src/ApexPost.Courier.Core/Api/AuthHeaderHandler.cs)):
- A token past its expiry is never sent. It is cleared, and the courier is sent back to Login with the reason.
- A 401 for the token that was sent clears it and ends the sign-in. A 401 that answers an older request, after the courier signed in again, does not clear the new token.
- Sign Out clears the token.
- The scans stay on the device in every case and are uploaded after the next sign-in.

**Tests.** `TokenHandlingTests` (courier integration tests):
- `A_401_clears_the_token_and_takes_the_courier_back_to_login_and_nothing_is_lost`
- `An_expired_token_is_never_sent_and_ends_the_sign_in`
- `A_401_for_an_older_token_does_not_clear_the_one_the_courier_got_meanwhile`
- `A_pasted_token_signs_the_courier_in_and_is_never_shown`
- `A_pasted_token_is_checked_for_what_the_server_will_check`

## 4. What the device stores, and for how long (MASVS-STORAGE-1, MASVS-STORAGE-2, MASVS-PRIVACY-1)

**What is stored.** One JSON document per scan, in Couchbase Lite ([ScanDocumentMapper.cs](src/ApexPost.Courier.Offline/Storage/ScanDocumentMapper.cs)):

| Field | Personal data? |
|---|---|
| Tracking number | No; it identifies a parcel |
| Scan type, scan time, sync status, sync time | No |
| Courier ID | Yes: it identifies the courier, an employee |
| Location (up to 100 characters, typed) | Usually a depot name. It could hold an address |
| Note (up to 500 characters, optional, typed) | It could name a person ("left with the neighbour at number 14") |

There is no recipient name, phone or address, no password and no token.

**Where it is stored.** In the console app, the data folder is `%LOCALAPPDATA%\ApexPost\Courier` unless `Courier:DataDirectory` says otherwise. On Windows that folder is in the user's profile, which other ordinary users of the machine cannot read. On a phone it would be the app's private sandbox.

**Encryption (SF-08, accepted in S3).** Couchbase Lite Community cannot encrypt a database; only the Enterprise edition can. The device's disk encryption (BitLocker on Windows, the default file encryption on iOS and Android) is the control.

**Retention (SF-24, fixed in S12).** Before S12, a synced scan stayed on the device for good, with its location and note, although the server already had it. Now:
1. The outbox records when the server took each scan (`ShipmentScan.SyncedAtUtc`).
2. After every sync, manual or automatic, `SyncService` purges the Synced scans whose upload is older than `Courier:Retention:KeepSyncedScansFor`, 7 days by default ([SyncService.cs](src/ApexPost.Courier.Core/Sync/SyncService.cs), [CouchbaseScanRepository.cs](src/ApexPost.Courier.Offline/Storage/CouchbaseScanRepository.cs)). A negative value stops the app at start-up with the reason.
3. Pending scans stay until they are sent. Scans the server refused stay too, so the courier can see why on the Pending Scans and Sync Status screens.

A purge removes the document completely, with no tombstone, and the database is then compacted. Scans synced before S12 have no sync time, so they are not purged.

**A limit found while testing.** A test that searched the database files byte by byte after a purge and compaction still found the purged note in `db.sqlite3`. SQLite marks the space free but does not overwrite it until it reuses it, and Couchbase Lite Community offers no secure delete. So the purge removes the scans from the app, its queries and its sync. It does not erase the bytes from the disk, and disk encryption stays the control for that. That test was not kept, because it would only have recorded the limit.

**Tests.**
- `ScanRetentionTests` (courier integration tests, the app's real composition and the in-memory API):
  - with retention 0, after a sync the accepted scan is gone from the device, and the server has it;
  - the refused scan stays;
  - by default a fresh synced scan stays, with its sync time;
  - a negative retention stops the start.
- `CouchbaseScanRepositoryTests` (a real Couchbase Lite database in a temporary folder):
  - `Purging_removes_only_the_scans_the_server_took_before_the_cutoff`;
  - `A_purged_scan_stays_gone_after_a_restart`;
  - `The_sync_time_is_stored_and_read_back`.
- `OutboxServiceTests.A_synced_scan_is_dated_with_the_outbox_clock`.
- `ShipmentScanTests`:
  - `A_synced_scan_keeps_when_the_server_took_it`;
  - `Only_a_synced_scan_can_have_a_sync_time`.

Without the fix in `SyncService`, the first `ScanRetentionTests` test fails: the accepted scan is still on the device.

## 5. Network (MASVS-NETWORK-1, MASVS-NETWORK-2)

**The API address** (`ApexPostApi:BaseAddress`) is checked when the app starts ([ApexApiOptions.cs](src/ApexPost.Courier.Core/Api/ApexApiOptions.cs)). It must be absolute and use `https://`. Plain `http://` is accepted only for this machine (`localhost`, `127.0.0.1`, `::1`), where nothing crosses a network. A wrong address stops the app with the reason. `appsettings.json` points at `https://localhost:7245/`.

**The token** is checked again on every request, in case the address changes later. `AuthHeaderHandler` refuses to put it on a request to another host over plain HTTP, and throws instead.

**Certificates.** The client uses `IHttpClientFactory` and .NET's default handler:
- No `ServerCertificateCustomValidationCallback` or `DangerousAcceptAnyServerCertificateValidator` exists anywhere in `src`.
- The server's certificate is checked against the operating system's trust store, as for any .NET client.
- .NET does not follow a redirect from HTTPS to plain HTTP.

**Pinning (MASVS-NETWORK-2): accepted, not done.** The client does not pin the API's certificate or key. The API runs on localhost with the development certificate, and a production host's certificate is not known yet. Pinning now would only be pinned to the development certificate. A phone app talking to a known production API should pin its public key and ship a backup pin.

**Telemetry (SF-23, fixed in S12).** The courier app can export its spans over OTLP when `Telemetry:OtlpEndpoint` is set. The spans name tracking numbers, in the `apexpost.tracking_number` tag and in the URLs of the API calls. Before S12 the endpoint accepted `http://` to any host, so a collector on another machine would have received them in clear text. It now follows the API address's rule: HTTPS, or plain HTTP only to this machine ([CourierAppHost.cs](src/ApexPost.Courier/CourierAppHost.cs)).

**Tests.**
- `ApexApiClientTests`:
  - `A_wrong_api_address_stops_the_app_with_the_reason`, with `http://api.apexpost.example/` and `http://192.168.1.20:5245/`;
  - `The_token_is_never_sent_over_plain_http_to_another_machine`;
  - `The_typed_client_comes_from_the_factory_and_the_app_never_makes_an_httpclient`.
- `UploadTracingTests`:
  - `An_otlp_endpoint_over_plain_http_to_another_machine_stops_the_start_with_its_reason` (new). Without the fix it fails for both addresses;
  - `An_otlp_endpoint_over_https_or_on_this_machine_is_accepted` (new);
  - `Each_upload_request_goes_out_inside_the_couriers_batch_span`, which also checks that the token is in no exported span.
- `NoRealNetworkTests` keeps every test off real sockets.

## 6. What the device's logs and telemetry contain (MASVS-STORAGE-2, MASVS-PRIVACY-1)

**Where logs go.** The console app writes its log lines to the screen, between the menu lines ([LineLoggerProvider.cs](src/ApexPost.Courier/LineLoggerProvider.cs)). It writes no log file. The defaults are Information for the app, Warning for `Microsoft` and `System.Net.Http.HttpClient`, and nothing for Polly. Couchbase Lite's own console output is limited to errors.

**What the log lines contain:**
- scan IDs and counts, for example "Saved scan scan::… locally as Pending" and "Outbox run: 3 sent, 3 synced…";
- a tracking number and a courier ID, when a batch waits or is put back;
- the server's reason for refusing a scan;
- the database folder when it opens;
- the app's own messages for a failed call, with a reference for a 5xx and never the server's internals.

**What they never contain:** the token, a request or response body, a scan's location or note, or a password.

The proof is `TokenHandlingTests.No_token_or_request_body_reaches_the_screen_even_with_every_log_category_at_trace`. It runs a whole session, with a scan whose note is "Secret note", every log category at Trace and a refused token. It then checks that the screen shows `[dbug` lines and the HTTP request lines, but no `fake-token`, no `Secret note` and no `"scanId"` from a body.

**Telemetry.** The spans are `UploadPendingScans`, with the number of pending scans, and `UploadShipmentScans`, with the tracking number and the number sent ([CourierTelemetry.cs](src/ApexPost.Courier.Core/Sync/CourierTelemetry.cs)). The HTTP client's spans record no exception. They carry no location, note, token or courier ID, and nothing is exported unless an endpoint is set (section 5).

## 7. OWASP MASVS v2 mapping

| Control | What it asks | The courier client | Status |
|---|---|---|---|
| MASVS-STORAGE-1 | Store sensitive data securely | Token in memory only. Scans in the app's own folder. No encryption at rest (Community edition) | Partly: SF-08 accepted |
| MASVS-STORAGE-2 | Prevent leakage of sensitive data | Synced scans purged after 7 days (SF-24). No log file. No token, body, location or note in logs or spans. Masked `ToString()` for tokens | Met, except freed database pages (section 4) |
| MASVS-CRYPTO-1 | Strong, current cryptography | The client does no cryptography of its own: TLS comes from the platform, and tokens are signed and checked by the server | Not applicable |
| MASVS-CRYPTO-2 | Key management | The client holds no key | Not applicable |
| MASVS-AUTH-1 | Secure authentication and authorisation | Bearer JWT from the API. Expiry and 401 handled. The server alone decides roles and checks the courier ID on every upload | Met |
| MASVS-AUTH-2 | Local authentication | Offline sign-in takes a courier ID only (SF-25) | Accepted risk |
| MASVS-AUTH-3 | Extra authentication for sensitive operations | Nothing on the device is more sensitive than recording a scan | Not applicable |
| MASVS-NETWORK-1 | Secure all network traffic | HTTPS to the API and the telemetry collector, plain HTTP only on this machine (SF-23). Token never sent in clear to another host. No certificate bypass | Met |
| MASVS-NETWORK-2 | Identity pinning | Not done (section 5) | Accepted risk |
| MASVS-PLATFORM-1 | Secure IPC | No IPC, deep links or exported components in a console app | Not applicable; a MAUI head must check |
| MASVS-PLATFORM-2 | Secure WebViews | No WebView | Not applicable |
| MASVS-PLATFORM-3 | Secure UI | The token prompt prints `*` per character. The screens show no token | Met |
| MASVS-CODE-1 | Up-to-date platform | .NET 10 | Met |
| MASVS-CODE-2 | Enforce app updates | A console program has no store or update channel | Not applicable; a phone app would use the store and a minimum version from the API |
| MASVS-CODE-3 | No components with known vulnerabilities | NuGet's audit runs on every restore, and CI's `-warnaserror` stops a build with a known vulnerable package (SF-01, SF-17) | Met |
| MASVS-CODE-4 | Validate untrusted input | Tracking number `APX-` plus eight digits, courier ID `^[A-Z0-9][A-Z0-9-]{0,31}$`, location ≤ 100 and note ≤ 500 characters. Stored documents are validated again when read. SQL++ texts are constants and take values only as parameters ([ScanQueries.cs](src/ApexPost.Courier.Offline/Storage/ScanQueries.cs)). The API's answers are read by a source-generated JSON context | Met |
| MASVS-RESILIENCE-1 to 4 | Anti-tampering, root detection, obfuscation, anti-debugging | None. The client holds no secret worth protecting from its own user: the token is the courier's own, and the server enforces every rule | Not applicable to this threat model |
| MASVS-PRIVACY-1 | Minimise access to sensitive data | No recipient data is stored. Retention limited (SF-24) | Met |
| MASVS-PRIVACY-2 | Prevent identification of the user | The courier ID is needed to attribute scans, which is the app's purpose | Met for its purpose |
| MASVS-PRIVACY-3 | Be transparent about data collection | Telemetry is off unless configured. The README and this document say what is stored and logged | Met |
| MASVS-PRIVACY-4 | Give the user control over their data | Sign Out clears the token. Scans leave the device a week after upload. Deleting the data folder removes everything | Partly: no in-app "delete my data" |

## 8. Accepted risks

| Risk | Why it is accepted | What would change it |
|---|---|---|
| **SF-08: the device database is not encrypted** | The Community edition cannot encrypt. The data is limited: no recipient data, no token, and now a week of synced scans at most. The disk is encrypted by the platform | Licensing the Enterprise edition, or notes starting to carry personal data |
| **Freed database pages keep purged text** (section 4) | Couchbase Lite Community has no secure delete, and SQLite reuses the space over time. Disk encryption covers it | The same as SF-08 |
| **SF-25: offline sign-in is not authentication** | Working without a server is the point of the app. Whoever holds a device can record scans under another courier's ID, and they are uploaded when that courier next signs in on the device. But the server accepts scans only under the token's own courier ID, and the courier sees them on Pending Scans first | A phone app should allow offline sign-in only for the courier whose token was last verified on that device, behind the phone's own lock |
| **No certificate pinning** | Only the development certificate exists | A production API with a known key |
| **No anti-tampering or root detection** | The client holds no secret of its own to protect | Storing a long-lived secret on the device |

## 9. What a MAUI head would supply

Core leaves the device-specific parts to the head. A phone app would have to supply:
- an `ITokenStore` backed by `SecureStorage`, cleared on sign-out and on a 401, as `InMemoryTokenStore` is;
- the database folder in the app's private storage (`FileSystem.AppDataDirectory`), excluded from cloud backups;
- an `INetworkStatus` from `Connectivity.ConnectivityChanged`;
- on Android, cleartext traffic switched off (`usesCleartextTraffic="false"`), with an exception only for a development host; on iOS, App Transport Security left on;
- offline sign-in only for the courier last verified on the device (SF-25);
- certificate pinning against the production API's public key;
- no exported activities or deep links unless needed, and if added, input from them validated like typed input.

## AI usage

This document and the work it records were done with Claude Code, Anthropic's AI coding assistant, and reviewed and committed by the student. [README.md](README.md#ai-usage-week-6) says what Claude Code did in each step and what the student did.
