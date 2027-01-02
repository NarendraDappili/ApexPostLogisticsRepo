# ApexPost Logistics

ApexPost is a .NET 10 ASP.NET Core MVC application for post-office counters:
- retail sales, shipments, and money orders with identity verification;
- voids and refunds;
- branch stock;
- branch reports;
- staff and branch administration.

**Repository:** <https://github.com/NarendraDappili/ApexPostLogisticsRepo>

Data lives in **Microsoft SQL Server** (`ApexPostDb`), accessed through **EF Core 10** with code-first migrations.

Week 4 adds the courier side. **Part A** is an offline store for the courier device: shipment scans saved as JSON documents in an embedded **Couchbase Lite** database, with an outbox that uploads them later ([details below](#courier-offline-store-week-4-part-a), [OFFLINE-DESIGN.md](OFFLINE-DESIGN.md)). **Part B** is **ApexPost.Api**, a REST API for tracked shipments and the idempotent upload of those scans, on the same SQL Server database ([details below](#tracking-api-week-4-part-b), [API-NOTES.md](API-NOTES.md)). **Part C** documents that API with OpenAPI and Swagger UI and versions it: v1 keeps the Part B contract and is deprecated, and v2 is current. It also adds **ApexPost.Client**, a typed C# client generated from the committed contract ([details below](#api-documentation-openapi-and-swagger-ui-week-4-part-c), [VERSIONING.md](VERSIONING.md)). **Part D** secures the API, with JWT bearer tokens and Courier/Admin roles, a check that couriers upload only their own scans, API keys for one read-only partner route, and HTTPS with HSTS ([SECURITY.md](SECURITY.md)). It also adds **ApexPost.Courier**, the courier's app. It is a console program on top of the offline store that signs in, uploads Pending scans through a typed client with retries and a circuit breaker, and syncs by itself when the network comes back ([details below](#courier-app-week-4-part-d), [RESILIENCE.md](RESILIENCE.md)).

Weeks 7 and 8 add **ApexPost.Branch**, a .NET MAUI app for branch staff on **Android and Windows**, which works through the tracking API ([details below](#branch-app-weeks-7-to-9), [MAUI-DESIGN.md](MAUI-DESIGN.md)). Week 9 makes it the branch's daily tool, with the camera, the location, CSV files, labels and a dispatch bag ([WEEK9-DESIGN.md](WEEK9-DESIGN.md)).

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- SQL Server 2019 or later: Developer, Express or LocalDB. It was developed on SQL Server 2025, and CI uses the SQL Server 2022 container image.
- Optional: `sqlcmd` or SQL Server Management Studio, to run the scripts in [`/sql`](sql/) and [`/database`](database/).

The EF Core command-line tool (`dotnet-ef` 10.0.13) is pinned in [`dotnet-tools.json`](dotnet-tools.json). `dotnet tool restore` installs exactly that version for this repository; no global install is needed. Run all commands from the repository root.

## Quick start

```powershell
.\scripts\setup-dev.ps1                      # tool restore, connection string and demo password in user-secrets, create and migrate ApexPostDb
dotnet run --project src/ApexPost.Web        # seeds the demo data on the first start
```

[`scripts/setup-dev.ps1`](scripts/setup-dev.ps1) defaults to the local default instance with Windows authentication. For LocalDB, pass `-ConnectionString "Server=(localdb)\MSSQLLocalDB;Database=ApexPostDb;Trusted_Connection=True"`. It never overwrites a connection string you have already set. The steps below explain what it does, and how to do each one by hand.

## 1. Set the connection string (user-secrets)

The connection string is never committed. In Development it comes from user-secrets. The web project already has a `UserSecretsId`, so do **not** run `dotnet user-secrets init`.

```powershell
# Local default instance, Windows authentication
dotnet user-secrets set --project src/ApexPost.Web "ConnectionStrings:ApexPostDb" "Server=.;Database=ApexPostDb;Trusted_Connection=True;TrustServerCertificate=True"

# Or LocalDB
dotnet user-secrets set --project src/ApexPost.Web "ConnectionStrings:ApexPostDb" "Server=(localdb)\MSSQLLocalDB;Database=ApexPostDb;Trusted_Connection=True"
```

`dotnet ef` reads the same secret, so migrations target the database the app uses. Outside Development, supply `ConnectionStrings__ApexPostDb` through the deployment's secret store or an environment variable. If the setting is missing, the app refuses to start and tells you so.

The partner integration API key is a secret too:

```powershell
dotnet user-secrets set --project src/ApexPost.Web "ApexPost:Security:Integration:ApiKey" "<local-integration-key>"
```

Without it, `/integration/parcel-status` returns 500 ("not configured") by design.

## 2. Create ApexPostDb and apply the migrations

```powershell
dotnet tool restore
dotnet ef database update --project src/ApexPost.Infrastructure
```

This creates `ApexPostDb` if it does not exist and applies every migration:
- tables, keys and constraints;
- the four stored procedures;
- the workload indexes.

EF Core creates the database with `READ_COMMITTED_SNAPSHOT ON`, which the application expects: readers never wait for writers (see [sql/README.md](sql/README.md)). The application itself never creates or migrates the schema.

**If a DBA creates the database instead,** use the reviewed idempotent script:

```powershell
sqlcmd -S . -E -Q "CREATE DATABASE ApexPostDb; ALTER DATABASE ApexPostDb SET READ_COMMITTED_SNAPSHOT ON;"
sqlcmd -S . -E -d ApexPostDb -I -i database\ApexPostDb.idempotent.sql
```

`-I` turns on `QUOTED_IDENTIFIER`. `sqlcmd` leaves it off by default, and the filtered index on staff email needs it. The script can be run again safely.

**For a shared or production server,** give the application's login only the least-privilege role in [database/security/apexpost-app-role.sql](database/security/apexpost-app-role.sql): no `DELETE`, no DDL, and an append-only audit trail. Run migrations under a separate deployment login.

## 3. Run

```powershell
dotnet run --project src/ApexPost.Web
```

Open http://localhost:5145 (or https://localhost:7163 with the `https` profile).

On the first start in Development, an **empty, migrated** database is seeded with fictional demo data:
- 5 branches with 2 counters each;
- 20 staff;
- 30 products in 3 categories, stocked at every branch;
- 10 zones with 60 shipping rates;
- 240 sales over the last 60 days, with their shipments, money orders and identity verifications.

The seed is saved in one transaction. A database that already has data is never touched. If migrations are pending, the seeder logs the `dotnet ef database update` command to run and seeds nothing.

To start again from scratch:

```powershell
dotnet ef database drop --project src/ApexPost.Infrastructure
dotnet ef database update --project src/ApexPost.Infrastructure
```

## Demo accounts

Every seeded account uses the Development demo password: the user-secret `ApexPost:DemoSeed:Password`. No password is committed.
- `scripts/setup-dev.ps1` generates a random one and prints it. See it again with `dotnet user-secrets list --project src/ApexPost.Web`.
- Or choose your own before the first run: `dotnet user-secrets set --project src/ApexPost.Web "ApexPost:DemoSeed:Password" "<at least 10 characters>"`.

Only per-user PBKDF2 hashes are stored. The data is fictional, and the seeder never runs outside Development.

| Role | Staff ID | Home branch |
|---|---|---|
| Counter Clerk | `STF-CLERK-01-A`, `STF-CLERK-01-B` … `STF-CLERK-05-B` | BR-NORTH (01) … BR-CENTRAL (05) |
| Branch Manager | `STF-MANAGER-01` … `STF-MANAGER-05` | BR-NORTH … BR-CENTRAL |
| Auditor | `STF-AUDITOR-01` … `STF-AUDITOR-03` | BR-NORTH, BR-SOUTH, BR-EAST |
| Administrator | `STF-ADMIN-01`, `STF-ADMIN-02` | BR-WEST, BR-CENTRAL |

Seeded values you can use: products `PRD-001` … `PRD-030` (`PRD-001`–`PRD-003` start at low stock), counters `C-01` and `C-02` at every branch, and zones `ZONE-01` … `ZONE-10`.

## Using the application

- **Navigation:** the left menu shows only the screens your role may use, grouped into Overview, Counter, Inventory, Management, Administration and Audit. The current screen is highlighted. On a phone, open the menu with the button at the top left.
- **Top bar:** shows where you are (breadcrumb), your home branch, your role, and Sign out.
- **Branch:** clerks and branch managers work at their home branch only, so it is shown as fixed text marked "Your home branch". Administrators and auditors may view every branch, so they choose it from a dropdown.
- **Forms:** codes that refer to stored records (counters, products, zones, payment methods, roles) are dropdowns, so you pick a valid value instead of typing one.
- **Dates and times:** reports take a From and a To date from date pickers. A branch's opening hours are picked as times for Monday to Friday, Saturday and Sunday (leave both empty for a closed day) and saved as text such as "Mon-Fri 09:00-17:30; Sat 09:00-12:30".
- **Lists:** in the catalogue, a product at or below the low-stock threshold (`Inventory:LowStockThreshold`, the same value the dashboard and reports use) gets a highlighted "Low stock" badge; the row itself keeps the normal list colours. Staff and branch lists show each row's status and its actions side by side.
- **Audit log:** under **Audit**, three tabs:
  - **Requests:** every screen request, with its status;
  - **Data changes:** every row inserted, updated or deleted, with its old and new values;
  - **Security:** sign-ins, sign-outs and refusals.

  Each tab has filters, paging and a CSV export, and a correlation ID opens a trace of one request across all three. Auditors and administrators see every branch and all three tabs. Branch managers see their own branch's requests and data changes. Clerks have no access. See [ADR 0024](docs/adr/0024-complete-audit-trail-and-audit-log-screen.md).
- **Look:** yellow, red and black (about 50/30/20), with the logo as a faint watermark. All styling is one stylesheet (`wwwroot/css/site.css`), so it works under the strict Content Security Policy. See [ADR 0023](docs/adr/0023-application-shell-and-theme-under-the-strict-csp.md).

### Suggested walkthrough

1. **Shipment.** Sign in as `STF-CLERK-01-A`. Under **Shipping**, create shipment `SHP-DEMO-1` for transaction ID `TX-DEMO-1`, zone `ZONE-01`, 2 kg. The label shows the charge from the rate table.
2. **Money order.** Under **Money orders**, issue `MO-DEMO-1` for 1500.00 with transaction ID `TX-DEMO-1`.
   - The fee is calculated (2.50 + 1%), and you are taken to the verification step.
   - Choose **Passport** and enter `AB123456`. The simulated verifier returns *Verified*, and only `****3456` is stored. Numbers ending in `0000` simulate a rejection.
3. **Sale.** Under **Counter basket**, use transaction ID `TX-DEMO-1`, counter `C-01`, a retail row (for example `PRD-004` × 2), shipment `SHP-DEMO-1` and money order `MO-DEMO-1`, then pay. Every price is calculated on the server, and the sale, its lines, its payment and the stock decrement are saved in one transaction.
4. **Manager.** Sign in as `STF-MANAGER-01`.
   - Under **Transactions**, void or refund `TX-DEMO-1` with a reason; its stock is returned.
   - Under **Catalogue and stock**, adjust stock for a product (it runs `usp_AdjustStock` and records the history).
   - Open **Reports** for sales (retail vs services) on a day or over a from-to period, with a row per day, plus low stock, shipping volume, and money orders with their verifications. The quick links pick today, the last 7 or 30 days, or this month.
5. **Administrator.** Sign in as `STF-ADMIN-01`.
   - Under **Staff** and **Branches**, add, edit, deactivate and reactivate.
   - Under **Catalogue and stock**, revise a category's prices by a percentage (one set-based `UPDATE`).
6. **Auditor.** Sign in as `STF-AUDITOR-01`, and open **Audit log**.
   - **Data changes** shows the sale from step 3, the stock it took (`Quantity` old → new), the void, the adjustment and the repriced products. A password change shows as `(hidden)`.
   - **Security** shows the sign-ins and sign-outs of the walkthrough. A wrong password shows as `SignInFailed` with the reason `WrongPassword`.
   - Select a correlation ID to see everything that one request recorded.
   - The console log shows the same records under the `ApexPost.Audit` category, without the values.

## Courier offline store (Week 4, Part A)

Couriers record pickups and deliveries without a network. Each scan is saved first on the device, in an embedded **Couchbase Lite 4.1** database, and uploaded later. Why it works this way, how conflicts are handled and why the database belongs to one process are explained in **[OFFLINE-DESIGN.md](OFFLINE-DESIGN.md)**. The Week 3 SQL Server code is not involved and was not changed.

| Project | Contents |
|---|---|
| [`ApexPost.Courier.Offline`](src/ApexPost.Courier.Offline) | `Domain`: `ShipmentScan`, `ScanId`, `IScanRepository`, `IShipmentUploader`, with no Couchbase types (a test enforces this). `Storage`: `CourierDatabase`, `CouchbaseScanRepository`, `ScanChangeMonitor`, the SQL++ queries. `Sync`: `OutboxService`, `FakeShipmentUploader`. |
| [`ApexPost.Courier.Offline.Harness`](src/ApexPost.Courier.Offline.Harness) | The console test harness |
| [`ApexPost.Courier.Offline.IntegrationTests`](tests/ApexPost.Courier.Offline.IntegrationTests) | 90 tests on real temporary databases; no SQL Server or network needed. The 39 that need no database at all (scan model, IDs, domain independence) are in [`ApexPost.UnitTests`](tests/ApexPost.UnitTests). |

**Run the harness** (no Couchbase Server, Sync Gateway or network needed):

```powershell
dotnet run --project src/ApexPost.Courier.Offline.Harness                          # courier CR-001, data in %LOCALAPPDATA%\ApexPost\CourierOffline
dotnet run --project src/ApexPost.Courier.Offline.Harness -- --courier CR-007 --data .\courier-data
```

On an empty device it offers five fictional sample scans. The menu is **Add Scan**, **Find by Tracking Number**, **List Pending**, **Simulate Sync**, **Delete Scan** and **Exit**. The header above the menu shows the live pending count and the courier's scans per type. **Simulate Sync** asks whether the network is available: answer `n` and every scan stays Pending; answer `y` and they are uploaded to the fake server. That server rejects a scan time more than 5 minutes in the future and reports a re-sent scan ID as a duplicate. Starting a second harness on the same data folder is refused, because the database is single-process.

**Document model.** The database is `apexpost_courier`, and scans live in its default collection. Each document's key is `scan::{Guid}` (a version 7 GUID, so newer IDs sort later):

```json
{
  "trackingNumber": "APX-24000001",
  "scanType": "Pickup",
  "courierId": "CR-001",
  "location": "Riverside Depot",
  "scannedAtUtc": "2026-11-05T05:22:41.1234567Z",
  "notes": "Collected from front desk",
  "syncStatus": "Pending"
}
```

Enums are stored by name. `scannedAtUtc` is fixed-width UTC text, so sorting the text gives time order. Reads and writes by ID are key-value operations (`GetDocument` / `Save` on the key), and a new scan's save fails instead of overwriting an existing ID.

**SQL++ queries and indexes.** The queries are in [`ScanQueries.cs`](src/ApexPost.Courier.Offline/Storage/ScanQueries.cs). Their text is constant, and every value is a `$parameter`; a test fails if any query contains a quoted value. Each index starts with the filtered field. Its second key is the sort or grouping field, so `Explain()` shows an index search with no temporary sort, and a test checks that:

| Query | SQL++ | Index | Plan (`Explain()`) |
|---|---|---|---|
| One parcel's history, oldest first | `WHERE trackingNumber = $trackingNumber ORDER BY scannedAtUtc` | `idx_scans_trackingNumber` (trackingNumber, scannedAtUtc) | `SEARCH _ USING INDEX idx_scans_trackingNumber (<expr>=?)` |
| Pending scans | `WHERE syncStatus = $syncStatus ORDER BY scannedAtUtc` (value `Pending`) | `idx_scans_syncStatus` (syncStatus, scannedAtUtc) | `SEARCH _ USING INDEX idx_scans_syncStatus (<expr>=?)` |
| Scans per type for one courier | `SELECT scanType, COUNT(*) AS scanCount … WHERE courierId = $courierId GROUP BY scanType` | `idx_scans_courierId_scanType` (courierId, scanType) | `SEARCH _ USING INDEX idx_scans_courierId_scanType (<expr>=?)` |

With single-field indexes, the first two queries used their index but still sorted the results in a temporary B-tree, and the courier count read every document (`SCAN _`). The third index is an addition to the two the brief requires; each index costs a little on every save.

**Change listener.** `ScanChangeMonitor` registers a collection change listener. Each notification logs the changed document IDs and recounts the Pending scans (`Scan documents changed: scan::…; pending scans: 3`), and the harness header shows that live count. `CourierDatabase` keeps every listener token and removes them all in `Dispose()` before it closes the database, and closing waits for a notification in progress.

**Outbox.** `OutboxService.SyncPendingAsync()` uploads the Pending scans, oldest first, in batches of 20 through `IShipmentUploader`. The server's answer marks each scan: accepted or duplicate becomes Synced, rejected becomes Failed with the reason. A failed upload leaves the remaining scans Pending, and runs never overlap. In Part D, the real API client replaces `FakeShipmentUploader`.

**Screenshots** from the harness are in [`docs/screenshots/week4-partA`](docs/screenshots/week4-partA/README.md):
- the query results: one parcel's history, the pending list, and the per-type counts in the header;
- the listener log after adding, syncing and deleting scans;
- the outbox offline and online, including a rejected scan marked Failed;
- a second process refused.

## Tracking API (Week 4, Part B)

`ApexPost.Api` is an ASP.NET Core Web API for tracked shipments and their courier scans. It uses minimal hosting (no `Startup.cs`). Through dependency injection it reuses the Week 3 `ApexPostDbContext`, unit of work, audit interceptors and error types. **[API-NOTES.md](API-NOTES.md)** has the endpoint and status-code tables, the validation rules, the error format and how the scan upload stays idempotent.

| Project | Contents |
|---|---|
| [`ApexPost.Api`](src/ApexPost.Api) | `Program.cs`. `Controllers/V1` and `Controllers/V2`: `ShipmentsController`, `ScansController`. `Contracts`: request DTOs and v1's response DTOs; `Contracts/V2`: v2's response DTOs. `Validation`: the custom rules. `Errors/ApiExceptionHandler`. `Routing`: the `{trackingNumber:trackingNumber}` constraint. `OpenApi` and `Versioning` (Part C). [`ApexPost.Api.http`](src/ApexPost.Api/ApexPost.Api.http) |
| Week 3 projects (additions only) | Domain: `TrackedShipment`, `TrackingScan`, `TrackingStatusRules`, `TrackingNumber`, `TrackingScanId`, `Recipient`. Application: `ShipmentTrackingService`, `ITrackedShipmentRepository`, `ITrackingQueries`. Infrastructure: their EF Core configuration, repository and queries, plus the migration `AddShipmentTracking` |
| [`ApexPost.Api.IntegrationTests`](tests/ApexPost.Api.IntegrationTests) | 278 tests (the 51 that need no host, such as the custom rules and the route constraint, are in [`ApexPost.UnitTests`](tests/ApexPost.UnitTests)):<br>• every endpoint of both versions over HTTP on a disposable SQL Server database;<br>• the error handling in Production and Development;<br>• the validation rules;<br>• the OpenAPI documents and Swagger UI;<br>• the committed contracts;<br>• the generated client and its console consumer;<br>• authentication, roles, the courierId rule, partner API keys, HTTPS redirection and HSTS |

**Run it:**

```powershell
dotnet ef database update --project src/ApexPost.Infrastructure      # adds TrackedShipments, TrackingScans, Intakes and IdempotencyKeys
dotnet user-jwts create --project src/ApexPost.Api --role Admin      # once: creates the token signing key (and a token)
dotnet run --project src/ApexPost.Api --launch-profile http          # http://localhost:5245
# or, over HTTPS (trust the development certificate once: dotnet dev-certs https --trust)
dotnet run --project src/ApexPost.Api --launch-profile https         # https://localhost:7245, and http://localhost:5245 redirects there
```

It reads the same `ConnectionStrings:ApexPostDb` user-secret as the web application. **Every API request needs a bearer token** ([SECURITY.md](SECURITY.md)): use the one `dotnet user-jwts` prints, or get one from the Development-only `POST /dev/token`.

Then send the requests in [`ApexPost.Api.http`](src/ApexPost.Api/ApexPost.Api.http) from Visual Studio or VS Code (REST Client), top to bottom. The first request gets a token for the rest. Each endpoint has one success and at least one failure, for both versions, plus the 401, 403 and partner API key cases. All 83 requests were run against a fresh database and returned the codes in their titles. The partner requests need a partner key, set once in user-secrets and in the environment variable `APEXPOST_PARTNER_API_KEY` ([SECURITY.md](SECURITY.md#partner-api-keys)); without it, the valid-key requests answer 401.

**Endpoints** (`{version}` is `2`, or `1` for the deprecated Part B contract; see [Versions](#api-documentation-openapi-and-swagger-ui-week-4-part-c)):

| Verb | Route | Success |
|---|---|---|
| GET | `/api/v{version}/shipments?page=&pageSize=&status=&city=` | 200 (page size 20 by default, at most 50) |
| GET | `/api/v{version}/shipments/{trackingNumber}` | 200 |
| POST | `/api/v{version}/shipments` | 201 with `Location` |
| PUT | `/api/v{version}/shipments/{trackingNumber}` | 200 |
| PATCH | `/api/v{version}/shipments/{trackingNumber}/status` | 200 |
| DELETE | `/api/v{version}/shipments/{trackingNumber}` | 204, only while Created and not received at a counter |
| POST | `/api/v{version}/shipments/{trackingNumber}/scans` | 200 with `accepted`, `duplicatesSkipped` and `rejected` (with reasons) |
| GET | `/api/v{version}/shipments/{trackingNumber}/scans` | 200, oldest first |
| POST | `/api/v2/intakes`, also `/api/intakes` | 201; v2 only, a parcel received at a counter (Week 10) |
| GET | `/api/v2/partner/shipments/{trackingNumber}` | 200; v2 only, for partners, with an `X-Api-Key` header instead of a token |

A POST or PATCH that is sent twice with the same `Idempotency-Key` changes things once; the second answer is the first one again ([API-NOTES.md](API-NOTES.md#idempotency-key)). In v2, a status change that sends the shipment's `rowVersion` back is a 409 with the stored shipment when someone else has changed it meanwhile ([Row versions](API-NOTES.md#row-versions)).

**Errors and validation:**
- **Every error is ProblemDetails:** 400, 404, 405, 409, 415 and 500.
- **Validation** runs before any action: `[ApiController]` checks the request DTOs and returns a 400 `ValidationProblemDetails`. There are three custom rules: a dialable phone number, a scan time not in the future, and no repeated scan ID in one upload.
- **The global `IExceptionHandler`** maps by exception type only: 400, 404 and 409 for the application's typed errors, and 500 for anything else. A 500 shows its stack trace only in Development ([ADR 0026](docs/adr/0026-api-errors-by-exception-type.md)).

**Why a new tracking model:** the Week 3 `Shipment` is a counter parcel. It has no recipient, status or scans, and a 30 kg limit. Tracked shipments are a new aggregate added by a migration that only creates tables, so the counter application is unchanged ([ADR 0025](docs/adr/0025-tracked-shipments-beside-counter-shipments.md)).

## API documentation: OpenAPI and Swagger UI (Week 4, Part C)

In Development the API describes itself and offers a page for trying it. `dotnet run --project src/ApexPost.Api --launch-profile http` opens that page in the browser.

| URL | What it serves |
|---|---|
| `http://localhost:5245/openapi/v2.json` | The OpenAPI document for v2 |
| `http://localhost:5245/openapi/v1.json` | The OpenAPI document for v1. It is marked deprecated: its description opens with the deprecation and sunset dates, and every operation has `deprecated: true` |
| `http://localhost:5245/swagger` | Swagger UI. Its document dropdown lists "v2" (opened first) and "v1 (deprecated)" |

**The OpenAPI specification, the built-in .NET generator and Swagger UI are three different things:**

- **The OpenAPI specification is a format, not a tool.** It is a vendor-neutral standard for describing an HTTP API in JSON or YAML. A description covers:
  - its paths, verbs and parameters;
  - its request and response schemas;
  - its status codes;
  - who to contact.

  A document written to it (ours is OpenAPI 3.1) is the API's contract. Anyone can read it, and tools can generate a client from it or compare two versions of it without seeing our code.
- **The built-in .NET generator writes our documents.** It is `Microsoft.AspNetCore.OpenApi`, with `AddOpenApi()` and `MapOpenApi()`. At run time it reads the controllers, routes, DTOs and attributes through ASP.NET Core's API explorer. It produces one document per API version, `/openapi/v1.json` and `/openapi/v2.json`. Each document holds the API Explorer group of the same name, and Asp.Versioning names those groups "v1" and "v2" ([`OpenApiRegistration`](src/ApexPost.Api/OpenApi/OpenApiRegistration.cs)). A document transformer, [`ApiDocumentInfoTransformer`](src/ApexPost.Api/OpenApi/ApiDocumentInfoTransformer.cs), adds the title "ApexPost Logistics API", the description, the version and the team's contact (fictional). For v1 it adds the deprecation notice, taken from the same versioning policy as v1's `Deprecation` and `Sunset` headers. The generator produces JSON only; it has no user interface.
- **Swagger UI only displays the documents.** It is a static HTML and JavaScript page that reads OpenAPI documents and renders them as interactive documentation. Its "Try it out" button sends real requests to the API. We install only the viewer package, `Swashbuckle.AspNetCore.SwaggerUI`, and point it at the built-in documents, one dropdown entry per API version. Swashbuckle's own generator (SwaggerGen) is not installed, so there is only one generator; a test checks this.

In short: the specification is the format, the generator writes our API's document in that format, and Swagger UI shows that document to people.

**What the document contains:**

- **Operations:**
  - **Operation IDs:** every action has a stable route name, such as `CreateShipment` or `UploadScans`. The route name becomes the operation's `operationId` and the method name in a generated client, so it is never renamed.
  - **Tags and summaries:** `[Tags("Shipments")]` and `[Tags("Scans")]` group the operations, and `[EndpointSummary]` gives each one a one-line summary.
  - **Response codes:** `[ProducesResponseType]` declares every status an operation can return, each with its body type and a description of when it happens. Errors are `application/problem+json` (`ValidationProblemDetails` for a 400).
  - **201:** a 201 lists its `Location` header.
- **XML comments:** `GenerateDocumentationFile` is on, and a public member without a comment fails the build. The comments on actions and DTOs become the descriptions, and each request field has an `<example>`, so "Try it out" opens with a valid body.
- **The contract, not the C# types:** [`ContractTransformers.cs`](src/ApexPost.Api/OpenApi/ContractTransformers.cs) corrects the places where the C# types would mislead a client:
  - an enum that travels as a name is a named string enum;
  - a v1 response's numeric status lists its numbers;
  - numbers are typed as numbers, not "number or string";
  - a `[Required]` request field is never nullable.

  A test sends every operation the document's own examples on a real database. Each answer must have a documented status, and each success body must have exactly the documented fields.

**Versions.** The version is part of the URL: `/api/v1/shipments` and `/api/v2/shipments`. Both versions call the same `ShipmentTrackingService` and take the same requests; only their response DTOs and mapping differ.

| | v1 (deprecated) | v2 |
|---|---|---|
| Response shape | The Part B contract, unchanged: flat recipient fields | `recipient { name, phone, address, city }`, plus `latestScan { scanType, location, scannedAtUtc }` (null until the first scan) |
| Enums in responses | Numbers (`"status": 2`) | Names (`"status": "InTransit"`) |
| Headers | `api-supported-versions: 2.0`, `api-deprecated-versions: 1.0`. Successful responses also carry `Deprecation` (since 9 November 2026) and `Sunset` (31 May 2027), with `Link` headers to the versioning policy | `api-supported-versions`, `api-deprecated-versions` |

The unversioned Part B URLs (`/api/shipments…`) still answer as v1 until v1's sunset, so Part B clients keep working. A `Location` header always gives the versioned URL.

**Generated C# client.** [`ApexPost.Client`](src/ApexPost.Client) is a typed client for v2. NSwag generates it from the committed contract [`contracts/v2.json`](contracts/v2.json).

| File | Role |
|---|---|
| [`contracts/export-contracts.ps1`](contracts/export-contracts.ps1) | Writes `contracts/v1.json` and `contracts/v2.json` from the running API. Works in Windows PowerShell and `pwsh` |
| [`src/ApexPost.Client/nswag.json`](src/ApexPost.Client/nswag.json) | The exact NSwag settings. The NSwag version is pinned in [`dotnet-tools.json`](dotnet-tools.json) |
| `src/ApexPost.Client/Generated/ApexPostClient.g.cs` | The generated client, committed and never edited by hand |
| `ApexPostClient.Partial.cs` | Hand-written additions in partial classes: `TryGetShipmentAsync`, `IsNotFound`, `IsConflict` |
| `ClientRegistration.cs` | A wrapper: `AddApexPostClient(baseAddress)` registers the client with `AddHttpClient` |

```powershell
./contracts/export-contracts.ps1                  # after an API change: refresh the contracts, review their diff
dotnet tool restore
dotnet nswag run src/ApexPost.Client/nswag.json   # regenerate the client from contracts/v2.json
```

The console consumer [`ApexPost.Client.Consumer`](src/ApexPost.Client.Consumer) registers the client with `AddHttpClient` and then:
1. creates a shipment;
2. fetches it;
3. uploads two scans;
4. fetches it again to see its new status and latest scan;
5. asks for a shipment that does not exist, catching the 404 as the generated `ApexPostApiException<ProblemDetails>`.

Start the API, then run `dotnet run --project src/ApexPost.Client.Consumer` (the address is `ApexPostApi:BaseAddress` in its `appsettings.json`).

**Contract tracking.** [`contracts/v1.json`](contracts/v1.json) and [`contracts/v2.json`](contracts/v2.json) are the published contracts.
- `ContractTests` fails when the API no longer produces exactly these documents, so every contract change, even to a description, arrives as a reviewed diff of those files.
- **[VERSIONING.md](VERSIONING.md)** lists each change between v1 and v2, whether it is breaking and why, and v1's deprecation and sunset plan.
- [ADR 0027](docs/adr/0027-url-segment-api-versioning-with-sunset.md) and [ADR 0028](docs/adr/0028-openapi-contracts-and-generated-client.md) record the decisions.

**Screenshots:** [`docs/screenshots/week4-partC`](docs/screenshots/week4-partC/README.md) has:
- Swagger UI with v1 and v2;
- a 400, a 409, and a 201 with `Location`;
- v1's deprecation headers and one operation's metadata;
- the consumer, the regenerated client and the contract tests.

[`docs/screenshots/week4-partB`](docs/screenshots/week4-partB/README.md) has every other Part B status code: paging and filtering, 404, PUT, PATCH and its 409, both DELETE answers, the idempotent scan upload, the custom rule's 400, and 415.

**Development only.** Outside Development, both URLs return 404. This decides what we publish; it is not security. Hiding the description protects no endpoint, and every endpoint answers the same either way, and access is controlled by tokens and keys ([SECURITY.md](SECURITY.md)). `/health` is left out of the document because it is a probe for the hosting platform, not part of the client contract.

## Courier app (Week 4, Part D)

[`ApexPost.Courier`](src/ApexPost.Courier) is the courier's app, a console program. It is built on the Part A offline store and has four screens: **Login**, **New Scan**, **Pending Scans** and **Sync Status**, plus **Sync Now** and **Out for Delivery**. A scan is saved on the device as Pending before anything is sent, and the live pending count in the header comes from the Part A change listener. Since Week 5, a double tap is caught on the device: the same parcel, scan type and courier within two minutes of an earlier scan keeps the first scan, and the screen says "Already recorded on this device". Without this, a second Delivered scan would come back from the server as Failed (built test-first, [TDD-LOG.md](TDD-LOG.md)). Since Week 5 the app's logic (the typed client, resilience, uploader, automatic sync and session) lives in the class library [`ApexPost.Courier.Core`](src/ApexPost.Courier.Core), which the future MAUI app will reference too. The console app adds only its screens, an in-memory token store and the operating system's network status ([ADR 0032](docs/adr/0032-courier-core-library-for-every-app-head.md)). Pending scans are uploaded to the tracking API, by the courier (**Sync Now**) or by themselves when the network comes back.

Start the API first (see [Tracking API](#tracking-api-week-4-part-b)), then the app:

```powershell
dotnet run --project src/ApexPost.Courier                                           # API at https://localhost:7245, data in %LOCALAPPDATA%\ApexPost\Courier
dotnet run --project src/ApexPost.Courier -- --ApexPostApi:BaseAddress=http://localhost:5245/ --Courier:DataDirectory=.\courier-app-data
```

**Sign-in.** Login asks for the courier ID, then for a token:
- **Enter** gets a one-hour Courier token for that courier from the Development API's `POST /dev/token`, the stand-in for a real sign-in.
- **Pasting** uses a token you already have, for example from `dotnet user-jwts create --project src/ApexPost.Api --role Courier --claim courierId=CR-001`. The app checks it is for this courier, has the Courier role and has not expired, and shows only `*` while you paste.

The header then says `Uploads: on until 18:35 UTC`. The token lives in memory only. If the server answers 401, or the token expires, the token is cleared and the courier is taken back to Login, where Enter keeps the same courier ID; scans stay Pending until then ([SECURITY.md](SECURITY.md#the-courier-apps-token)). Without a server, the courier is signed in offline (`Uploads: off`): scans are recorded and saved as usual, and uploads start after signing in again with a network.

**Sync** ([`Sync/`](src/ApexPost.Courier.Core/Sync)):
- **The real uploader:** `ApiShipmentUploader` replaces Part A's stand-in server. The outbox still sends the Pending scans in batches of 20. The uploader sends each batch to the API, one request per shipment, and marks every scan Synced or Failed from the API's answer:
  - a scan the API stored, now or earlier, is Synced;
  - a scan the API rejected is Failed, with the API's reason;
  - an unknown shipment (404), or a scan named in a 400, is Failed with the API's message, so it does not block the outbox for ever;
  - a 403 or 409 leaves the scans Pending for a later sync;
  - no answer, 401, or a 5xx stops the batch with every scan still Pending.
- **Only the signed-in courier's scans** are sent; another courier's scans wait for that courier.
- **Automatic sync:** `AutoSyncService` uploads Pending scans when the network comes back. `SystemNetworkStatus` watches `NetworkChange`, the console's counterpart of MAUI's `Connectivity.ConnectivityChanged`. It also syncs at start-up, and every minute while online, so the app finds the API again after an outage without the courier pressing anything. It does nothing without a network, a token, or anything Pending. Configure it with `Courier:AutoSync` (`Enabled`, `SettleDelay`, `Interval`).
- **Retention:** after each sync, the scans the server has had for longer than `Courier:Retention:KeepSyncedScansFor` (7 days) are removed from the device. Pending and refused scans stay ([MOBILE-SECURITY.md](MOBILE-SECURITY.md#4-what-the-device-stores-and-for-how-long-masvs-storage-1-masvs-storage-2-masvs-privacy-1)).
- **Live count:** the Part A change listener keeps the pending count in the header current as scans are marked.
- **Out for Delivery:** scans have no such type, and the API takes a Delivered or Failed scan only from `OutForDelivery`. This action sends any Pending scans, then changes the status with `PATCH /api/v2/shipments/{trackingNumber}/status`, so a whole delivery works from the app. Unlike a scan it needs a connection. A Delivered scan recorded without it is refused and marked Failed with the reason; do Out for Delivery and record the scan again.

The app keeps its database in its own folder, not the harness's, because an embedded database belongs to one process at a time. Log lines appear between the menu lines as they happen; set their level with `--Logging:LogLevel:Default=Warning`.

**Talking to the API.** The app calls the v2 API through `ApexApiClient`, a typed client registered with `AddHttpClient<ApexApiClient>()`. `IHttpClientFactory` makes and recycles its `HttpClient`, and the app never creates one itself; a test checks the source for that. `AuthHeaderHandler`, a `DelegatingHandler` in the client's pipeline, adds the courier's token from the token store to every request. The token store keeps it in memory only, never in a file or a log ([SECURITY.md](SECURITY.md#clients)). The request and response bodies are the app's own records, serialised by a source-generated `JsonSerializerContext`, and a test compares them with `contracts/v2.json`.

The API's address is `ApexPostApi:BaseAddress`:

| Where | Address |
|---|---|
| `appsettings.json` (the default) | `https://localhost:7245/`: the API's `https` launch profile on this machine |
| Launch profile "API over HTTP" | `http://localhost:5245/`: the API's `http` profile |
| Anything else | `--ApexPostApi:BaseAddress=<url>`, or the environment variable `ApexPostApi__BaseAddress` |

These play the part of the per-platform addresses a phone app would have. The app refuses to start with a plain `http://` address for any machine but this one, because every request carries the courier's token.

**Weak networks.** Every API call goes through a resilience pipeline:
- **Retries:** up to 3, with exponential backoff and jitter, on network errors, timeouts, 408 and 5xx only, and only for requests that are safe to send twice.
- **Circuit breaker:** after repeated failures it opens, the header shows `Server unavailable – working offline`, and scans keep being saved on the device.
- **Timeouts:** one per attempt and one for the whole call.

Every retry and circuit change is logged. **[RESILIENCE.md](RESILIENCE.md)** gives the values and the reasons for them, including why the scan upload is safe to retry.

**JSON and errors.** All JSON goes through one source-generated `JsonSerializerContext` (`CourierJsonContext`), with the v2 API's conventions: camelCase, names read in any case, enums by name.
- **Robust reading:** unknown fields are skipped, and missing or null ones become empty values, so a newer API does not break the app. A body that cannot be read at all (malformed JSON, a Wi-Fi login page, `null`) becomes an "answer could not be read" error, never a crash.
- **Errors in plain words:** an error response's ProblemDetails or ValidationProblemDetails becomes a message the courier can act on. Validation errors name each refused field (the first three); 401, 403, 404 and 409 show the API's own explanation.
- **No server internals:** a 5xx shows only the reference (`traceId`) to quote, never the server's details.
- **Two error types:** every failure is one of two exceptions with that message: `ApexApiException` (the server answered with an error) or `ApiUnavailableException` (no network, timeout, or open circuit).

**Screenshots and demo video:** [`docs/screenshots/week4-partD`](docs/screenshots/week4-partD/README.md) has:
- the Swagger UI Authorize dialog, 401 and 403, and the partner key (401 and 200);
- the HTTPS redirect;
- a whole courier-app session: login, scans saved while the API is down, retries and the circuit opening, recovery with automatic sync, a delivery, and a 401 back to Login.

Its README is also a step-by-step script for the 3–5 minute video: login, scans in airplane mode, automatic sync, 401 and 403, and the circuit breaker opening and recovering. [docs/screenshots/README.md](docs/screenshots/README.md) maps every Week 4 requirement to its picture.

## Admin panel (Week 6)

[`ApexPost.Admin`](src/ApexPost.Admin) is the back office's admin panel, a Blazor Web App that works through the tracking API with the generated `ApexPost.Client`. Admins sign in with a user name and password, which the API checks at `POST /api/v2/auth/token` ([SECURITY.md](SECURITY.md#admin-sign-in-and-the-admin-panels-session)).

**1. Create an admin account, once per machine.** The script asks for the password twice without showing it, and stores only its PBKDF2 hash in the API's user-secrets:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./scripts/admin/Set-AdminAccount.ps1 -UserName back.office
```

Windows blocks `.ps1` files by default. `-ExecutionPolicy Bypass` allows this one script in this one process only, and leaves the machine's setting as it is. A second account takes `-Index 1`. `-HashOnly` prints the settings instead of storing them, for a server's secret store.

**2. Start the API, then the panel:**

```powershell
dotnet run --project src/ApexPost.Api --launch-profile https       # https://localhost:7245
dotnet run --project src/ApexPost.Admin --launch-profile https     # https://localhost:7249
```

The panel finds the API at `ApexPostApi:BaseAddress` (`https://localhost:7245/` by default). A session lasts one hour, as the token does. After that, the next page goes back to the sign-in page, which says the session has expired. **Screens:** a dashboard with the count of shipments per status; the shipments list with status and city filters, paging and "open by tracking number"; each shipment's details with its scan history; and forms to create, edit and delete a shipment (delete asks first). The status is not set here: it changes as couriers scan the parcel. Every refusal from the API is shown in plain words, with the reference to quote: a form's errors next to their fields, 403 and 404 as pages of their own, 409 with a way to reload or open the shipment, and "Try again" when the API is down. **[ADMIN-PANEL.md](ADMIN-PANEL.md)** has the decisions and their reasons, the structure, each error and what the admin sees, how a session ends, and the tests.

## Branch app (Weeks 7 to 9)

[`ApexPost.Branch`](src/ApexPost.Branch) is a .NET MAUI app for branch staff, for **Android and Windows** from one project. It works through the tracking API with the generated `ApexPost.Client`: sign in, dashboard, shipments with search, filters and paging, shipment details with the scan history, and create, edit and delete. Since Week 9, staff can also:
- find a shipment by scanning its label, and make the label with its QR code and barcode;
- receive a parcel with a photo, its condition and the place;
- scan a whole dispatch bag;
- import shipments from a CSV file;
- find the nearest branch;
- export the day's report.

**[MAUI-DESIGN.md](MAUI-DESIGN.md)** explains how the app is built, and **[WEEK9-DESIGN.md](WEEK9-DESIGN.md)** the Week 9 part. [docs/week7-8](docs/week7-8/README.md) has the screenshots of Weeks 7 and 8, and [docs/week9](docs/week9/README.md) those of Week 9.

**Allowed packages.** The Week 9 assignment allows three packages besides .NET MAUI itself, and the app uses no others:

| Package | Version | For |
|---|---|---|
| `CommunityToolkit.Mvvm` | 8.4.2 | properties and commands of the ViewModels, written by source generators |
| `CommunityToolkit.Maui` | 16.0.0 | converters, `EventToCommandBehavior`, `FileSaver`. Versions 17 and later need .NET 11 |
| `ZXing.Net.Maui.Controls` | 0.10.4 | reading and making QR codes and barcodes |

**1. Set up, once per machine:**

```powershell
dotnet workload install maui-android maui-windows                       # in a terminal run as administrator
dotnet dev-certs https --trust                                          # the Windows app uses HTTPS
dotnet tool restore
dotnet ef database update --project src/ApexPost.Infrastructure         # needs the connection string (section 1 above)
dotnet user-jwts create --project src/ApexPost.Api --role Admin         # creates the API's token signing key, if there is none yet
powershell -NoProfile -ExecutionPolicy Bypass -File ./scripts/admin/Set-AdminAccount.ps1 -UserName back.office
```

The last command creates the account to sign in with; it is the same one as for the admin panel. The Android app also needs the Android SDK and an emulator, which Visual Studio installs with its ".NET Multi-platform App UI development" workload.

**2. Start the API with the profile for the platform:**

| App on | Start the API with | Address the app uses |
|---|---|---|
| Windows | `dotnet run --project src/ApexPost.Api --launch-profile https` | `https://localhost:7245/` |
| Android emulator | `dotnet run --project src/ApexPost.Api --launch-profile http` | `http://10.0.2.2:5245/` |
| Android phone on a USB cable | the same as for the emulator | `http://localhost:5245/`, which step 4 forwards to the PC |

`10.0.2.2` is the PC as the emulator sees it. Neither the emulator nor a phone trusts the PC's development certificate, so they need the `http` profile; the `https` profile redirects every call to HTTPS. Plain HTTP is allowed for these two addresses only, and only in Debug builds. The addresses are in [`ApiAddress.cs`](src/ApexPost.Branch/Services/ApiAddress.cs).

**3. Add the sample shipments, once**, in a second terminal while the API runs:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ./scripts/branch/Add-SampleShipments.ps1                                    # API on the https profile
powershell -NoProfile -ExecutionPolicy Bypass -File ./scripts/branch/Add-SampleShipments.ps1 -ApiBaseUrl http://localhost:5245/  # API on the http profile
```

A new database has no shipments for the app: the Web app's demo seed fills the counter's tables, not the API's. [`Add-SampleShipments.ps1`](scripts/branch/Add-SampleShipments.ps1) adds the 34 fictional shipments of the screenshots, in every status, with their scans. It goes through the API itself, with a token from `POST /dev/token`, which exists only in Development. A tracking number that is already there is skipped, so running it again changes nothing.

**4. Run the app**, in the same terminal:

```powershell
dotnet run --project src/ApexPost.Branch -f net10.0-windows10.0.19041.0        # Windows
dotnet build src/ApexPost.Branch -t:Run -f net10.0-android                     # Android: start the emulator or connect the phone first
```

In Visual Studio, set `ApexPost.Branch` as the start-up project and choose "Windows Machine", the emulator or the phone next to the Run button. The API must already be running.

**On a phone** (Android 7 or later), first turn on USB debugging in its developer options, connect it and accept the PC's key on its screen. Then forward the API's port, each time the phone is connected:

```powershell
adb reverse tcp:5245 tcp:5245        # adb.exe is in the Android SDK's platform-tools folder
```

The phone's own `localhost:5245` then leads through the cable to the API on the PC. Nothing is opened in the PC's firewall. If the app says "Can't reach the server", run the command again.

**5. Camera and location.** The app asks for each permission when a feature first needs it, and says what to do after a refusal.

| | On a phone | On the emulator |
|---|---|---|
| **Camera** | point it at a label: open a shipment in the Windows app, choose Label, and scan it from the screen or on paper | start the emulator with `-camera-back virtualscene`. In its Extended controls (**…**), under Camera, add a picture of a label to the virtual scene. A label can be saved as a picture in the app. Hold Alt to look and walk around the room |
| **Location** | turn it on in the phone's settings; near a window it is faster | in the Extended controls, under Location, choose a point and press "Set location" |
| **Vibration** | after every scan: short when accepted, long when rejected | not felt; the frame's colour shows the same |

```powershell
emulator -avd <name> -camera-back virtualscene        # emulator.exe is in the Android SDK's emulator folder; emulator -list-avds shows the names
```

**6. What works on Windows.** Everything except scanning with the camera and vibration. No feature is missing without a word, and each has another way to do the job:

| Feature | On Windows |
|---|---|
| Scanner, and scanning a dispatch bag | the page says that the camera scanner is not available on this device; the number is typed instead, with the same checks |
| Photo of a parcel | a picture file is chosen instead of taking a photo |
| Location at the counter, branch finder | the Windows location service; if it is off or refused, the intake is saved without a place, and the branches stay in alphabetical order |
| Label, CSV import, day report | the same as on Android |

To try the CSV import, use [`samples/shipments.csv`](samples/shipments.csv) after adding the sample shipments of step 3: 6 of its 15 rows are not valid, and of the 9 that are sent, the API creates 7 and refuses 2.

**7. Without a server.** A phone that cannot reach the API can still try the device features. This builds the app with its own 34 fictional shipments, as a file to install on the phone:

```powershell
dotnet build src/ApexPost.Branch -f net10.0-android -p:SampleData=true -p:EmbedAssembliesIntoApk=true
```

The file is `com.apexpost.branch-Signed.apk` in `src/ApexPost.Branch/bin/Debug/net10.0-android`. Any user name and password sign in, except the password `wrong`, which shows the refusal. The sign-in page and Settings say that this is sample data. New shipments are lost when the app closes; saved intakes stay on the phone.

## Tests

```powershell
dotnet build ApexPost.BackEnd.slnf -c Release -warnaserror       # everything except the .NET MAUI app
dotnet test ApexPost.BackEnd.slnf -c Release --no-build          # all tests
dotnet test tests/ApexPost.UnitTests -c Release --no-build       # unit tests only: seconds, nothing installed
dotnet test tests/ApexPost.Specs -c Release --no-build           # the Gherkin acceptance scenarios (Reqnroll)
```

In Visual Studio, open **Test Explorer** and choose **Run All**; no set-up is needed. The solution groups the test projects by level of the test pyramid: **1 Unit**, **2 Integration** and **3 Specs**, the business scenarios in Gherkin. The strategy behind them is in [TESTING-STRATEGY.md](TESTING-STRATEGY.md).

**What the tests need:**
- **`ApexPost.UnitTests` needs nothing:** no database, no files written, no network.
- **`ApexPost.Admin.Tests` (Week 6) needs nothing either.** It holds the admin panel's unit tests, its components in bUnit, and the panel in memory with the API replaced by an in-memory handler.
- **The courier tests need nothing installed.** In `ApexPost.Courier.Offline.IntegrationTests` and `ApexPost.Courier.IntegrationTests`, each test opens its own Couchbase Lite database in a temporary folder.
- **The Infrastructure, Web and API integration tests need a SQL Server, and find one by themselves:**
  1. `APEXPOST_TEST_SQLSERVER`, if set;
  2. else the local default instance;
  3. else LocalDB, which Visual Studio installs;
  4. else they fail with a message saying what to set.

  Each test run creates its own database (`ApexPostDb_Test_<guid>`, or `ApexPostDb_ApiTest_<guid>` for the API) from the migrations and drops it afterwards. The development database is never used, and a guard refuses any other database name. To choose a server yourself, set a connection string without a database name:

  ```powershell
  $env:APEXPOST_TEST_SQLSERVER = "Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True"
  ```

**Results:** the final Week 5 run had 1323 tests passing, 0 failing, 0 skipped, with a zero-warning build. The run, as printed, is in [docs/week5/TEST-RUN.md](docs/week5/TEST-RUN.md):

| Level | Project | Tests |
|---|---|---|
| Unit | `ApexPost.UnitTests` (Domain 231, Application 168, Infrastructure 55, API 59, courier offline 55, courier core 25, no-network guards 12) | 605 |
| Integration | `ApexPost.Infrastructure.IntegrationTests` (SQL Server) | 90 |
| Integration | `ApexPost.Api.IntegrationTests` (endpoints, OpenAPI, versioning, contracts, generated client, authentication, authorization, partner API keys, HTTPS) | 278 |
| Integration | `ApexPost.Web.IntegrationTests` | 112 |
| Integration | `ApexPost.Courier.Offline.IntegrationTests` (Couchbase Lite) | 90 |
| Integration | `ApexPost.Courier.IntegrationTests` (the courier app's composition) | 125 |
| Acceptance | `ApexPost.Specs` (Reqnroll): registering a shipment at head office (API level); courier scans reaching head office exactly once (from the device to the API); changing a shipment's status (API level, drafted with Copilot and reviewed) | 23 |

**Coverage:** 96.6% of lines and 87.3% of branches of the production code ([summary](docs/week5/coverage-summary.md)). Coverage is read as evidence, not chased as a target: the report found two untested paths in risk areas, which now have tests, and the rest of what is uncovered is explained in [docs/testing.md](docs/testing.md#line-coverage).

**CI:** [`.github/workflows/ci.yml`](.github/workflows/ci.yml) builds with warnings as errors and checks that every model change has a migration. It runs the unit tests before any database exists, then starts a throwaway SQL Server container with a random password and runs each integration project and the acceptance scenarios, on each push and pull request to `master` and on pull requests into the week branches. It keeps the results as TRX files, then reruns the error-handling tests with full JIT optimization. Of the 52 runs on GitHub Actions up to 10 November 2026, 51 passed. The other (the push of `2a3ce1a` to `master`) failed inside GitHub before any job started, and the next push to `master` passed; [docs/testing.md](docs/testing.md#ci-on-github-actions) links them.

## Database artifacts

| What | Where |
|---|---|
| Migrations | [`src/ApexPost.Infrastructure/Persistence/Migrations`](src/ApexPost.Infrastructure/Persistence/Migrations) |
| Idempotent schema script | [`database/ApexPostDb.idempotent.sql`](database/ApexPostDb.idempotent.sql) (`dotnet ef migrations script --idempotent`) |
| Stored procedures (`CREATE OR ALTER`) | [`src/ApexPost.Infrastructure/Persistence/StoredProcedures`](src/ApexPost.Infrastructure/Persistence/StoredProcedures), deployed by the migrations |
| Least-privilege roles | [`database/security/apexpost-app-role.sql`](database/security/apexpost-app-role.sql) (web application); [`database/security/apexpost-api-role.sql`](database/security/apexpost-api-role.sql) (tracking API: the two tracking tables and the audit table only) |
| Reporting queries, atomic T-SQL sale, blocking demo | [`sql/`](sql/) |
| Seeding service | [`src/ApexPost.Infrastructure/Seed/DemoDataSeeder.cs`](src/ApexPost.Infrastructure/Seed/DemoDataSeeder.cs) |
| Performance data set and measurement scripts | [`database/perf/`](database/perf/) |

## Configuration

`appsettings.json` holds non-secret defaults only. The settings live under `ApexPost`:

| Setting | Purpose |
|---|---|
| `DemoSeed:Enabled`, `DemoSeed:Password` | Development seeding (on in `appsettings.Development.json`); the password is a user-secret only |
| `Inventory:LowStockThreshold`, `Inventory:LowStockRecipient` | Low-stock alerts and reports |
| `MoneyOrders:HighValueThreshold`, `FlatFee`, `FeeRate` | Identity-verification threshold and fee |
| `Transactions:TaxRate` | Tax on sales |
| `Courier:*` | Simulated courier lookup: timeout, latency, concurrency |
| `Performance:WarningThresholdMilliseconds` | Slow-action warning |
| `Maintenance`, `RateLimiting` | Maintenance mode; login and integration limits |
| `Security:Integration:AllowedIps`, `Security:PartnerTrackingWidgetOrigin` | IP allowlist (loopback in Development, empty elsewhere); partner CORS origin |
| `DataDirectory` | Local folder for the ASP.NET Core data-protection keys only (ignored by Git) |

In Development, EF Core logs every SQL command (`Microsoft.EntityFrameworkCore.Database.Command`), so you can see that each screen sends one query.

Sample integration request:

```powershell
curl -H "X-Api-Key: <local-integration-key>" "http://localhost:5145/integration/parcel-status?shipmentId=SHP-0001"
```

## Documentation

- [DESIGN.md](DESIGN.md): architecture, layer diagrams, ER diagram, normalisation, data access patterns, user interface, SOLID mapping, all ADRs.
- [OFFLINE-DESIGN.md](OFFLINE-DESIGN.md): the courier offline store: save locally first, conflict handling, one process per database.
- [API-NOTES.md](API-NOTES.md): the tracking API: endpoints and status codes, validation, errors, the idempotent scan upload.
- [SECURITY.md](SECURITY.md): the tracking API's security: JWT bearer authentication and roles, partner API keys, the admin sign-in and the admin panel's session (Week 6), HTTPS and HSTS, OAuth2 flows (Authorization Code with PKCE, Client Credentials), and moving to a real identity provider.
- [RESILIENCE.md](RESILIENCE.md): the courier app's retry, circuit breaker and timeout values and the reasons for them; why the scan upload is safe to retry.
- [TESTING-STRATEGY.md](TESTING-STRATEGY.md): the Week 5 testing strategy: risk map, test pyramid, xUnit choice, the review of every existing test class, mocks versus real databases, what is not tested. The five-minute viva and the roadmap diagram are in [docs/week5/PRESENTATION.md](docs/week5/PRESENTATION.md).
- [QUALITY-REPORT.md](QUALITY-REPORT.md): the Week 6 SonarQube analysis: the baseline before any fix, the quality gate, the fixes, and the numbers after them. How to run SonarQube locally is in [scripts/sonar/README.md](scripts/sonar/README.md), and all Week 6 evidence is indexed in [docs/week6/README.md](docs/week6/README.md).
- [SECURITY-FINDINGS.md](SECURITY-FINDINGS.md): the Week 6 security review (SonarQube, the .NET security analyzers, the NuGet vulnerability scan, gitleaks over the whole history): SQL injection, XSS, insecure storage and secrets, with every finding fixed, a false positive or an accepted risk.
- [OBSERVABILITY.md](OBSERVABILITY.md): Week 6 logging: Serilog in the API and the Web app (levels and sinks in configuration, the enrichers, one event per request with a correlation ID), message-template rules, and what is never logged, with the masking and the tests that prove it. Telemetry (S6): OpenTelemetry traces, metrics and logs over OTLP to the Aspire Dashboard, one trace from the courier app through the API to SQL Server, the custom `UploadScans` span and `apexpost.scans.uploaded` metric, and what is never exported.
- [DEBUGGING-LOG.md](DEBUGGING-LOG.md): three Week 6 investigations, each from symptom to regression test: a conditional breakpoint and tracepoint (an `int` overflow into a negative SQL `OFFSET`), Visual Studio's Diagnostic Tools (every admin page read the API twice), and a memory dump analysed with `dotnet-dump` (a leak reproduced on purpose).
- [MOBILE-SECURITY.md](MOBILE-SECURITY.md): the courier client's security against OWASP MASVS v2: where the token lives, what the device stores and for how long, transport, device logs, and the risks accepted.
- [ADMIN-PANEL.md](ADMIN-PANEL.md): the Week 6 Blazor admin panel: decisions, structure, screens, how each API error is shown, what happens when the session ends, and its tests.
- [MAUI-DESIGN.md](MAUI-DESIGN.md): the Branch App of Weeks 7 to 9 for Android and Windows: project structure, handlers, XAML, layouts, MVVM, navigation, the API endpoints per screen, each error, and what the API does not support. The screenshots are indexed in [docs/week7-8/README.md](docs/week7-8/README.md).
- [DECISIONS.md](DECISIONS.md): the Week 9 decisions D1 to D8, each with its options, measurements, choice and trade-off.
- [WEEK9-DESIGN.md](WEEK9-DESIGN.md): the Week 9 Branch Operations Toolkit: the route table, passing objects between ViewModels, the move to the Community Toolkit, converters and behaviors, each use case with its permissions and what it does on Windows, the themes, and what the API does not support. The screenshots are indexed in [docs/week9/README.md](docs/week9/README.md).
- [WEEK10-DESIGN.md](WEEK10-DESIGN.md): Week 10: the secure storage of the Branch App, what happens when it fails, the Android backup rules, and the OWASP M1, M9 and M10 table
- [VERSIONING.md](VERSIONING.md): the tracking API's versions: every change from v1 to v2, breaking or not and why, v1's deprecation and sunset plan, how to change the contract. The contracts are in [contracts/](contracts).
- [PERFORMANCE.md](PERFORMANCE.md): execution plans, before/after measurements, index trade-offs, generated SQL.
- [sql/README.md](sql/README.md): reporting queries, the atomic T-SQL sale, the blocking demo, deadlock avoidance.
- [docs/security.md](docs/security.md), [docs/testing.md](docs/testing.md), [docs/business-rules.md](docs/business-rules.md), [docs/architecture/README.md](docs/architecture/README.md).
- [AUDIT-SAMPLE.json](AUDIT-SAMPLE.json): the shape of the three audit tables (requests, data changes, security events).
- [docs/screenshots/README.md](docs/screenshots/README.md): the Week 4 screenshots, one or more per requirement.

## AI usage (Week 6)

Week 6 was done with **Claude Code**, Anthropic's AI coding assistant, working in this repository on the developer's machine. The student decided and Claude Code carried out, as follows.

**What the student did:**
- chose between the options for each decision (D1 to D7 in the Week 6 plan) and approved the plan for each step before it started;
- reviewed every change before committing it;
- made every commit, push, pull request and merge. Claude Code never committed;
- created the SonarQube project, token and first quality gate in its web UI, and set up their own admin account;
- took the two screenshots of the final SonarQube run (`sonar-dashboard-final.png`, `sonar-quality-gate-final.png`).

**What Claude Code did, step by step:**

| Step | What Claude Code did |
|---|---|
| S1 to S3, quality and SAST | Wrote the SonarQube scripts (set-up, gate, profile, false positives, export) and ran the analyses and exports. Turned on the .NET security analyzers and ran the NuGet vulnerability scan and gitleaks. Made the fixes and refactorings with their tests. Wrote QUALITY-REPORT.md and SECURITY-FINDINGS.md |
| S4, labelled demo | Wrote the vulnerable demo, its fix, the Semgrep rules and the demo tests on `week6-vuln-demo` |
| S5 and S6, logging and telemetry | Wrote the Serilog and OpenTelemetry code, the masking and its tests, and OBSERVABILITY.md. Ran the live telemetry check and took the `obs-*` screenshots |
| S7 to S9, admin panel | Wrote the Blazor admin panel, its bUnit and host tests and ADMIN-PANEL.md. Ran the live checks in headless Edge and took the `admin-*` screenshots |
| S10, Burp Suite | Wrote the test matrix and the script that sent the requests through Burp's proxy. Ran both runs, took the `burp-*` screenshots and made the header fixes with their tests |
| S11, debugging | Ran the three investigations: it drove its own Visual Studio instance through Visual Studio's automation interface, and ran `dotnet-dump`. Took the `dbg*` screenshots, made the fixes and wrote DEBUGGING-LOG.md |
| S12, mobile security | Reviewed the courier client, made the two fixes with their tests and wrote MOBILE-SECURITY.md |
| S13, final | Ran the final SonarQube analysis. It failed the gate with 10 new issues in the Week 6 code; Claude Code fixed them (SF-26 among them) with their tests, fixed a test that could count another test's span, and re-ran the analysis until the gate passed. Wrote the final reports, TEST-RUN.md and the viva notes |

**How the work was checked.**
- Every fix has a test that fails without it.
- Each step ended with the full build (warnings as errors) and every test suite.
- Each deliverable records which tool produced each piece of evidence.

## AI usage (Weeks 7 and 8)

The Branch App was made with **Claude Code**, Anthropic's AI coding assistant, working in this repository on the developer's machine. The student decided and Claude Code carried out, as follows.

**What the student did:**
- set the goals: both platforms, the best look on each, the required deliverables before any extras, and work in separate steps;
- reviewed the result of every step before the next one started, and made every commit, push, pull request and merge. Claude Code never committed.

**What the student changed.** These are the student's own findings and decisions, and what each one changed in the work:

| The student's finding or decision | What changed |
|---|---|
| Stopped the emulator set-up at the start: the deliverables come first, the screenshots after | The screens were built first; the screenshots became steps S9 and S10 at the end |
| Found that the first start page led nowhere: no sign-in and no way to the other screens | S4 replaced it with the sign-in page, which opens the Shell after signing in |
| Asked whether the Blazor admin panel was being replaced, and decided that it stays | The Branch App became a separate app for branch staff; the admin panel is unchanged |
| Deferred sign-in for couriers and the scan upload until confirmed | The app signs in admin accounts only, and MAUI-DESIGN.md section 11 records the limit |
| Changed the screenshot scope: first Windows with one Android dashboard, then every Android screen as a step of its own | S10 added the Android screenshots of every screen and error case |
| Before merging, asked for a review of the whole work, and noticed that a sign-in password looked like a GUID | It was the generated password of the throwaway screenshot account, typed into the sign-in page by the screenshot script. The app makes no passwords, and that account and its password never reached the repository |
| Asked for an evaluation against the brief, and then against the trainer's remarks on Weeks 2 to 6 | S11 to S15: the 409 screenshots, the design notes, the page-change guard and the remembered theme, the sample data for a fresh clone, and the run evidence |
| Accepted the second Picker only as a helper for the City field, so the app keeps the API as the judge of the city, and kept the published Git history as it is rather than rewriting it | S16 added the Branch picker; the long first lines of the early commit messages stay |

**What Claude Code did, step by step:**

| Step | What Claude Code did |
|---|---|
| S1 to S8, the app | Wrote the plan and the code of `src/ApexPost.Branch`: the project and its CI job, themes and controls, the MVVM classes, the screens and their navigation, the data service over the API, the handler customisations and the fixes for each platform |
| S7 and S8, live checks | Ran the app on Windows and on the Android emulator against the API, caused each error response, and fixed what it found |
| S9, documents | Took the Windows screenshots with a script against a test database, and wrote MAUI-DESIGN.md and these README sections |
| S10, Android evidence | Ran the app on the Android emulator with the command in this README, went through every screen and error case in both themes and in landscape, and took the Android screenshots |
| S11, conflict evidence | After a review against the brief, took the 409 refusals for editing a Delivered shipment and deleting one in transit, on both platforms in both themes, and added them to the index |
| S12, design notes | Added to MAUI-DESIGN.md what the code-behind of each page does, why App and AppShell create the pages, and two more things the API does not support |
| S13, robustness | Guarded every command that only changes the page, so an error there shows a message instead of closing the app, and made the app remember the chosen theme. Checked live on Windows and Android that the theme is kept after a restart and that every page change still works |
| S14, sample data | After a review against the earlier weeks' remarks, wrote `scripts/branch/Add-SampleShipments.ps1`, so a fresh clone has shipments and scans to show, and tested it from an empty database |
| S15, run evidence | Ran the back end, all tests and both app builds as CI does, and recorded the output in [docs/week7-8/TEST-RUN.md](docs/week7-8/TEST-RUN.md). One courier test failed once in the first run and passed in every run after it; TEST-RUN.md says so, and no test was changed. Also wrote this section's list of the student's changes |
| S16, branch picker | After the evaluation found that the form had one Picker where the brief names two (status and branch), added a Branch picker beside City. The API has no branch, so the branch cities are kept in one place in the app, and picking one only fills in City. Took the form screenshots again on both platforms and in both themes, with a new one of the open branch list, and updated MAUI-DESIGN.md |
| S17, trainer's remarks | The Weeks 7 and 8 evaluation missed a "today" card. The API has no created date, so the first dashboard card now counts the Created shipments awaiting pickup, and MAUI-DESIGN.md says what a real "today" would need. The details page now swaps its two views with a DataTrigger in XAML instead of code-behind. Took the dashboard screenshots again on both platforms and in both themes |

**How the work was checked.**
- Each step ended with a build for both platforms without warnings. CI builds both too.
- Every screen and each error case was run against the live API; the screenshots are in [docs/week7-8](docs/week7-8/README.md).
- The app has no automated tests, because the assignment leaves them out.

## AI usage (Week 9)

The Branch Operations Toolkit was made with **Claude Code**, Anthropic's AI coding assistant, working in this repository on the developer's machine. The student decided and Claude Code carried out, as follows.

**I prepared this DECISIONS.md file from scratch based on my implementation, testing, and observations. I personally tested D1, D2, D3, D4, and D7 on my Android phone and captured the screenshots. I also tested the application on the Android emulator and Windows platform. I selected the barcode scanning library and decided how data should be passed to the edit page. For the remaining decisions, I evaluated the available options and selected suitable values based on the test results and application requirements. I have kept configurable values, such as photo size and dispatch bag capacity, in one place so they can be easily changed whenever required.

**What the student did:**
- gave the order of the work, one step at a time, and started each step only after merging the one before;
- tested the app on their own Android phone: scanning, photos, location, refused permissions and the dispatch bag;
- made every commit, push, pull request and merge. Claude Code never committed.

**What the student changed or decided:**

| The student's finding or decision | What changed |
|---|---|
| Chose ZXing as the barcode library | The scanner and the label are built on `ZXing.Net.Maui.Controls` |
| Decided to keep the edit page as it was, with the whole shipment passed to it | The details page gets a tracking number and reads the shipment from the API; the edit page gets the `Shipment` object |
| Pointed out that the work runs in a virtual machine, without a phone | The device features were tested on the Android emulator, and what needs a real phone is listed as open |
| Asked for the project's own test codes, so that the work need not wait for the trainer's code | The scanner was tested with labels of the sample shipments. They are test data and do not stand for the trainer's personal code |
| Found that the build and test run failed on a pull request | A test of the back end that failed at random was corrected (commit `5dfc9f0`) |
| Asked for one list of everything that is not covered yet, to be finished together at the end | Every step added its open points to that list |

**What Claude Code did, step by step:**

| Step | What Claude Code did |
|---|---|
| S1, bindings | Wrote the plan. Added the allowed packages, compiled every binding and made a binding mistake fail the build |
| S2, MVVM | Moved the ViewModels to `CommunityToolkit.Mvvm` and deleted the hand-written classes |
| S3, routes | Replaced the constructor passing by Shell routes with parameters, and added Scan to the bottom bar |
| S4, themes | Added the System theme, the two behaviors, the Toolkit's converters and a handler customisation |
| S5, scanner and label | Wrote the scanner page, the label and the camera permission with its refusals |
| S6, intake | Wrote the counter intake with photo, condition, notes and location, and its storage on the device |
| S7, dispatch bag | Wrote continuous scanning, the bag, its limit and its summary |
| S8, CSV import | Wrote the preview, the import with progress and Cancel, and the sample file |
| S9, branches and report | Wrote the branch finder with 10 fictional branches, the day report and its CSV export |
| S10, check of the brief | Compared every line of the brief with the running app on both platforms, and added a missing text for an empty bag summary |
| S11, documents | Wrote WEEK9-DESIGN.md and these README sections, and added the address with which a phone reaches the API |
| S12, screenshots | Ran every use case on the Android emulator and the replacements on Windows, in both themes, took the screenshots and wrote their index, [docs/week9](docs/week9/README.md) |
| S13, recording | Recorded the whole flow on the emulator with a script and cut out the waiting, and scanned a label from the Windows app. Measured D1 to D8 on the emulator and Windows, and wrote the first draft of DECISIONS.md |
| S13, sample data | Added the `SampleData` build switch, because the student's phone could not reach the API in the virtual machine |
| S13, phone results | Named the student's phone screenshots, covered private details in them, and put their numbers into DECISIONS.md |
| S14, final check | Ran the Release build with warnings as errors, all 1685 back-end tests (0 failed, 0 skipped), the migration check and clean builds of the app for Windows and Android |

**How the work was checked.**
- Each step ended with a build for both platforms without warnings. CI builds both too.
- Every use case was run on Windows and on the Android emulator against the live API, including the refused permissions on Android. The emulator's camera shows a virtual room, and its location is set by hand, so these runs say nothing about the speed or accuracy of a real phone.
- The student ran the app on an Android phone, with the sample data and without the API. The screenshots are in [docs/week9/phone](docs/week9/README.md#on-the-students-phone).
- The app has no automated tests of its own.

## Known limitations

- **Simulated services.** Notifications are log entries; identity verification and courier tracking are simulated. There is no payment processing, MFA, account lockout or password rotation.
- **Request and security audit are best-effort.** Such an audit write failure is logged and never undoes a committed sale (ADR 0011). Data-change history is written in the same transaction as the change, so it is never lost for a committed change (ADR 0024).
- **Audit history is never pruned.** Nothing deletes audit rows; retention is a deployment decision.
- **IP allowlist and proxies.** The allowlist uses the direct connection address. Behind a reverse proxy, configure trusted forwarded headers first.
- **The tracking API's tokens are development tokens.** Every request needs a valid JWT bearer token with the right role, but the tokens come from `dotnet user-jwts` or `/dev/token`, not from a real identity provider ([SECURITY.md](SECURITY.md#using-a-real-identity-provider)). Run it only locally.
- **The partner route uses API keys.** They are hashed, compared in constant time and never logged, but they are long-lived shared secrets; OAuth2 Client Credentials would replace them ([SECURITY.md](SECURITY.md#why-api-keys-are-weaker-than-oauth2-tokens)).
- **The courier app is a console program, not a MAUI app.** Its token lives in memory only, so the courier signs in again after restarting it. Network changes come from the operating system rather than MAUI's `Connectivity` ([ADR 0029](docs/adr/0029-courier-app-as-console-program.md)).
- **Branch staff cannot change a shipment's status.** The API allows that to couriers only, and its sign-in endpoint issues only admin tokens. The Branch App sends the change and shows the API's refusal (403) ([MAUI-DESIGN.md](MAUI-DESIGN.md#11-what-the-app-cannot-do-because-the-api-does-not-support-it)).
- **The Branch App has development addresses only.** It reaches the API on the same PC, from Windows, from the Android emulator, or from a phone on a USB cable. Any other use needs an API address with HTTPS and a trusted certificate.
- **Intakes and dispatch bags stay in the Branch App.** The API has no endpoint for them. An intake and its photo are kept on the device that received the parcel, the day report covers that device only, and an open bag is lost when the app closes ([WEEK9-DESIGN.md](WEEK9-DESIGN.md#7-what-the-api-does-not-support)).
- **v1 of the tracking API is deprecated.** It answers until 31 May 2027, and so do the unversioned Part B URLs (`/api/shipments…`), which are an alias of v1. New clients should use `/api/v2`.
- **Counter and tracked shipments are not linked.** A parcel accepted at the counter does not get a tracking number automatically ([ADR 0025](docs/adr/0025-tracked-shipments-beside-counter-shipments.md)).
