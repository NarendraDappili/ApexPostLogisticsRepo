# Observability

How ApexPost.Api and ApexPost.Web record what they do, and what they never record. This document covers Week 6, A5:

- **Structured logging with Serilog**, done in step S5, is described below.
- **Telemetry and distributed tracing with OpenTelemetry**, done in step S6, is section 7. It also covers the courier console app.

Both apps share one library, [src/ApexPost.Observability](src/ApexPost.Observability). The logging and telemetry setup is written once, and both apps mask in exactly the same way.

## 1. The logging pipeline

Every `ILogger<T>` in the two apps writes through Serilog: the framework's, EF Core's and our own. The default Microsoft providers are removed (`ClearProviders`), so no event reaches a sink without going through this pipeline:

```
ILogger<T> / Serilog ILogger
  └─ front logger: minimum levels from Serilog:MinimumLevel
       ├─ enrichers: LogContext (CorrelationId, StaffId / CourierId, Role), MachineName, EnvironmentName, Application
       ├─ SensitiveDataDestructuringPolicy   masks sensitive properties of an object logged with {@...}
       ├─ SensitiveDataMaskingEnricher       masks every property by name and by value (runs last)
       └─ SensitiveExceptionSink             masks the exception's text
            └─ sinks logger: the sinks from the Serilog section
                 ├─ Console        human-readable, one line per event
                 ├─ File           CLEF (compact JSON), one file a day
                 ├─ OpenTelemetry  OTLP to the Aspire Dashboard, only when Telemetry:OtlpEndpoint is set (section 7)
                 └─ (tests only)   a capturing sink, registered as ILogEventSink in DI
```

There are two loggers because an exception can't be changed in place. Serilog's enrichers can rewrite properties but not `LogEvent.Exception`, and every sink writes `exception.ToString()` as it is. The front logger's only sink, [SensitiveExceptionSink](src/ApexPost.Observability/Logging/SensitiveExceptionSink.cs), passes each event on to the sinks logger. When the exception's text holds something to mask, the exception is first replaced by a `MaskedException`, whose text is the original's after masking: type, message, inner exceptions and stack trace.

Wiring, in each app's `Program.cs`:

| Call | API | Web |
|---|---|---|
| `builder.AddApexPostLogging(...)` | `"ApexPost.Api"`, user ID claim `courierId` → property `CourierId` | `"ApexPost.Web"`, claim `apexpost.staff_id` → property `StaffId` |
| `app.UseApexPostRequestLogging()` | First in the pipeline, before the exception handler | First in the pipeline |
| `app.UseApexPostLogUser()` | Between `UseAuthentication` and `UseAuthorization` | After `UseAuthentication` |

## 2. Configuration

Levels and sinks are configuration, in the `Serilog` section of each app's `appsettings*.json`. They can be changed per environment, or with environment variables such as `Serilog__MinimumLevel__Default=Debug`, without touching code. The enrichers and the masking are code, so no configuration can switch them off.

**Levels**

| Source | Production (`appsettings.json`) | Development (`appsettings.Development.json`) |
|---|---|---|
| Default (our code) | Information | Debug |
| `Microsoft.AspNetCore` | Warning | Warning |
| `Microsoft.EntityFrameworkCore` | Warning | Warning |
| `Microsoft.EntityFrameworkCore.Database.Command` (the SQL sent) | Warning | Information |
| `Microsoft.Hosting.Lifetime` (start and stop) | Information | Information |
| `System.Net.Http.HttpClient` | Warning | Warning |

In Development the SQL commands are logged with their parameters shown as `'?'`: EF Core's `EnableSensitiveDataLogging` is never turned on.

**Sinks (two in each app, three when telemetry is exported)**

| Sink | Format | Where | Rotation |
|---|---|---|---|
| Console | `[HH:mm:ss LVL] SourceContext: message {all properties as JSON} trace=<trace ID>` | stdout | – |
| File | [CLEF](https://clef-json.org/): one JSON object per line, with `@t`, `@mt`, `@l`, `@x` and every property | `logs/apexpost-api-yyyyMMdd.json`, `logs/apexpost-web-yyyyMMdd.json`, relative to the working directory | A new file each day and at 10 MB; 14 files kept |
| OpenTelemetry | OTLP log records with the trace and span IDs | `Telemetry:OtlpEndpoint` (section 7.2); left out when it is empty | – |

`logs/` is in `.gitignore`. A real log file is never committed; the sample in section 6 was checked by hand.

## 3. What every event carries

| Property | From | Example |
|---|---|---|
| `Application` | `AddApexPostLogging` | `ApexPost.Api` |
| `EnvironmentName` | The host environment | `Development` |
| `MachineName` | `Serilog.Enrichers.Environment` | `APEX-DEV-01` |
| `SourceContext` | The logger's category | `ApexPost.Api.Security.PartnerApiKeyFilter` |
| `CorrelationId` | [CorrelationIdMiddleware](src/ApexPost.Observability/Logging/CorrelationIdMiddleware.cs), on every event written during a request | `corr-7f3a` or a 32-character trace ID |
| `RequestId`, `RequestPath` | ASP.NET Core, during a request | `0HNH8...:00000002` |
| `TraceId`, `SpanId` | Serilog, from the current span (`@tr` and `@sp` in CLEF) | `4bf92f3577b34da6a3ce929d0e0e4736` |
| `CourierId` (API) or `StaffId` (Web) | [LogUserMiddleware](src/ApexPost.Observability/Logging/LogUserProperties.cs), once the caller is signed in | `CR-1042`, `STF-CLERK-01` |
| `Role` | The same middleware: the caller's roles, sorted and comma-separated | `Admin,Courier` |

**The user is an ID, never a name.** The token's `sub` claim holds the user's name, and the Web cookie holds the staff member's name (`ClaimTypes.Name`); neither is read into a log property. An anonymous request has no user properties at all.

**The correlation ID** follows these rules, in order:

1. An `X-Correlation-Id` request header that is 64 characters or fewer, made only of letters, digits, `-` and `_`, is kept, so a caller can follow its own ID through our logs.
2. Otherwise the current trace ID is used: the caller's, when it sent a W3C `traceparent`. The same ID then finds the request in the traces (section 7.4).
3. Otherwise a new GUID is used.

The ID is echoed in the `X-Correlation-Id` response header. A header that breaks the rules is neither logged nor echoed, because it would let a caller write markup or line breaks into the logs.

**One event per request** comes from `UseSerilogRequestLogging`:

```
HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms
```

It carries all the properties above. Its level is Error when the request threw or returned 5xx, Verbose for `/health` (so probes don't fill the log), and Information otherwise. `RequestPath` has no query string. This one event replaces the Web app's old `RequestLoggingMiddleware` and the framework's several Information events per request (`Microsoft.AspNetCore` is at Warning).

## 4. Conventions

- **Message templates only.** The message is a constant with named properties: `logger.LogInformation("Shipment {TrackingNumber} created", number)`. Never write `$"Shipment {number} created"` or `"..." + number`. An interpolated message loses the property, so the value can't be searched or indexed. Worse, the masking can no longer tell a name from a secret. This is enforced in two places:
  - **The build:** CA2254 ("template should be a static expression") is an error in [.editorconfig](.editorconfig), so the `-warnaserror` CI build fails. It was checked with a deliberately interpolated `LogInformation`, which gave `error CA2254` and was then removed.
  - **A test:** CA2254 doesn't know Serilog's own `ILogger`. [LogMessageTemplateTests](tests/ApexPost.UnitTests/Observability/LogMessageTemplateTests.cs) scans every `.cs` file under `src/` for a log call of either library whose message is an interpolated string, and also checks that the `.editorconfig` rule is still there.
- **PascalCase property names** that say what the value is: `{TrackingNumber}`, `{CourierId}`, `{StatusCode}`. The masking decides by name, so a password logged as `{Value}` would not be recognised. Name it `{Password}`, or better, don't log it.
- **`{@Object}` only for small, known types.** Destructuring logs every public property. The destructuring policy masks sensitive ones without even reading them, but a request body or an entity doesn't belong in a log.
- **Levels:**
  - Debug: developer detail.
  - Information: a business event, such as a shipment created or a sync run.
  - Warning: something refused or retried that the caller can recover from, such as a partner key refused or a retry.
  - Error: a failure that needs a person.
  - Fatal is not used.
- **Exceptions go in the exception argument:** `logger.LogError(exception, "...")`, never `{Message}` with `exception.Message` in it. The exception's text is masked as a whole.

## 5. What is never logged

| Never logged | How it is kept out | Proved by |
|---|---|---|
| Passwords (sign-in, staff admin), password hashes | A property whose name contains `password`, `passwd` or `secret` is replaced by `***` | Unit: `A_secret_passed_as_a_message_property_is_masked...`, `The_policy_never_reads_a_sensitive_property`. Web: `No_password_token_cookie_or_staff_detail_is_written_to_any_sink` (a wrong and a right password, a new staff member's password) |
| JWTs and bearer tokens | Names containing `token` or `authorization` are masked. Any value with the shape of a JWT (`eyJ….….…`) or `Bearer x`, inside any text, is masked | Unit: `Tokens_inside_free_text_are_masked_wherever_they_appear`. API: `No_token_api_key_or_recipient_detail_is_written_to_any_sink` (the caller's bearer token, whole and its first 20 characters) |
| Partner API keys | Names containing `apikey` (`X-Api-Key`, `ApiKey`) are masked. The partner filter logs the partner's name and the outcome, never the key | Unit: `Header_and_form_collections_are_masked_by_key`, `Properties_pushed_on_the_log_context_are_masked_too`. API: the same test as above (`X-Api-Key` on the partner route), and `PartnerApiKeyTests.Refused_requests_are_logged_without_the_key` |
| Cookies, antiforgery tokens, connection strings, signing keys | Names containing `cookie`, `token`, `connectionstring`, `signingkey`, `privatekey` | Web: the authentication cookie and the antiforgery token are not in any event |
| Recipient and sender names, addresses, phone numbers, emails, document numbers, date of birth | These names are masked whole (`RecipientName`, `RecipientAddress`, `Email`, `Phone`...), at any depth of a logged object. An email in any text keeps only its domain (`***@example.test`) | Unit: `A_destructured_object_has_its_sensitive_properties_masked_at_any_depth`, `An_email_address_keeps_only_its_domain`. API: creating a shipment for "Ama Mensah, 12 Harbour Road, +44 20 7946 0000" (valid, and once invalid) leaves none of it in any event |
| Data that a database error quotes | `MaskText` masks the value after "The duplicate key value is", "Truncated value:" and "converting the … value". The exception's text is masked before any sink writes it (section 1) | Unit: `Data_that_a_SQL_Server_error_quotes_is_masked` (4 cases), `An_exception_whose_text_holds_personal_data_is_written_masked...`. Web: the same test creates a staff member twice with one email; EF Core's error is written as a `MaskedException` with `The duplicate key value is ***` |
| Staff and courier names | The user is logged by ID and role only (section 3); the token's `sub` and the staff display name are never read into a property | API: `Each_request_is_one_event...` (no `sub` property). Web: the signed-in admin's name "Test Administrator" is not in any event |
| Query strings | `RequestPath` is the path only | – |

**What is logged on purpose.** Tracking numbers, courier and staff IDs, roles, partner names, status codes and timings are needed to support the service. None of them identifies a member of the public. The client IP address on security events is personal data and is kept on purpose: see [SECURITY-FINDINGS.md](SECURITY-FINDINGS.md) SF-14 (accepted risk).

**How the tests see what is written.** The integration tests register a capturing `ILogEventSink` in the host's services. It sits behind the masking, next to the console and the file, so it receives exactly what they write. Each "nothing sensitive" test first checks that the requests it made were logged, so it can't pass on an empty log. It then searches every event: the rendered message, every property at any depth, and the exception's full text.

**Found while doing this.** A test run's own log files showed `admin@example.test` in eight EF Core error events. SQL Server's unique-index error quotes the duplicate value, and the exception's text bypassed every property-level control. This had been true before Serilog too: the old console logger wrote the same exception. It is recorded as [SECURITY-FINDINGS.md](SECURITY-FINDINGS.md) SF-16 and was fixed by `SensitiveExceptionSink` and the SQL Server patterns in `MaskText`. A rerun's files contain none of the test suite's passwords, tokens, keys, names, addresses or emails.

## 6. Log sample

[docs/week6/observability/](docs/week6/observability) holds a CLEF sample from each app. Both apps were run locally in Development (`dotnet run`) against a throwaway database, `ApexPostDb_LogSample`, which was dropped afterwards. Each app got a fixed set of requests carrying fictional data. Each file was then searched for every value sent: the token, passwords, the antiforgery token, the cookies, and the recipient's and staff member's names, address, phone and email. None of them is in either file. The only change to the files is the machine name, replaced by `APEX-DEV-01`.

| File | Requests | What to look for |
|---|---|---|
| [log-sample-api.json](docs/week6/observability/log-sample-api.json) (31 events, the whole file) | A `/dev/token` for "Kofi Boateng", then with that token: create a shipment for "Ama Mensah, 12 Harbour Road", the same again (409), an invalid one (400), read it, and list without a correlation header. Then the partner route with a wrong key (401), no token (401), a `<script>` correlation header, and `/health` | `CorrelationId` `sample-corr-0001`…`0006` on every event of a request, the trace ID otherwise, and never the `<script>` value. `CourierId` `CR-1042` and `Role` `Admin,Courier` on the request events. No name, token or key anywhere. SQL parameters show as `'?'`. The data-change audit names the columns, never the values |
| [log-sample-web.json](docs/week6/observability/log-sample-web.json) (the 31 events of the requests with a `sample-web-…` correlation ID) | An anonymous request to a protected page (302), a sign-in as `STF-ADMIN-01` with a wrong password and then the right one, the staff list, and creating a staff member with an email already in use (409) | `StaffId` `STF-ADMIN-01` and `Role` `Administrator` once signed in, and no name. EF Core's error with `The duplicate key value is ***` in both `@x` and `error`. The security audit events with `RemoteIpAddress` `::1` (SF-14) |

Two problems were found by reading these files and were fixed before they were committed:

- **Over-masking.** Kestrel's `Now listening on: {address}` was written as `***`, because a bare `address` counted as personal data. A person's address is always logged under a name that says whose it is (`RecipientAddress`), so the bare name was taken off the list. Test: `Identifiers_and_request_facts_are_not_sensitive("address")`.
- **Two correlation IDs.** The API's data-change audit used the trace ID even when the caller had sent `X-Correlation-Id`, so the audit row and the request's log events didn't match. The API now uses the request's correlation ID, as the Web app already did. Tests: `ApiCorrelationContextTests.Uses_the_correlation_id_the_request_is_logged_with`, and the audit check in the API `StructuredLoggingTests`.

[test-run-log-scan.md](docs/week6/observability/test-run-log-scan.md) applies the same search to the files a whole test run writes: once before SF-16 was fixed and once after.

A screenshot of a structured log line is in [obs-log-line.png](docs/week6/screenshots/obs-log-line.png): the request event for one courier scan upload, which section 7.6 follows into the dashboard.

## 7. Telemetry and tracing

OpenTelemetry 1.21 runs in three places:

- the API, `ApexPost.Api`;
- the Web app, `ApexPost.Web`;
- the courier console app, `ApexPost.Courier`.

Each one records traces and metrics. The masked Serilog events of the API and the Web app go to the same OTLP endpoint. For local work that endpoint is the .NET Aspire Dashboard in Docker (decision D2). There, one trace ID links the courier's upload, the API's request, the SQL it ran and the log events it wrote.

The instrumentation is always on, so every request has a trace ID and the tests can inspect the spans. Telemetry is **exported only when an endpoint is configured**. Without one, nothing leaves the process.

### 7.1 Running it locally

```
docker compose -f tools/observability/docker-compose.yml up -d    # the Aspire Dashboard
docker logs apexpost-aspire-dashboard                              # the login link, with its browser token
dotnet run --project src/ApexPost.Api --launch-profile https-telemetry
dotnet run --project src/ApexPost.Web --launch-profile https-telemetry
dotnet run --project src/ApexPost.Courier -- --Telemetry:OtlpEndpoint=http://localhost:4317
docker compose -f tools/observability/docker-compose.yml down     # stop; the dashboard keeps nothing
```

[tools/observability/docker-compose.yml](tools/observability/docker-compose.yml) runs `mcr.microsoft.com/dotnet/aspire-dashboard:13.6`:

- **The UI** is at http://localhost:18888. It asks for the browser token shown in the container log.
- **OTLP over gRPC** is on host port 4317, and **OTLP over HTTP** on 4318.
- **OTLP needs no key**, because every port is bound to 127.0.0.1 and only this machine can reach it.
- **The data is held in memory only.** Nothing survives `down`.

The `https-telemetry` launch profile in each app is the `https` profile plus `Telemetry__OtlpEndpoint=http://localhost:4317`. The ordinary profiles export nothing.

### 7.2 Configuration

| Setting | Where | Effect |
|---|---|---|
| `Telemetry:OtlpEndpoint` | `appsettings.json` (empty), the environment variable `Telemetry__OtlpEndpoint`, or the courier's `--Telemetry:OtlpEndpoint=` | The OTLP gRPC endpoint for traces, metrics and (API and Web) logs. Empty means nothing is exported. Anything other than an `http://` or `https://` URL stops the start with that reason. Tests: `Telemetry_is_exported_only_to_a_configured_endpoint`, `A_malformed_endpoint_stops_the_start_and_names_the_setting`, courier `An_otlp_endpoint_that_is_not_an_http_url_stops_the_start_with_its_reason` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Environment (API and Web) | OpenTelemetry's standard variable, used when the setting above is empty |

| Resource attribute | Value |
|---|---|
| `service.name` | `ApexPost.Api`, `ApexPost.Web`, `ApexPost.Courier` |
| `service.version` | The assembly version |
| `deployment.environment.name` | `Development`, `Production`… (API and Web) |

[ApexPostTelemetry.AddApexPostTelemetry](src/ApexPost.Observability/Telemetry/ApexPostTelemetry.cs) sets this up for the API and the Web app. The courier's [CourierAppHost](src/ApexPost.Courier/CourierAppHost.cs) does its own, smaller setup: only its spans and the HttpClient spans.

### 7.3 What is traced and measured

```
ApexPost.Courier                         ApexPost.Api                                        SQL Server
UploadPendingScans (apexpost.scans.pending)
  └─ UploadShipmentScans (apexpost.tracking_number, apexpost.scans.sent)
       └─ POST (HttpClient) ── traceparent ──▶ POST api/v2/shipments/{trackingNumber}/scans
                                                └─ UploadScans (ApexPost.Tracking)
                                                     ├─ SELECT … (SqlClient) ───────────▶
                                                     ├─ INSERT … (SqlClient) ───────────▶
                                                     └─ event apexpost.scans.saved
```

| Source | Spans | Metrics |
|---|---|---|
| ASP.NET Core | One server span per request. `/health` is left out so probes don't bury real traffic. Tags: route, method, status code, plus `apexpost.correlation_id`, `apexpost.courier_id` or `apexpost.staff_id`, and `apexpost.role` | `http.server.request.duration` and the other ASP.NET Core meters |
| HttpClient | One client span per call. It writes the W3C `traceparent` header | `http.client.request.duration` |
| SqlClient | One span per command, with `db.query.text` (the SQL) but never its parameter values | – |
| Runtime | – | GC, thread pool, exceptions count |
| `ApexPost.Tracking` (our [ActivitySource](src/ApexPost.Application/Tracking/TrackingTelemetry.cs)) | `UploadScans`, around a courier's scan upload in [ShipmentTrackingService](src/ApexPost.Application/Tracking/ShipmentTrackingService.cs). Tags: `apexpost.tracking_number`, `apexpost.scans.received`, `.accepted`, `.duplicates`, `.rejected`, `apexpost.shipment.status`. Event `apexpost.scans.saved` once the scans are in the database. Error status if a concurrent upload won the race | `apexpost.scans.uploaded`: a histogram of scans per upload (`{scan}`, buckets 1, 2, 5, 10, 20, 50, 100). `apexpost.scans.processed`: a counter by `apexpost.scan.outcome` (accepted, duplicate, rejected) |
| `ApexPost.Courier` | `UploadPendingScans` around a sync run, and `UploadShipmentScans` around each shipment's batch | – |

**Exceptions** are recorded on the span as an `exception` event with type, message and stack trace. The instrumentation's own `RecordException` is off. The event is written by `SensitiveDataActivityProcessor.AddMaskedException`, which masks the message and stack text the same way `MaskedException` does for the logs (SF-16).

### 7.4 One trace ID from the courier to the log line

1. The courier's HttpClient span writes `traceparent: 00-<trace ID>-<its span ID>-03` on the request. .NET 10 sets flag `03`: sampled, with a random trace ID.
2. The API's server span continues that trace, so its parent is the courier's HTTP span. `UploadScans` and the SQL spans sit under the server span.
3. With no `X-Correlation-Id` from the caller, the request's correlation ID *is* the trace ID (section 3, rule 2). The caller gets it back in `X-Correlation-Id`, and it is on the server span as `apexpost.correlation_id`. When a caller does send its own ID, that tag links the two.
4. Every Serilog event written during the request carries the trace and span IDs:
   - the console line ends with `trace=<trace ID>`;
   - the CLEF file has `@tr` and `@sp`;
   - the events exported over OTLP carry them too, so the dashboard opens a log entry's trace in one click.

Proved by:

- API `TelemetryTests.A_callers_traceparent_is_continued_through_the_upload_span_to_the_sql`: a sent `traceparent` produces the chain above, and the trace ID is the correlation ID and the `TraceId` of every log event of the request.
- Courier `UploadTracingTests.Each_upload_request_goes_out_inside_the_couriers_batch_span`: the request reaches the network inside its `UploadShipmentScans` span, in a sampled trace, so the handler writes that trace into `traceparent`. .NET writes the header in its socket handler, and no test opens a real connection (TESTING-STRATEGY.md §7.4, `NoRealNetworkTests`). So the header itself crossing between processes is shown by the live run in section 7.6, where the courier's and the API's spans make one trace.

### 7.5 What is never exported

The rules of section 5 apply to telemetry too. A span goes through [SensitiveDataActivityProcessor](src/ApexPost.Observability/Telemetry/SensitiveDataActivityProcessor.cs) before any exporter sees it.

| Never exported | How |
|---|---|
| Passwords, tokens, API keys, cookies, personal data in a tag | A tag whose name is sensitive is replaced by `***`. Every string tag value, and the status description, goes through `MaskText`, which handles JWTs, `Bearer x`, emails and values that SQL Server quotes |
| The client's IP address | `client.address` is dropped from every span. The address stays only in the security events (SF-14) |
| SQL parameter values | SqlClient's `SetDbQueryParameters` stays off. EF Core always sends parameters, so `db.query.text` holds the SQL and no data |
| Query strings | ASP.NET Core and HttpClient instrumentation redact query values by default, and that is left on |
| Exception text | Recorded masked (section 7.3), never as thrown |
| Names of couriers and staff | The span carries the ID and role, like the log events |
| Log events | Exported by the OTLP sink, which sits in the sinks logger behind all the masking (section 1) |

Proved by:

- Unit [TelemetryMaskingTests](tests/ApexPost.UnitTests/Observability/TelemetryMaskingTests.cs): sensitive tags masked, `client.address` dropped, status description masked, and a masked exception that keeps its real type.
- API `TelemetryTests.Nothing_exported_holds_a_token_an_api_key_or_a_recipient_detail`: the bearer token, the partner key, the recipient's name, address and phone, and the scan location are in no exported span, while the SQL INSERT is.
- Web `No_password_token_cookie_or_staff_detail_is_written_to_any_sink`: the passwords, the antiforgery token, the cookie and the staff member's name and email are in no exported span. That includes the spans of the INSERT that SQL Server refused for a duplicate email.
- Courier `UploadTracingTests`: the courier's token is in no exported span.

Each of these tests captures spans with an in-memory exporter registered after the app's own configuration, behind the masking processor. So the test sees exactly what OTLP would send.

### 7.6 Screenshots

Taken from a local run (section 7.1) against a throwaway database, with fictional data. In the run that checked this step, trace `f5c131aba5befeb34fff0327561e0b94` held 11 spans from two services: `UploadPendingScans` → `UploadShipmentScans` → `POST` (courier) → `POST api/v{version:apiVersion}/shipments/{trackingNumber:trackingNumber}/scans` → `UploadScans` → two `SELECT` and one `INSERT` (API). The API's console line ended in `trace=f5c131ab…`, and the dashboard held 6 log records of that trace. Neither the traces nor the logs in the dashboard held the recipient's name, address or phone, the scan location, a token or `client.address`. The dashboard sends metrics every 60 seconds, so the histogram can take a minute to appear.

The screenshots come from a second run of the same kind, made on 14 December 2026. In it, the courier CR-1042 scanned one pickup of APX-24500001 and synced it. That upload is trace `9bb7c7b66760545cd3a0ea9cf61a6f80`, with 8 spans from two services:
- `UploadPendingScans` → `UploadShipmentScans` → `HTTP POST 200` (courier);
- `POST api/v{version:apiVersion}/shipments/{trackingNumber:trackingNumber}/scans` → `UploadScans` → `SELECT [TrackedShipments]`, `SELECT [TrackingScans]`, `INSERT [TrackingScans]` (API).

The two dashboard pages give different times for the same moment. The trace page shows the start in UTC (5:12:45 PM). The log page shows local time, IST (10:42:45 PM).

The dashboard counts 6 log records for the trace but draws only 5, even after scrolling: three `Executed DbCommand` lines with their parameter values shown as `?`, and two `Audit data change` lines. The API's console line for the same request is shown separately in `obs-log-line.png`.

| File | Shows |
|---|---|
| [obs-trace.png](docs/week6/screenshots/obs-trace.png) | Trace `9bb7c7b…` in the dashboard, spanning `ApexPost.Courier` → `ApexPost.Api` → SQL Server: `UploadShipmentScans`, the HTTP call, the API's request, `UploadScans` and the three SQL spans |
| [obs-metric.png](docs/week6/screenshots/obs-metric.png) | The `apexpost.scans.uploaded` histogram, over the last 15 minutes, with that one upload of one scan |
| [obs-trace-logs.png](docs/week6/screenshots/obs-trace-logs.png) | The API's structured logs filtered by the same trace ID, each linking back to `9bb7c7b` |
| [obs-log-line.png](docs/week6/screenshots/obs-log-line.png) | The API's console line for the same request: `HTTP POST /api/v2/shipments/APX-24500001/scans responded 200`, with the courier ID, role, correlation ID and request ID, ending in `trace=9bb7c7b66760545cd3a0ea9cf61a6f80`. The machine name is covered. |

## AI usage

This document and the work it records were done with Claude Code, Anthropic's AI coding assistant, and reviewed and committed by the student. [README.md](README.md#ai-usage-week-6) says what Claude Code did in each step and what the student did.
