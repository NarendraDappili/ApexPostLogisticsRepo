# Debugging log

Three investigations for Week 6, A4. Each one gives the symptom, the hypothesis, the tools used, the evidence, the root cause, the fix and the regression test.

| # | Symptom | Main tool | Root cause | Fixed in |
|---|---|---|---|---|
| 1 | A shipment list page far past the end answers 500 | Conditional breakpoint and tracepoint (Visual Studio) | `(page - 1) * pageSize` overflowed an `int`, so SQL Server got a negative `OFFSET` | `EfTrackingQueries.ListAsync` |
| 2 | Each admin page asks the API for its data twice | Tracepoint, breakpoint and the Diagnostic Tools Events view (Visual Studio) | An interactive page renders twice, once in the prerender and once on the circuit, and each render read from the API | `AdminPage.ReadApiOnceAsync` and the four pages that load data |
| 3 | The API's memory grows with every list request and never goes down | `dotnet-dump collect` and `analyze` (`dumpheap -stat`, `gcroot`, `dumpobj`, `clrstack`) | A scoped service subscribed to a singleton's change event and dropped the subscription | Reproduced on purpose with a patch that was never committed. The test that catches it is committed |

All three were run on 14 December 2026, on branch `week6-s11-debugging`, against throwaway databases on the local SQL Server, with fictional shipments and a throwaway admin account. Each database and account was deleted afterwards.

**How the Visual Studio work was done.** Investigations 1 and 2 used Visual Studio 2026 Community. Claude Code, the AI assistant used for this step, drove a separate instance of Visual Studio through its automation interface (EnvDTE): it set the breakpoints, started the debugger, read the watches and output, and took the screenshots. Every value quoted below comes from that debugger session, from the API's own request log, or from a test run. The screenshots are unedited apart from the Visual Studio account picture and badge, which are covered.

---

## 1. A page far past the end answered 500 (conditional breakpoint, tracepoint)

### Symptom

`GET /api/v2/shipments?page=107374184&pageSize=20` answered **500** ("An unexpected server error occurred", trace ID `00-46cb639356fa82a86514ca234fea9272-…`). The page before, `page=107374183`, answered 200 with no items, as any page past the end should. The API accepts any page from 1 to `int.MaxValue` (`[Range(1, int.MaxValue)]` on the query), so both are valid requests.

The API's log had the cause underneath:

```
Microsoft.Data.SqlClient.SqlException (0x80131904): The offset specified in a OFFSET clause may not be negative.
```

### Hypothesis

The only negative number in that query can be the `Skip` value. `(query.Page - 1) * query.PageSize` is worked out in `int`. At 20 a page it passes `int.MaxValue` (2,147,483,647) between page 107,374,183 (offset 2,147,483,640) and page 107,374,184 (offset 2,147,483,660), and wraps to a negative number. If that is right, the bug depends only on the data, the page and page size, and a breakpoint that stops only when the product is negative will stop on the failing request and on nothing else.

### Tools

In `EfTrackingQueries.ListAsync` (`src/ApexPost.Infrastructure/Queries/EfTrackingQueries.cs`):

| Where | What | Set to |
|---|---|---|
| Line 24, `var filtered = Filtered(query);` | **Tracepoint**: logs to the Output window and does not stop | `ListAsync page={query.Page} pageSize={query.PageSize} offset={(query.Page - 1) * query.PageSize}` |
| Line 26, the `Skip(...)` line | **Conditional breakpoint** | `(query.Page - 1) * query.PageSize < 0`, is true |
| When stopped | **Watch** | `query.Page`, `query.PageSize`, the `int` product, and the same product in `long` |

The API was started under the debugger (profile `https`) against a throwaway database with 30 shipments. Three requests were sent: page 1, 107374183 and 107374184, all at 20 a page. [investigation-1.http](docs/week6/debugging/investigation-1.http) holds the same requests for Visual Studio's HTTP client.

### Evidence

The tracepoint logged all three requests without stopping any of them:

```
ListAsync page=1 pageSize=20 offset=0
ListAsync page=107374183 pageSize=20 offset=2147483640
ListAsync page=107374184 pageSize=20 offset=-2147483636
Exception thrown: 'Microsoft.Data.SqlClient.SqlException' in System.Private.CoreLib.dll 'The offset specified in a OFFSET clause may not be negative.'
```

The conditional breakpoint stopped **once**, on the third request. The Watch window showed `query.Page` = 107374184, `query.PageSize` = 20, the `int` product = **-2147483636**, and the `long` product = 2147483660. Continuing ended in the `SqlException`, raised where the query first runs, in `WithLatestScansAsync`.

| Screenshot | Shows |
|---|---|
| [dbg1-condition.png](docs/week6/screenshots/dbg1-condition.png) | The tracepoint (diamond, line 24) and the conditional breakpoint (line 26). The Breakpoints window shows the condition "when '(query.Page - 1) * query.PageSize < 0' is true" |
| [dbg1-stopped.png](docs/week6/screenshots/dbg1-stopped.png) | Stopped at line 26 on page 107374184. The Watch window shows the `int` product negative and the `long` one not |
| [dbg1-exception.png](docs/week6/screenshots/dbg1-exception.png) | "Exception User-Unhandled": the `SqlException` about the negative `OFFSET` |
| [dbg1-output.png](docs/week6/screenshots/dbg1-output.png) | The Output window: the three tracepoint lines, then the exception |

### Root cause

`Skip((query.Page - 1) * query.PageSize)` multiplied two `int`s. The product overflowed silently, because C# arithmetic is unchecked by default, and EF Core passed the negative value to SQL Server as the `OFFSET`. Any page whose offset is past `int.MaxValue` failed: from page 107,374,184 at 20 a page, and from page 42,949,674 at 50 a page.

The audit log's paging, in `EfAuditLogQueries.PageAsync`, has the same multiplication. It is safe, because it first clamps the page to the last page that exists.

### Fix

In `EfTrackingQueries.ListAsync`, the offset is worked out in `long`. A page that starts at or past the total is answered as an empty page without asking SQL Server. So the offset that is sent is always below the total, and always fits in an `int`:

```csharp
var offset = (long)(query.Page - 1) * query.PageSize;
if (offset >= total) return new PagedResult<TrackedShipmentView>([], query.Page, query.PageSize, total);

var page = filtered.OrderBy(shipment => shipment.TrackingNumber).Skip((int)offset).Take(query.PageSize);
```

This also saves a round trip for every page past the end.

### Regression test

`ShipmentEndpointTests.A_page_far_past_the_end_is_an_empty_page_not_a_500` (`tests/ApexPost.Api.IntegrationTests`) runs against SQL Server. It creates one shipment in a city of its own and asks for a page far past the end, expecting 200 and an empty page with the right page, page size and totals:

| Case (page, pageSize) | Without the fix | With the fix |
|---|---|---|
| 107,374,183, 20 (the last page that did not overflow) | Passed | Passed |
| 107,374,184, 20 | **Failed: 500** | Passed |
| 42,949,674, 50 | **Failed: 500** | Passed |
| `int.MaxValue`, 20 | **Failed: 500** | Passed |
| `int.MaxValue`, 1 (fits in an `int`) | Passed | Passed |

---

## 2. Each admin page asked the API twice (Diagnostic Tools, tracepoint)

### Symptom

In the API's request log, every visit to the admin dashboard logged **14** `GET /api/v2/shipments` requests. The dashboard shows 7 numbers (all shipments, and the count for each of the 6 statuses), and its code sends 7 small requests, one per number. In the log the 14 came in two bursts of 7, about 0.8 s apart: the first at 18:13:14.38Z and the second at 18:13:15.17Z, in one load under the debugger. The other pages that load data doubled too:

| Page | API calls per load, before | After the fix |
|---|---|---|
| `/` (dashboard) | 14 | 7 |
| `/shipments` | 2 | 1 |
| `/shipments/APX-24600001` (the shipment and its scans) | 4 | 2 |
| `/shipments/APX-24600001/edit` | 2 | 1 |

These were counted from the API's request log, one load at a time, with the admin panel opened in headless Edge as the throwaway admin. Every page showed its data in both runs.

### Hypothesis

The pages use `@rendermode InteractiveServer`, which prerenders by default. A page opened by its address is rendered once on the server for the first HTML response, then again when the browser's circuit starts. Both renders run `OnInitializedAsync` (or `OnParametersSetAsync`), and each one reads from the API. If that is right, `LoadAsync` runs twice per visit, the first time without interactivity and the second time with it.

### Tools

- **Tracepoint** on `Home.razor` line 59, the start of `LoadAsync`, with the message `Dashboard LoadAsync: renderer={RendererInfo.Name}, interactive={RendererInfo.IsInteractive}`. It logs which renderer runs the code without stopping.
- **Breakpoint** on the same line (the tracepoint switched to "break"), and **Watch** on `RendererInfo.Name` and `RendererInfo.IsInteractive` at each stop.
- **Diagnostic Tools, the Events view**: it lists each time the debugger stopped, with the time the code ran since the previous stop.

The API and the admin panel were both started under the debugger, as multiple startup projects, against a throwaway database with 30 shipments. Headless Edge then signed in as the throwaway admin, which opens the dashboard.

### Evidence

The tracepoint logged two lines for every visit to the dashboard. The Output window shows three visits, six lines:

```
Dashboard LoadAsync: renderer="Static", interactive=false
Dashboard LoadAsync: renderer="Server", interactive=true
Dashboard LoadAsync: renderer="Static", interactive=false
Dashboard LoadAsync: renderer="Server", interactive=true
Dashboard LoadAsync: renderer="Static", interactive=false
Dashboard LoadAsync: renderer="Server", interactive=true
```

With the breakpoint set to stop, one sign-in stopped twice on line 59. Both stops were in `Home.LoadAsync`, called from `Home.OnInitializedAsync`:

| Stop | `RendererInfo.Name` | `RendererInfo.IsInteractive` | Thread |
|---|---|---|---|
| 1 | `"Static"` (the prerender) | `false` | 20416 |
| 2 | `"Server"` (the circuit) | `true` | 10700 |

The Events view lists both stops as "Break All: Home.razor line 59". The second came **836 ms** of running time after the first: the time for the prerendered HTML to reach the browser and its circuit to start. That is the same gap as between the two bursts of 7 in the API log.

The Diagnostic Tools window follows one process when several are debugged. It showed `ApexPost.Api.exe`, so its memory and CPU graphs are the API's. The break events in the Events view are the debugger's, and they are the admin panel's stops.

| Screenshot | Shows |
|---|---|
| [dbg2-prerender-break.png](docs/week6/screenshots/dbg2-prerender-break.png) | Stop 1 in `ApexPost.Admin.exe`: Watch shows `"Static"` and `false`; the Output window ends with the tracepoint line for the prerender |
| [dbg2-interactive-break.png](docs/week6/screenshots/dbg2-interactive-break.png) | Stop 2, same line, another thread: `"Server"` and `true` |
| [dbg2-diagnostic-events.png](docs/week6/screenshots/dbg2-diagnostic-events.png) | Diagnostic Tools, Events tab: the two "Break All: Home.razor line 59" events, the second 836 ms after the first |

### Root cause

Prerendering ran each page's load twice: once to build the first HTML, and again on the circuit. Nothing carried the first answer over to the second render. The pages were correct, and the second render showed the same data. But every visit cost the API twice the reads, and on the dashboard that was 14 requests instead of 7.

Switching prerendering off would have removed the second read, but it would have made the first response an empty page with "Loading…" until the circuit starts. The fix keeps the prerender and passes its answer on.

### Fix

`AdminPage.ReadApiOnceAsync(key, read)` (`src/ApexPost.Admin/Components/AdminPage.cs`), built on Blazor's `PersistentComponentState`:

- In the prerender it reads from the API as before, and registers the answer to be written into the page under `key` (`RegisterOnPersisting`, `PersistAsJson`).
- On the circuit it first takes the answer back (`TryTakeFromJson`). When there is one, it does not call the API.
- Taking an answer removes it. So Retry, a reload after a save, or a later visit still asks the API.
- A failed read is not passed on, so the circuit asks again and can still show the error with Retry.

The four pages that read on opening use it, each with a key that names what was read:

| Page | Key |
|---|---|
| Dashboard | `dashboard-counts` (the counts are now a `DashboardCounts` record, so they survive the trip as JSON) |
| Shipments list | `shipments:{page}:{status}:{city}` |
| Shipment details | `shipment:{number}` and `scans:{number}` |
| Edit shipment | `shipment:{number}` |

### Regression tests

`PrerenderedAnswersTests` (`tests/ApexPost.Admin.Tests/Shipments`) plays each half of the trip with bUnit's persistent component state. `AdminPageContext` now registers it for every admin test, and the API mock is strict, so any call a test did not set up fails it.

| Test | Checks |
|---|---|
| `The_dashboard_shows_the_counts_its_prerender_read_without_asking_the_api_again` | Given passed-on counts, the dashboard shows them and makes no API call |
| `The_dashboard_passes_on_the_counts_it_read_once` | A dashboard that read from the API passes the counts on, after exactly 7 calls |
| `A_failed_read_is_not_passed_on_so_the_interactive_render_asks_again` | A failed read leaves nothing to take |
| `A_shipment_and_its_scans_read_by_the_prerender_are_not_read_again` | The details page, given both answers, makes no call |
| `The_edit_form_filled_by_the_prerender_is_not_read_again` | The edit form fills from the passed-on shipment, with no call |
| `The_list_page_read_by_the_prerender_is_not_read_again` | The list page, given its page, makes no call |

Without the fix, the file does not compile, because `Home.CountsKey` and `Home.DashboardCounts` do not exist. Run on their own against the pages without the fix, the three shipment-page tests fail with `Moq.MockException`: the page asks the API again. With the fix, all 191 admin tests pass. The counts in the symptom table were measured again after the fix: 7, 1, 2 and 1.

---

## 3. A memory leak found in a dump (dotnet-dump)

The brief allows reproducing a leak on purpose. This one is an event handler that is never unsubscribed, a mistake the code base could easily make. It was added with [leak-demo.patch](docs/week6/debugging/leak-demo.patch), and the patch was never committed to the code. The full command output is in [dump-analysis.md](docs/week6/debugging/dump-analysis.md). The dumps are not committed: a dump holds the process's memory, tokens and keys included, and `*.dmp` is in `.gitignore`.

### Symptom

With the patch applied, the API ran under load: 20,000 shipment list requests, 16 at a time, all answered 200. Its managed heap went from **13 MB to 1,030 MB**, and stayed there with no request running.

### Hypothesis

Memory that stays after the requests have ended is still reachable. Something long-lived holds on to objects that should live for one request. The per-request types should show it: a `DbContext` that is still on the heap after its request has ended.

### Tools

`dotnet-dump` 10.0.750501:

1. `dotnet-dump collect --type Heap`, once before the load and once 5 s after it.
2. `dotnet-dump analyze` on each, running `eeheap -gc`, `dumpheap -stat`, `dumpheap -mt <MT> -short`, `gcroot`, `dumpobj` and `clrstack -all`.

### Evidence

| | Before the load | After the load |
|---|---|---|
| GC heap (`eeheap -gc`) | 13,069,880 bytes | 1,029,805,136 bytes |
| `ApexPostDbContext` (`dumpheap -stat`) | 30 | **20,030** |
| `EfTrackingQueries` | 30 | 20,030 |
| `ShipmentTrackingService` | 30 | 20,030 |
| `OptionsMonitor<TrackingQueryOptions>+ChangeTrackerDisposable` | 30 | 20,030 |

The 30 came from the 30 create requests. 20,030 is those 30 plus one for each of the 20,000 list requests: **every request's `DbContext` was kept**.

The fourth row matching the other three gave the lead: an options-monitor subscription per request. `gcroot` on one kept `ApexPostDbContext` confirmed it. The chain ends:

```
-> Microsoft.Extensions.DependencyInjection.ServiceLookup.ServiceProviderEngineScope   (the root provider)
-> Microsoft.Extensions.Options.OptionsMonitor<ApexPost.Infrastructure.Queries.TrackingQueryOptions>   (singleton)
-> System.Action<TrackingQueryOptions, String>                                         (its _onChange)
-> System.Object[]                                                                     (the invocation list)
-> ...OptionsMonitor<TrackingQueryOptions>+ChangeTrackerDisposable
-> System.Action<TrackingQueryOptions, String>                                         (the lambda)
-> ApexPost.Infrastructure.Queries.EfTrackingQueries
-> ApexPost.Infrastructure.Persistence.ApexPostDbContext
```

`dumpobj` on that `_onChange` delegate showed `_invocationCount` = `0x4E3E` = **20,030**, one entry for each kept `DbContext`.

`clrstack -all` showed 19 threads, none of them in ApexPost code or in a request. The main thread was waiting in `Program.<Main>`, as a running host does. So this is a leak, held by references, and not a hang.

### Root cause

The scoped `EfTrackingQueries` called `IOptionsMonitor<TrackingQueryOptions>.OnChange(...)` in its constructor and dropped the `IDisposable` it returns. The monitor is a singleton. Its change delegate kept the lambda, the lambda kept `this`, and `this` kept its `DbContext`. The `DbContext` holds its request's service scope, so each request's whole scope stayed alive: its other services, its loggers, and the user's claims. Those are the biggest types in the second dump.

### Fix

The committed code has no subscription. If one is ever needed in a scoped service, the returned `IDisposable` has to be kept and disposed with the service. Better still, read `IOptionsSnapshot<T>`, which is already per request.

### Regression test

`ScopeLifetimeTests.A_requests_dbcontext_and_tracking_services_are_collected_once_the_request_ends` (`tests/ApexPost.Api.IntegrationTests/Hosting`) builds the API's real composition. It then:

1. resolves a request's `ApexPostDbContext`, `IUnitOfWork`, `ITrackedShipmentRepository`, `ITrackingQueries` and `ShipmentTrackingService` in a scope;
2. ends the scope and forces a collection;
3. checks through `WeakReference`s that none of them is still alive.

| Code | Result |
|---|---|
| With `leak-demo.patch` | **Failed**: `Collection: ["ApexPostDbContext", "EfUnitOfWork", "EfTrackedShipmentRepository", "EfTrackingQueries", "ShipmentTrackingService"]` |
| Committed code | Passed |

The test catches any singleton that holds on to a request's services, not only this one: an event subscription, a static cache, or a captured scope.

## AI usage

This document and the work it records were done with Claude Code, Anthropic's AI coding assistant, and reviewed and committed by the student. [README.md](README.md#ai-usage-week-6) says what Claude Code did in each step and what the student did.
