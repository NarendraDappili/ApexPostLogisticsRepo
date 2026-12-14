# Observability

How ApexPost.Api and ApexPost.Web record what they do, and what they never record. This document covers Week 6, A5:

- **Structured logging with Serilog**, done in step S5, is described below.
- **Telemetry and distributed tracing with OpenTelemetry** comes in step S6. It will be added as section 7.

Both apps share one library, [src/ApexPost.Observability](src/ApexPost.Observability). The logging setup is written once, and both apps mask in exactly the same way.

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

**Sinks (two in each app)**

| Sink | Format | Where | Rotation |
|---|---|---|---|
| Console | `[HH:mm:ss LVL] SourceContext: message {all properties as JSON}` | stdout | – |
| File | [CLEF](https://clef-json.org/): one JSON object per line, with `@t`, `@mt`, `@l`, `@x` and every property | `logs/apexpost-api-yyyyMMdd.json`, `logs/apexpost-web-yyyyMMdd.json`, relative to the working directory | A new file each day and at 10 MB; 14 files kept |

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
| `CourierId` (API) or `StaffId` (Web) | [LogUserMiddleware](src/ApexPost.Observability/Logging/LogUserProperties.cs), once the caller is signed in | `CR-1042`, `STF-CLERK-01` |
| `Role` | The same middleware: the caller's roles, sorted and comma-separated | `Admin,Courier` |

**The user is an ID, never a name.** The token's `sub` claim holds the user's name, and the Web cookie holds the staff member's name (`ClaimTypes.Name`); neither is read into a log property. An anonymous request has no user properties at all.

**The correlation ID** follows these rules, in order:

1. An `X-Correlation-Id` request header that is 64 characters or fewer, made only of letters, digits, `-` and `_`, is kept, so a caller can follow its own ID through our logs.
2. Otherwise the current trace ID (W3C `traceparent`) is used. S6 will make this the ID shared with the traces.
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

A screenshot of a structured log line is in `docs/week6/screenshots/obs-log-line.png`.

## 7. Telemetry and tracing

Added in S6: OpenTelemetry traces, metrics and logs exported over OTLP to the Aspire Dashboard, the `ApexPost.Tracking` activity source, and the trace ID in the Serilog output.
