# ApexPost tracking API

`ApexPost.Api` (Week 4, Parts B and C) exposes tracked shipments and their courier scans over REST. It reuses the Week 3 SQL Server database and data layer through dependency injection. Every request in this file is in [`src/ApexPost.Api/ApexPost.Api.http`](src/ApexPost.Api/ApexPost.Api.http), with one success and at least one failure per endpoint for both API versions.

```powershell
dotnet ef database update --project src/ApexPost.Infrastructure      # adds the TrackedShipments, TrackingScans, Intakes and IdempotencyKeys tables
dotnet run --project src/ApexPost.Api --launch-profile http          # http://localhost:5245 (https profile: https://localhost:7245)
```

The API reads the same `ConnectionStrings:ApexPostDb` user-secret as ApexPost.Web. In Development, the OpenAPI documents are at `/openapi/v1.json` and `/openapi/v2.json`, and Swagger UI is at `/swagger`.

**Every endpoint needs a JWT bearer token** (`Authorization: Bearer <token>`). Without a valid one the answer is a 401 ProblemDetails. Reading needs any valid token; creating, replacing and deleting shipments need the **Admin** role; status changes and scan uploads need the **Courier** role, and a courier uploads scans only under their own `courierId`; recording an intake needs **either** role. Otherwise the answer is a 403 ProblemDetails. In Development, get a token from `dotnet user-jwts create --project src/ApexPost.Api` or from `POST /dev/token`. [SECURITY.md](SECURITY.md) has the details.

## Versions

The version is the URL segment after `/api`: `/api/v2/shipments` (current) and `/api/v1/shipments` (deprecated). Both versions have the same eight endpoints, take the same requests and call the same service. Only their responses differ:

| | v1 (deprecated, the Part B contract) | v2 |
|---|---|---|
| Recipient | `recipientName`, `recipientPhone`, `recipientAddress`, `city` at the top level | One `recipient { name, phone, address, city }` object |
| Latest scan | Not included | `latestScan { scanType, location, scannedAtUtc }`, or `null` before the first scan |
| Enums (`status`, `scanType`, `shipmentStatus`) | Numbers: `"status": 2` | Names: `"status": "InTransit"` |
| Headers | `api-supported-versions: 2.0`, `api-deprecated-versions: 1.0`. Successful responses also carry `Deprecation`, `Sunset` and two `Link` headers to the versioning policy | `api-supported-versions: 2.0`, `api-deprecated-versions: 1.0` |

The unversioned Part B URLs (`/api/shipments…`) answer as v1 until v1's sunset on 31 May 2027. **[VERSIONING.md](VERSIONING.md)** lists every change, says whether each one breaks clients, and gives v1's retirement plan.

## Endpoints

`{version}` is `1` or `2`. `{trackingNumber}` is `APX-` followed by eight digits, in any letter case. Anything else does not match the route (404), so a malformed value never reaches an action.

| Verb | Route | Success | Errors | Description |
|---|---|---|---|---|
| GET | `/api/v{version}/shipments?page=&pageSize=&status=&city=` | **200** a page | 400 bad page, page size, status or city | Paged list ordered by tracking number. `page` defaults to 1 and `pageSize` to 20 (maximum 50). `status` is a name or number. `city` ignores case. |
| GET | `/api/v{version}/shipments/{trackingNumber}` | **200** the shipment | 404 unknown | One shipment |
| POST | `/api/v{version}/shipments` | **201** the shipment, `Location: /api/v{version}/shipments/{trackingNumber}` | 400 invalid body; **409** tracking number in use; 415 not JSON | Creates a shipment in status Created |
| PUT | `/api/v{version}/shipments/{trackingNumber}` | **200** the shipment | 400; 404; **409** shipment Delivered or Failed; 415 | Replaces the recipient and weight; every field is sent |
| PATCH | `/api/v{version}/shipments/{trackingNumber}/status` | **200** the shipment | 400 unknown status; 404; **409** not the next status, or someone else changed the shipment ([Row versions](#row-versions)); 415 | Changes the status only |
| DELETE | `/api/v{version}/shipments/{trackingNumber}` | **204** no body | 404; **409** not in Created status, or received at a counter | Deletes a shipment that no courier has handled and no counter has received |
| POST | `/api/v{version}/shipments/{trackingNumber}/scans` | **200** the upload result | 400 malformed scans; 404; **409** a parallel upload won (send again); 415 | Bulk upload of a courier's offline scans (Part A); idempotent |
| GET | `/api/v{version}/shipments/{trackingNumber}/scans` | **200** the scans, oldest first | 404 unknown | Scan history |
| POST | `/api/v2/intakes`, also `/api/intakes` | **201** the intake | 400 invalid body; 404 unknown shipment; 415 | Records that a counter received a parcel, v2 only ([Intakes](#intakes)) |
| GET | `/api/v2/partner/shipments/{trackingNumber}` | **200** status, city and latest scan | **401** no or invalid `X-Api-Key`; 404 unknown | For partner companies, v2 only, read-only. Takes a partner API key in `X-Api-Key` instead of a bearer token. No recipient name, phone or address, and no scan locations |

Any endpoint can also return **500** for a failure that is not the caller's (see [Errors](#errors)). A route that does not exist, or a version that does not exist (`/api/v3/…`), is a 404, and a wrong method a 405.

Every POST and PATCH above also takes an optional `Idempotency-Key`, so that sending it twice changes things once ([Idempotency-Key](#idempotency-key)).

### Status codes

| Code | When |
|---|---|
| 200 OK | A successful read, update, status change or scan upload |
| 201 Created | A shipment was created; `Location` gives its URL (`CreatedAtAction`). Or an intake was recorded; it has no URL of its own, so no `Location` |
| 204 No Content | A shipment was deleted |
| 400 Bad Request | Validation failure: `ValidationProblemDetails`, with errors keyed by the JSON field |
| 401 Unauthorized | No bearer token, or one that is expired or not valid for this API. `WWW-Authenticate` says which. On the partner route: no `X-Api-Key`, or one that is no partner's key |
| 403 Forbidden | A valid token without the role the action needs (Admin to create, replace or delete; Courier to change a status or upload scans; one of the two to record an intake), or a scan upload under another courier's ID |
| 404 Not Found | Unknown tracking number, malformed tracking number, unknown route, unknown API version |
| 405 Method Not Allowed | A known route with a verb it does not support, for example `DELETE /api/v2/shipments` |
| 409 Conflict | Duplicate tracking number; a status move that is not allowed; deleting a shipment that is not Created or that a counter has received; changing a finished shipment; a concurrent change won; a status change with an old `rowVersion` |
| 415 Unsupported Media Type | A body that is not `application/json` |
| 500 Internal Server Error | Any unexpected failure, through the global exception handler |

No error is ever returned with 200.

## Status rules

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> PickedUp
    PickedUp --> InTransit
    InTransit --> OutForDelivery
    OutForDelivery --> Delivered
    OutForDelivery --> Failed
    Delivered --> [*]
    Failed --> [*]
```

- **PATCH** moves only to the next status. Anything else is a 409 that names the allowed next status, for example *"A shipment cannot move from Created to Delivered. The next status can only be PickedUp."*
- **PUT** works until the shipment is Delivered or Failed.
- **DELETE** works only while the shipment is Created and no counter has received it; after that, couriers' scans or an intake refer to it.
- **Scans** follow the same chain. There is no OutForDelivery scan type, so a client moves the shipment there with PATCH (the courier app's **Out for Delivery** action) before a Delivered or Failed scan is accepted.

All three rules are in the domain (`TrackedShipment`, `TrackingStatusRules`) and the service, never in a controller.

## Requests and validation

The request DTOs are `CreateShipmentRequest`, `UpdateShipmentRequest`, `UpdateStatusRequest`, `ScanUploadRequest` and `RecordIntakeRequest`. None is ever bound to an EF entity. `[ApiController]` validates them before the action runs. A failure is a 400 `ValidationProblemDetails` whose keys and messages use the JSON names, for example `"weightKg": ["weightKg must be between 0.1 and 70 kg."]` or `"scans[1].scannedAtUtc"`.

| Field | Rule |
|---|---|
| `trackingNumber` | Required; matches `^APX-\d{8}$` with ASCII digits (`.NET`'s `\d` would also accept other scripts' digits) |
| `weightKg` | Required; 0.1 to 70 |
| `recipientName`, `recipientAddress`, `city` | Required, not blank; at most 100, 200 and 80 characters |
| `recipientPhone` | Required; **custom `[PhoneNumber]`**: 7 to 15 digits, with an optional leading `+`, spaces, hyphens and brackets. It is the domain's own rule, so the two cannot disagree. |
| `status` | Required; a known status, by name (`"PickedUp"`) or number (`1`) |
| `rowVersion` (v2 status change) | Optional; 12 characters, as a shipment response gave it |
| `scans` | 1 to 100 scans. **Custom `IValidatableObject`**: a scan ID appears only once per upload. |
| `scans[i].scanId` | Required; `scan::` followed by a GUID, the ID the courier's device gave the scan |
| `scans[i].scanType` | Required; `Pickup`, `InTransit`, `Delivered` or `Failed` |
| `scans[i].location`, `courierId`, `notes` | Location and courier required; at most 100, 32 and 500 characters |
| `scans[i].scannedAtUtc` | Required; **custom `[NotInFuture]`**: at most 5 minutes ahead of the server clock, to allow for phone clock drift |

The fields of an intake are under [Intakes](#intakes).

A body that is not valid JSON, or a value of the wrong type, is reported against its JSON path as `"$.status": ["The input was not valid."]`. The serializer's own message is not returned, because it names internal types.

## Errors

Every error response is **ProblemDetails** (`application/problem+json`), with `type`, `title`, `status`, `instance` (the method and path) and `traceId`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "The request conflicts with the current data.",
  "status": 409,
  "detail": "Only a shipment in Created status can be deleted; this one is InTransit.",
  "instance": "DELETE /api/v2/shipments/APX-24200001",
  "traceId": "00-7c94b1f1a3049f36ed6f8c4be0ebce36-61cfbb396044b0dc-00"
}
```

- **`ApiExceptionHandler`** is the global `IExceptionHandler`. It decides **by exception type only**:
  - the service's `RequestValidationException` becomes 400;
  - a `NotFoundException` becomes 404;
  - a `ConflictException` becomes 409. This includes the unit of work's duplicate-key and concurrency conflicts.

  The messages of these types are written for the caller and are returned in every environment.
- **Anything else is a 500.** That includes an `ArgumentException` thrown by a library: a bug or an outage, not a bad request.
  - The 500 is logged with its stack trace.
  - Outside Development the response says only *"An unexpected server error occurred."* and asks the caller to quote the `traceId`.
  - Only in Development does it add an `exception` member with the type, message and stack trace.
- **Errors with no body** (an unmatched route, a wrong method, a wrong content type) get a ProblemDetails body from `UseStatusCodePages`.

This differs from Week 3's web application, which reads stack traces to tell a domain `ArgumentException` from a framework one ([ADR 0018](docs/adr/0018-exceptions-to-problem-details-status-codes.md)). The tracking service converts input errors into the typed `RequestValidationException` itself, so the API needs no such heuristic ([ADR 0026](docs/adr/0026-api-errors-by-exception-type.md)).

## Idempotent scan upload

A courier's device saves scans offline with its own IDs (`scan::{Guid}`, Part A), then uploads them for one shipment:

```json
POST /api/v2/shipments/APX-24200001/scans
{ "scans": [ { "scanId": "scan::0199a002-0000-7000-8000-000000000001", "scanType": "Pickup",
               "location": "Riverside Depot", "courierId": "CR-001", "scannedAtUtc": "2026-11-01T08:00:00Z" } ] }
```

```json
200 OK
{ "accepted": 2, "duplicatesSkipped": 0, "rejected": 1,
  "rejections": [ { "scanId": "scan::0199a002-0000-7000-8000-000000000003",
                    "reason": "A Delivered scan cannot be recorded: a shipment cannot move from InTransit to Delivered; the next status can only be OutForDelivery." } ],
  "shipmentStatus": "InTransit" }
```

v1 returns the same counts, with `"shipmentStatus": 2`.

Each scan is counted exactly once:
- **Duplicate.** The scan ID is already stored for this shipment. Re-sending an upload (after a timeout or a lost response) stores nothing twice; it only reports the scans again as `duplicatesSkipped`.
- **Accepted.** New scans are applied **oldest first**, so a pickup and a later in-transit scan sent together move the shipment in the order they happened. A scan for the next status moves the shipment. A repeat (a second hub's InTransit) or a late scan for a stage already passed is kept as history, and the status never goes backwards.
- **Rejected,** with the reason. Nothing is stored for it. This covers:
  - a scan the status rules refuse;
  - a scan ID already used for a *different* shipment. The reason does not name that shipment, so scan IDs cannot be used to discover tracking numbers.

The device marks accepted and duplicate scans **Synced**, and only the listed rejections **Failed**. A rejected scan may be sent again later: a Delivered scan is accepted once the shipment is OutForDelivery.

**Consistency.** Everything accepted is saved in **one commit**. Two uploads of the same shipment at the same time cannot both save:
- the scan ID is a unique key (`AK_TrackingScans_ScanId`);
- the shipment row has a `rowversion`.

The loser gets a **409** saying *"Send the upload again"*, and the retry reports the winner's scans as duplicates. In 30 rounds of two parallel identical uploads against SQL Server, every round gave one 200 and one 409, and no scan was ever stored twice.

**Whole-request failures.** A malformed scan, or a scan time in the future, fails the whole request with a 400 that names it, for example `scans[2].scannedAtUtc`. That is a client defect rather than a business decision, and the key tells the device which scan to fix.

## Intakes

The Branch app records a parcel received at the counter: its condition, notes, and where and when it happened (Week 10, Part B). The photo stays on the device; only its data is sent.

```json
POST /api/intakes
{ "trackingNumber": "APX-24200003", "condition": "Damaged", "notes": "One corner is dented.",
  "latitude": 51.5074, "longitude": -0.1278, "accuracyMeters": 12.5, "capturedAtUtc": "2026-11-01T08:00:00Z" }
```

The answer is **201** with the same fields, plus the intake's `id` and `receivedAtUtc`, the time of the server.

| Field | Rule |
|---|---|
| `trackingNumber` | Required; the format above, and a shipment that exists (otherwise 404) |
| `condition` | Required; `Good`, `Damaged`, `Wet` or `Opened` |
| `notes` | Optional; at most 300 characters |
| `latitude`, `longitude` | Optional, but only together; -90 to 90 and -180 to 180 |
| `accuracyMeters` | Optional; not negative, and only with a position |
| `capturedAtUtc` | Required; when the device recorded it, which may be long before it was sent. At most 5 minutes ahead of the server clock |

- **The status of the shipment does not change.** An intake can arrive hours late from a device that was offline, when a courier has already moved the parcel on. It is accepted in every status for the same reason.
- **A received shipment cannot be deleted.** The DELETE answers 409 and the foreign key refuses it as well, so a record of who handed in what is never lost.
- **`/api/intakes` is `/api/v2/intakes`.** The address in the brief has no version. It is rewritten to v2, because v1 is deprecated and gets no new features.
- **The database has the same rules.** `CK_Intakes_Condition` and `CK_Intakes_Position` refuse what the domain refuses.

## Idempotency-Key

A device that loses the connection after sending a change cannot know whether it arrived, so it has to send it again. With an `Idempotency-Key` the second request changes nothing (Week 10, OF5):

```http
POST /api/intakes
Idempotency-Key: 0199a003-0000-7000-8000-000000000001
X-Device-Id: 0199a004-0000-7000-8000-000000000001
```

| Header | Meaning |
|---|---|
| `Idempotency-Key` | Optional. A GUID for this change; the Branch app sends the ID of its outbox entry |
| `X-Device-Id` | Optional. The GUID of the device, stored with the key |
| `Idempotency-Replayed: true` | In the response: this is the first response again, and nothing was changed now |

It works for every POST and PATCH that needs a token, in v1 and v2. PUT and DELETE do not need it, and a request without the header works as before.

| Case | Answer |
|---|---|
| A new key | The request runs. If it succeeds (2xx), its key and response are stored in `IdempotencyKeys` |
| The same request with the same key | The first status code, body and `Location` again |
| Two with the same key at the same moment | The second waits for the first, then gets the first's response |
| The request failed (4xx or 5xx) | Nothing is stored, so the same key can be sent again once the cause is gone |
| The same key for a different method, path or body | 400, key `Idempotency-Key` |
| A key or device ID that is not one GUID | 400, key = the header's name |

- **Together or not at all.** The change, its key and the response are saved in one transaction, and the response is sent only after the commit. If the server stops in between, neither is there, and the next attempt does the work. Within a request with a key, EF Core does not retry a lost connection by itself: the device does.
- **A lock per key** (`sp_getapplock`) makes the second of two requests wait. After 15 seconds it gives up with a 500, and the device tries again later.
- **Authorization comes first.** A repeat needs a valid token and the role, like the first request.
- **A sign-in is never stored,** because its response is an access token.
- **The stored response can hold the recipient's name, phone and address.** It is not copied into the `DataChanges` history. Keys are not cleaned up yet: a device may send an entry again long after it was created.
- **The version headers** (`api-supported-versions`, and v1's `Deprecation` and `Sunset`) are not in a repeated response.

To see that each change arrived once:

```sql
SELECT IdempotencyKey, DeviceId, HttpMethod, Path, StatusCode, JSON_VALUE(ResponseBody, '$.trackingNumber') AS TrackingNumber, CreatedAtUtc
FROM dbo.IdempotencyKeys ORDER BY IdempotencyKeyId;
```

## Row versions

A device that changes a status offline decides on the shipment as it last saw it. By the time the change is sent, someone else may have changed the shipment. The row version finds this out (Week 10, OF6, v2 only):

1. Every v2 shipment response has a `rowVersion`, from the `rowversion` column of `TrackedShipments`. SQL Server gives the row a new value with every change.
2. The device keeps it with the shipment and sends it back with the status change: `{ "status": "InTransit", "rowVersion": "AAAAAAAAB9E=" }`.
3. If the stored shipment has another version, nothing is changed and the answer is a 409 with the stored shipment:

```json
{
  "title": "The request conflicts with the current data.",
  "status": 409,
  "detail": "Someone else changed shipment APX-24200003 after you read it. It is now PickedUp.",
  "instance": "PATCH /api/v2/shipments/APX-24200003/status",
  "currentShipment": { "trackingNumber": "APX-24200003", "status": "PickedUp", "rowVersion": "AAAAAAAAB9I=", "recipient": { } }
}
```

(`type`, `traceId` and some fields of the shipment are left out here.) The client can show both versions, and send its change again with the new `rowVersion`.

| Status change | Answer |
|---|---|
| With the current version | 200 with the next version |
| With an old version | 409 with `currentShipment`, also when the status would be allowed |
| With the current version, but not the next status | 409 without `currentShipment`: the status rules refuse it |
| Without a version | Only the status rules apply, as before |
| `rowVersion` that is not 12 characters | 400, key `rowVersion` |

- **No gap between the check and the save.** The `UPDATE` itself asks for the version that was checked (`WHERE RowVersion = ...`). A change that arrives in between also ends as this 409.
- **In the body, not as `If-Match`.** HTTP defines 412 as the answer to a failed `If-Match`, and this API answers 409 for every conflict with the stored data.
- **A new address is also a change.** The version belongs to the whole row, so a corrected recipient gives a conflict as well. A scan that does not move the status and an intake leave the row as it is.
- **With an `Idempotency-Key`** a repeat gets the first response, so a device never conflicts with its own change. A 409 is not stored.
- **PUT and DELETE take no version.** They are not queued offline.

## Design notes

- **Thin controllers.** `ShipmentsController` and `ScansController`, once per version (`Controllers/V1`, `Controllers/V2`), bind the request, call `ShipmentTrackingService` once and return `Ok`, `CreatedAtAction` or `NoContent`. They catch nothing. Tests check that the service is their only dependency, and that v1 and v2 have the same routes, operation IDs and requests (only v2's status change also takes a `rowVersion`).
- **Separate tracking model.** `TrackedShipment` is separate from the counter's Week 3 `Shipment`, which is priced and billed at a branch, has no recipient or status, and caps weight at 30 kg. The migration `AddShipmentTracking` only adds tables ([ADR 0025](docs/adr/0025-tracked-shipments-beside-counter-shipments.md)).
- **Audit and least privilege.** API changes are recorded in the Week 3 `DataChanges` history, with the request's trace ID as the correlation ID. [`database/security/apexpost-api-role.sql`](database/security/apexpost-api-role.sql) is the API's least-privilege role: the tracking tables, the intakes and idempotency keys (add and read only) and the audit table.
- **Enums.** Requests accept enums as names or numbers in both versions. v1 responses write numbers (`"status": 1`) and v2 responses write names (`"status": "PickedUp"`). Changing a response's type breaks clients, which is why v2 is a new version ([VERSIONING.md](VERSIONING.md)).
- **Documented contract.** The OpenAPI documents are generated from the controllers and the XML comments. They are committed as [`contracts/v1.json`](contracts/v1.json) and [`contracts/v2.json`](contracts/v2.json), and a test fails when the API no longer matches them. The typed C# client [`ApexPost.Client`](src/ApexPost.Client) is generated from `contracts/v2.json` ([ADR 0028](docs/adr/0028-openapi-contracts-and-generated-client.md)).
- **Fictional data only.** No secret is in a committed file.
