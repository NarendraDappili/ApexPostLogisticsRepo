# Investigation 3: memory dump analysis (evidence)

This is the command output behind [DEBUGGING-LOG.md](../../../DEBUGGING-LOG.md), investigation 3. The leak was reproduced on purpose with [leak-demo.patch](leak-demo.patch), which was never committed to the code. The dumps themselves are not in the repository, because a dump holds the process's memory, including tokens and keys. `*.dmp` is in `.gitignore`.

## Setup

| Item | Value |
|---|---|
| Date | 14 December 2026 |
| Code | `week6-s11-debugging` with `leak-demo.patch` applied (`git apply docs/week6/debugging/leak-demo.patch`) |
| Host | `dotnet run --project src/ApexPost.Api --launch-profile https`, Development, a throwaway database on the local SQL Server, a throwaway admin account and signing key |
| Data | 30 fictional shipments, created through `POST /api/v2/shipments` |
| Load | 20,000 `GET /api/v2/shipments?page=1\|2&pageSize=20`, 16 at a time, as the admin. All 20,000 answered 200, in 37.8 s |
| Tools | dotnet-dump 10.0.750501 (`dotnet tool install --global dotnet-dump`) |

## Commands

```
dotnet-dump collect --process-id <API pid> --type Heap --output api-before.dmp     # after the 30 creates, before the load
dotnet-dump collect --process-id <API pid> --type Heap --output api-after.dmp      # 5 s after the load ended

dotnet-dump analyze api-before.dmp     then: eeheap -gc, dumpheap -stat
dotnet-dump analyze api-after.dmp      then: eeheap -gc, dumpheap -stat,
                                             dumpheap -mt <MT of ApexPostDbContext> -short,
                                             gcroot <one of those addresses>,
                                             dumpobj <the Action at the top of the chain>,
                                             clrstack -all
```

## 1. The heap grew, and stayed grown

| | `api-before.dmp` | `api-after.dmp` |
|---|---|---|
| Dump file | 95 MB | 1,232 MB |
| `eeheap -gc`: GC Allocated Heap Size | 13,069,880 bytes | 1,029,805,136 bytes |
| `dumpheap -stat`: Total | 184,554 objects, 12,947,509 bytes | 12,664,466 objects, 1,025,603,106 bytes |

The load had ended 5 seconds before the second dump. A heap of about 1 GB with no request running means the memory is still reachable.

## 2. `dumpheap -stat`: one request's objects are kept for every request

The lines for the per-request services, from both dumps (columns: MT, Count, TotalSize, Class Name):

```
api-before.dmp
7ff8f930d5b8     30       960 ApexPost.Infrastructure.Queries.EfTrackingQueries
7ff8fa649e68     30       960 Microsoft.Extensions.Options.OptionsMonitor<ApexPost.Infrastructure.Queries.TrackingQueryOptions>+ChangeTrackerDisposable
7ff8f930db80     30     1,680 ApexPost.Application.Tracking.ShipmentTrackingService
7ff8f930bab0     30     4,800 ApexPost.Infrastructure.Persistence.ApexPostDbContext

api-after.dmp
7ff8f930d5b8    20,030     640,960 ApexPost.Infrastructure.Queries.EfTrackingQueries
7ff8fa649e68    20,030     640,960 Microsoft.Extensions.Options.OptionsMonitor<ApexPost.Infrastructure.Queries.TrackingQueryOptions>+ChangeTrackerDisposable
7ff8f930db80    20,030   1,121,680 ApexPost.Application.Tracking.ShipmentTrackingService
7ff8f930bab0    20,030   3,204,800 ApexPost.Infrastructure.Persistence.ApexPostDbContext
```

30 is one for each of the 30 create requests. 20,030 is those 30 plus one for each of the 20,000 list requests. A `DbContext` lives for one request, so after the requests have ended there should be none.

The same `ChangeTrackerDisposable` count points at an options-monitor subscription. Other subscriptions in the same dump have the counts you would expect: one for `MetricsOptions`, one for `HostFilteringOptions`, two for `SelfDiagnosticsOptions`.

The biggest types in `api-after.dmp` are what those kept scopes hold:

```
7ff8f9994b18    42,013 174,284,192 System.Collections.Generic.Dictionary<Microsoft.Extensions.DependencyInjection.ServiceLookup.ServiceCacheKey, System.Object>+Entry[]
7ff8f8c9dd88 1,131,119 117,912,918 System.String
7ff8f96c5198   220,401  70,528,320 System.Collections.Concurrent.ConcurrentDictionary<Serilog.Extensions.Logging.EventIdPropertyCache+EventKey, Serilog.Events.LogEventPro...
7ff8f8c9b188   563,642  48,424,956 System.Int32[]
7ff8fb324f50    41,176  45,643,008 System.Collections.Generic.Dictionary<System.Reflection.MethodInfo, System.String>+Entry[]
7ff8fa2585c8   320,480  25,638,400 System.Security.Claims.Claim
```

They are each request scope's resolved-services dictionary, the scoped loggers and the user's claims. That is what a kept `DbContext` drags along with it: the `DbContext` holds its request's service scope, so the scope stays too.

## 3. `gcroot`: what keeps a `DbContext` alive

`gcroot` was run on one `ApexPostDbContext`, the 5,000th address from `dumpheap -mt 7ff8f930bab0 -short`. The output is shown unchanged:

```
HandleTable:
    0000026e6d6b1538 (strong handle)
          -> 026e774dcea8     Microsoft.Data.SqlClient.TdsParserStateObjectNative
          -> 026e774dcdc8     Microsoft.Data.SqlClient.TdsParser
          -> 026e774db7e8     Microsoft.Data.SqlClient.SqlInternalConnectionTds
          -> 026e7664a4c8     Microsoft.Data.SqlClient.ConnectionPool.WaitHandleDbConnectionPool
          -> 026e7664a850     System.Collections.Generic.List<Microsoft.Data.ProviderBase.DbConnectionInternal>
          -> 026e7664a870     Microsoft.Data.ProviderBase.DbConnectionInternal[]
          -> 026e77d3e280     Microsoft.Data.SqlClient.SqlInternalConnectionTds
          -> 026e77d3f7e8     Microsoft.Data.SqlClient.TdsParser
          -> 026e77d3f8c8     Microsoft.Data.SqlClient.TdsParserStateObjectNative
          -> 026e9ff90288     System.Threading.Timer
          -> 026e9ff90300     System.Threading.TimerHolder
          -> 026e9ff902a0     System.Threading.TimerQueueTimer
          -> 026e75871e78     System.Threading.TimerQueue
          -> 026e75871cb0     System.Threading.TimerQueueTimer
          -> 026e75871b50     OpenTelemetry.Internal.SelfDiagnosticsLegacyConfigSource
          -> 026e75871b10     System.Action<OpenTelemetry.SelfDiagnostics.SelfDiagnosticsOptions, System.String>
          -> 026e75871978     OpenTelemetry.Internal.SelfDiagnosticsController
          -> 026e75871a28     OpenTelemetry.Internal.SelfDiagnosticsConfigurationCoordinator
          -> 026e75871aa0     System.Collections.Generic.List<OpenTelemetry.Internal.SelfDiagnosticsConfigurationCoordinator+Registration>
          -> 026e75a32418     OpenTelemetry.Internal.SelfDiagnosticsConfigurationCoordinator+Registration[]
          -> 026e75a31ed0     OpenTelemetry.Internal.SelfDiagnosticsConfigurationCoordinator+Registration
          -> 026e75a31c18     Microsoft.Extensions.Options.OptionsMonitor<OpenTelemetry.SelfDiagnostics.SelfDiagnosticsOptions>
          -> 026e75a315a0     Microsoft.Extensions.Options.DelegatingOptionsFactory<OpenTelemetry.SelfDiagnostics.SelfDiagnosticsOptions>
          -> 026e75a311c0     System.Func<Microsoft.Extensions.Configuration.IConfiguration, System.String, OpenTelemetry.SelfDiagnostics.SelfDiagnosticsOptions>
          -> 026e75a311a0     Microsoft.Extensions.DependencyInjection.DelegatingOptionsFactoryServiceCollectionExtensions+<>c__DisplayClass1_1<OpenTelemetry.SelfDiagnostics.SelfDiagnosticsOptions>
          -> 026e7588d798     Microsoft.Extensions.DependencyInjection.ServiceLookup.ServiceProviderEngineScope
          -> 026e75903e28     System.Collections.Generic.List<System.Object>
          -> 026e75a3b8e0     System.Object[]
          -> 026e75af66e0     Microsoft.Extensions.Options.OptionsMonitor<ApexPost.Infrastructure.Queries.TrackingQueryOptions>
          -> 026e9ff9e8e0     System.Action<ApexPost.Infrastructure.Queries.TrackingQueryOptions, System.String>
          -> 026e738600f0     System.Object[]
          -> 026e7ae72818     System.Action<ApexPost.Infrastructure.Queries.TrackingQueryOptions, System.String>
          -> 026e7ae727f8     Microsoft.Extensions.Options.OptionsMonitor<ApexPost.Infrastructure.Queries.TrackingQueryOptions>+ChangeTrackerDisposable
          -> 026e7ae727b8     System.Action<ApexPost.Infrastructure.Queries.TrackingQueryOptions, System.String>
          -> 026e7ae72798     ApexPost.Infrastructure.Queries.EfTrackingQueries
          -> 026e873be908     ApexPost.Infrastructure.Persistence.ApexPostDbContext
```

How to read it:
- **The first 25 lines** are just the path `gcroot` happened to find to the application's root service provider. `ServiceProviderEngineScope` at `026e7588d798` is that root provider, and it lives for the whole process.
- **The root provider's list of objects** holds the singleton `OptionsMonitor<TrackingQueryOptions>`.
- **That singleton's `_onChange` delegate** (`026e9ff9e8e0`) is a multicast delegate. Its invocation list (`Object[]`) holds one entry per `OnChange` call.
- **Each entry** leads to a `ChangeTrackerDisposable`, which holds the lambda passed to `OnChange`. That lambda captured `this`, the `EfTrackingQueries`, and so its `ApexPostDbContext`.

The `ChangeTrackerDisposable` is the object `OnChange` returns. Only `Dispose()` on it takes the lambda out of the list, and the patched constructor drops it.

## 4. `dumpobj`: how many subscriptions the singleton holds

`dumpobj 026e9ff9e8e0`, the `_onChange` delegate at the top of that chain:

```
Name:        System.Action`2[[ApexPost.Infrastructure.Queries.TrackingQueryOptions, ApexPost.Infrastructure],[System.String, System.Private.CoreLib]]
Size:        64(0x40) bytes
0000000000000000 040002f4       28        System.Object   No instance 0000026e738600f0 _invocationList
0000000000000000 040002f5       30        System.IntPtr  Yes instance 0000000000004E3E _invocationCount
```

`0x4E3E` is 20,030: one subscription for every request that resolved `EfTrackingQueries`, the same number as the kept `DbContext`s.

## 5. `clrstack -all`: a leak, not a hang

`clrstack -all` lists 19 threads, and no frame on any of them is in ApexPost code. The main thread is where a running host waits:

```
OS Thread Id: 0x4f38
        Child SP               IP Call Site
...     System.Threading.Monitor.Wait(System.Object, Int32)
...     System.Threading.ManualResetEventSlim.Wait(Int32, System.Threading.CancellationToken)
...     System.Threading.Tasks.Task.SpinThenBlockingWait(Int32, System.Threading.CancellationToken)
...     System.Threading.Tasks.Task.InternalWaitCore(Int32, System.Threading.CancellationToken)
...     System.Threading.Tasks.Task.InternalWait(Int32, System.Threading.CancellationToken)
...     System.Runtime.CompilerServices.TaskAwaiter.HandleNonSuccessAndDebuggerNotification(System.Threading.Tasks.Task, ...)
...     Program.<Main>(System.String[])
```

The top managed frame of each of the 19 threads:

| Top frame | Threads |
|---|---|
| `Interop+Kernel32.GetQueuedCompletionStatus` (thread-pool threads waiting for I/O completions) | 8 |
| No managed frames | 5 |
| `System.Threading.WaitHandle.WaitOneCore` | 2 |
| `System.Threading.Monitor.Wait`: the main thread above, and one other waiting thread | 2 |
| `System.Threading.PortableThreadPool+IOCompletionPoller.Poll` | 1 |
| `[DebuggerU2MCatchHandlerFrame]` only | 1 |

No thread is blocked in a request. The memory is held by references, not by work that never finished.

## 6. The regression test, with and without the leak

`ScopeLifetimeTests.A_requests_dbcontext_and_tracking_services_are_collected_once_the_request_ends` builds the API's real composition. It resolves a request's `ApexPostDbContext`, `IUnitOfWork`, `ITrackedShipmentRepository`, `ITrackingQueries` and `ShipmentTrackingService` in a scope, ends the scope, forces a collection and checks that none of them is still alive.

With `leak-demo.patch` applied:

```
Assert.Empty() Failure: Collection was not empty
Collection: ["ApexPostDbContext", "EfUnitOfWork", "EfTrackedShipmentRepository", "EfTrackingQueries", "ShipmentTrackingService"]
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1
```

Without it, on the committed code:

```
Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1
```

All five survive, not only the one with the subscription. This matches the dump: the kept `DbContext` holds its whole request scope.
