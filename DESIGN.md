# ApexPost Logistics: design

ApexPost is an ASP.NET Core MVC application for post-office counters: retail sales, shipments, money orders with identity verification, voids and refunds, stock, and branch reports. Since Week 3, **Microsoft SQL Server is the system of record**, accessed through **EF Core 10**. The domain rules and the application interfaces are the ones Week 2 built; only the persistence behind them changed, and the Week 2 domain tests still pass unchanged.

| | Week 2 | Week 3 |
|---|---|---|
| Storage | JSON files under `App_Data` | SQL Server `ApexPostDb`, 19 tables (17 + 2 audit tables after the final review), code-first migrations |
| Writes | Each repository saved its own file | Repositories stage; one unit of work commits once per use case |
| Concurrency | Per-file and per-branch `SemaphoreSlim`, compensating writes | `rowversion` optimistic concurrency, database transactions (ADR 0017) |
| Reads | Repositories loaded aggregates; reports summed in memory | Query services with no-tracking projections, and four stored procedures |
| Audit | JSON Lines file | `AuditEntries` per request, outside the unit of work (ADR 0011); `DataChanges` with old → new values in the business transaction, and `SecurityEvents`; an Audit log screen by role; the `ApexPost.Audit` log category (ADR 0024) |
| Errors | Generic 500 | 409 / 404 / 400 / 500 Problem Details (ADR 0018) |

Related documents:
- [README](README.md): setup, running, demo accounts.
- [PERFORMANCE.md](PERFORMANCE.md): indexes and execution plans.
- [sql/README.md](sql/README.md): reporting queries, T-SQL transactions, blocking and deadlocks.
- [docs/security.md](docs/security.md), [docs/testing.md](docs/testing.md), [docs/business-rules.md](docs/business-rules.md).

## Architecture

### Projects and dependencies

| Project | Owns | References |
|---|---|---|
| `ApexPost.Domain` | Entities, value objects, enums, business invariants | Nothing |
| `ApexPost.Application` | Use-case services, policies, repository / unit-of-work / query / audit interfaces, read models, application exceptions | Domain |
| `ApexPost.Infrastructure` | EF Core `ApexPostDbContext`, configurations, migrations, repositories, unit of work, query services, stored procedure scripts and callers, audit store, seeding | Application, Domain, EF Core |
| `ApexPost.Web` | MVC controllers, views, view models, filters, middleware, authentication, **composition root** (`Program.cs`) | Application, Infrastructure |

```mermaid
flowchart RL
    Web[ApexPost.Web<br/>MVC, filters, middleware,<br/>composition root] --> Application
    Web --> Infrastructure
    Infrastructure[ApexPost.Infrastructure<br/>EF Core, SQL Server,<br/>repositories, query services] --> Application
    Infrastructure --> Domain
    Application[ApexPost.Application<br/>use cases and interfaces] --> Domain[ApexPost.Domain<br/>references nothing]
    DomainTests[Domain.Tests] --> Domain
    ApplicationTests[Application.Tests] --> Application
    InfrastructureTests[Infrastructure.Tests<br/>SQL Server] --> Infrastructure
    WebTests[Web.IntegrationTests<br/>WebApplicationFactory + SQL Server] --> Web
```

The dependencies point inward:
- **Domain** has no project references and no EF Core attribute.
- **Application** defines every interface it needs (repositories, `IUnitOfWork`, query services, `IAuditStore`, `IStockAdjustments`, `ICatalogueBulkUpdates`) and does not know EF Core.
- **Infrastructure** implements those interfaces.
- **Web** wires everything together in `Program.cs` and holds no business rule.

### Components at run time

```mermaid
flowchart LR
    Browser --> Pipeline[Middleware pipeline<br/>correlation, errors, headers, auth]
    Pipeline --> Controllers[MVC controllers<br/>view models in, views out]
    Controllers --> Commands[Application services<br/>checkout, void, money orders,<br/>shipping, stock, staff, branches]
    Controllers --> Queries[Query services<br/>dashboard, catalogue, transactions,<br/>reports]
    Commands --> Repos[Repositories<br/>find + stage]
    Commands --> UoW[IUnitOfWork<br/>one commit]
    Commands --> Ports[Set-based ports<br/>usp_AdjustStock, ExecuteUpdate]
    Repos --> Ctx[(Scoped ApexPostDbContext)]
    UoW --> Ctx
    Ports --> Ctx
    Queries --> Ctx
    Ctx --> Sql[(SQL Server ApexPostDb)]
    Controllers -. audit resource filter .-> Audit[EfAuditStore<br/>own context per append] --> Sql
    Ctx -. SavingChanges .-> History[DataChangeAuditInterceptor<br/>history rows in the same SaveChanges]
    Pipeline -. sign-in, refusals .-> Security[SecurityEventRecorder<br/>own context per append] --> Sql
```

### A write, end to end (checkout)

```mermaid
sequenceDiagram
    actor Clerk
    participant C as CounterTransactionsController
    participant S as CounterTransactionWorkflowService
    participant R as Repositories
    participant D as Domain
    participant U as EfUnitOfWork
    participant DB as SQL Server
    Clerk->>C: POST basket (antiforgery, CounterBasketViewModel)
    C->>S: CounterCheckoutRequest (identifiers only, clerk from the cookie)
    S->>R: find branch, counter, clerk, products, stock, shipments, money orders
    R->>DB: SELECT (one per lookup, tracked)
    S->>D: price lines on the server, BranchInventoryItem.RemoveStock, new CounterTransaction, MarkPaid
    S->>R: Add(transaction), stock rows already tracked
    S->>U: SaveChangesAsync (once)
    U->>DB: BEGIN TRAN, UPDATE BranchStock ... WHERE RowVersion = @v, INSERT sale, lines, payment, COMMIT
    alt another clerk changed the stock row first
        DB-->>U: 0 rows updated
        U-->>C: ConcurrencyConflictException, shown as 409
    end
    C-->>Clerk: redirect (PRG) with a notice
```

## Data model

### ER diagram

```mermaid
erDiagram
    Roles ||--o{ Staff : "has role"
    Branches ||--o{ Counters : has
    Branches ||--o{ Staff : employs
    Branches ||--o{ BranchStock : stocks
    Branches ||--o{ MoneyOrders : issues
    Branches ||--o{ Shipments : "ships from"
    ProductCategories ||--o{ Products : groups
    Products ||--o{ BranchStock : "stocked as"
    Products |o--o{ TransactionLines : "sold as"
    BranchStock ||--o{ StockAdjustments : "history of"
    Staff ||--o{ StockAdjustments : "changed by"
    Counters ||--o{ CounterTransactions : "rung up at"
    Staff ||--o{ CounterTransactions : "clerk of"
    Staff |o--o{ CounterTransactions : "authorised reversal"
    CounterTransactions ||--|{ TransactionLines : contains
    CounterTransactions ||--|| Payments : "paid by"
    ShippingZones ||--o{ ShippingRates : prices
    ShippingZones ||--o{ Shipments : "destination of"
    CounterTransactions |o..o{ Shipments : "bills (code, no FK)"
    MoneyOrders ||--o| IdentityVerifications : "verified by"

    Branches {
        int BranchId PK
        varchar BranchCode UK
        nvarchar Name
        nvarchar Region
        bit IsOpen
    }
    Counters {
        int CounterId PK
        varchar BranchCode FK "UK with CounterCode"
        varchar CounterCode
        bit IsOpen
    }
    Roles {
        tinyint RoleId PK
        varchar Name UK
    }
    Staff {
        int StaffMemberId PK
        varchar StaffCode UK
        varchar Email "UK when not null"
        tinyint RoleId FK
        varchar BranchCode FK
        varchar PasswordHash "PBKDF2"
        bit IsActive
    }
    ProductCategories {
        int ProductCategoryId PK
        varchar CategoryCode UK
        nvarchar Name
    }
    Products {
        int ProductId PK
        varchar ProductCode UK
        varchar Sku UK
        varchar CategoryCode FK
        decimal UnitPrice "CHECK >= 0"
    }
    BranchStock {
        int BranchStockId PK
        varchar BranchCode FK "UK with ProductCode"
        varchar ProductCode FK
        int Quantity "CHECK >= 0"
        rowversion RowVersion
    }
    StockAdjustments {
        bigint StockAdjustmentId PK
        varchar BranchCode FK "with ProductCode to BranchStock"
        varchar ProductCode FK
        int Delta "CHECK <> 0"
        nvarchar Reason
        varchar ChangedByStaffCode FK
    }
    ShippingZones {
        int ShippingZoneId PK
        varchar ZoneCode UK
    }
    ShippingRates {
        int ShippingRateId PK
        varchar ZoneCode FK "UK band with type, level, weight"
        varchar ShipmentType "CHECK IN"
        varchar ServiceLevel "CHECK IN"
        decimal Charge "CHECK > 0"
        decimal MaximumWeightKg "CHECK 0-30"
    }
    Shipments {
        bigint ShipmentId PK
        varchar ShipmentCode UK
        varchar OriginBranchCode FK
        varchar ZoneCode FK
        decimal WeightKg "CHECK 0-30"
        varchar ServiceLevel "CHECK IN"
        varchar TransactionCode "no FK"
    }
    CounterTransactions {
        bigint CounterTransactionId PK
        varchar TransactionCode UK
        varchar BranchCode FK "with CounterCode to Counters"
        varchar CounterCode FK
        varchar ClerkStaffCode FK
        varchar AuthorizedByStaffCode FK "null unless reversed"
        decimal Subtotal
        decimal Tax
        datetime2 OccurredAtUtc
        varchar Status "CHECK IN"
        rowversion RowVersion
    }
    TransactionLines {
        bigint TransactionLineId PK
        bigint CounterTransactionId FK "CASCADE"
        varchar ProductCode FK "null for services"
        nvarchar Description
        int Quantity "CHECK > 0"
        decimal UnitPrice "price at sale"
    }
    Payments {
        bigint CounterTransactionId PK "and FK CASCADE"
        varchar PaymentMethod "CHECK IN"
        decimal Amount "CHECK > 0"
    }
    MoneyOrders {
        int MoneyOrderId PK
        varchar MoneyOrderCode UK
        varchar BranchCode FK
        decimal Amount "CHECK > 0"
        decimal Fee "CHECK >= 0"
        varchar TransactionContextCode "no FK"
    }
    IdentityVerifications {
        int IdentityVerificationId PK
        int MoneyOrderId FK "unique, CASCADE"
        varchar MaskedDocumentReference "varchar 8, CHECK starts ****"
        varchar Outcome "CHECK IN"
    }
    AuditEntries {
        bigint AuditEntryId PK
        datetime2 OccurredAtUtc
        varchar StaffCode "no FK"
        varchar Controller
        varchar Action
        int StatusCode "CHECK 100-599"
        varchar Outcome "CHECK IN"
    }
    DataChanges {
        bigint DataChangeId PK
        datetime2 OccurredAtUtc
        varchar StaffCode "no FK"
        varchar BranchCode "no FK"
        varchar TableName
        nvarchar RecordKey "business key"
        varchar Operation "CHECK IN"
        nvarchar ChangesJson "CHECK ISJSON"
        varchar CorrelationId
    }
    SecurityEvents {
        bigint SecurityEventId PK
        datetime2 OccurredAtUtc
        varchar EventType "CHECK IN"
        varchar StaffCode "no FK, null if unknown"
        nvarchar Path "no query string"
        int StatusCode "CHECK 100-599"
        nvarchar Detail "fixed reason"
        varchar CorrelationId
    }
```

The three audit tables have no relationships; they must outlive the rows they mention ([ADR 0024](docs/adr/0024-complete-audit-trail-and-audit-log-screen.md)).

**Columns every table has (left out of the diagram):**
- `CreatedAtUtc` (`DEFAULT SYSUTCDATETIME()`), `CreatedBy` (`DEFAULT 'system'`) and `ModifiedAtUtc`, stamped by `AuditColumnsInterceptor` from the signed-in staff member.
- Money is `decimal(18,2)`, points in time are UTC `datetime2(3)`, codes are `varchar`, names are `nvarchar`.

**Constraints and delete behaviours:**
- The keys, the 26 CHECK constraints and every delete behaviour are explained in [ADR 0013](docs/adr/0013-schema-design-and-delete-behaviours.md).
- In short, only a sale's lines and payment, and a money order's verification, cascade. Everything else is `NO ACTION`, because history must not disappear with its branch, product or staff member.

**Schema script:** the generated script is [`database/ApexPostDb.idempotent.sql`](database/ApexPostDb.idempotent.sql) (`dotnet ef migrations script --idempotent`).

### Normalisation: three anomalies the design prevents

The tables are in third normal form. Each fact is stored once, in the table whose key it depends on. That design prevents these anomalies:

1. **Update anomaly (prevented by 3NF, no transitive dependency).**
   - A staff member's role name depends on the role, not on the staff member. `Staff` therefore holds only `RoleId`, and the name lives once in `Roles`.
   - Likewise, a category's name lives once in `ProductCategories`, and a branch's name and region once in `Branches`.
   - Renaming a role, category or branch changes one row. With the name copied into every staff, product or sale row, a rename that missed some rows would leave the database contradicting itself.
2. **Insertion anomaly (prevented by keeping independent facts in their own tables).**
   - Zones and their rates are their own tables, so a new destination zone and its prices can be set up before the first parcel goes there.
   - A product exists in `Products` before any branch stocks it.
   - If rates were stored on shipments, or products only as stock rows, they could not be recorded until their first use.
3. **Deletion anomaly (prevented by 2NF, no partial dependency).**
   - `BranchStock` is keyed by `(BranchCode, ProductCode)` and holds only what depends on that pair: the quantity. The product's SKU, name, category and price depend on the product alone, so they live in `Products`.
   - Removing a branch's last stock row for a product therefore cannot remove the product from the catalogue.

**Two copies are deliberate**, because they are historical facts rather than repeated reference data:
- **`TransactionLines.UnitPrice` and `Description`** are what the customer was charged. A later catalogue price change must not rewrite past receipts.
- **The sale's `Subtotal` and `Tax`** are fixed at payment.

## Persistence with EF Core 10

### Mapping

- **`ApexPostDbContext`** has one `DbSet` per aggregate root. It applies one `IEntityTypeConfiguration` class per entity (`Persistence/Configurations`), using the Fluent API only.
- **Domain entities are mapped directly** ([ADR 0016](docs/adr/0016-domain-and-persistence-model-separation.md)):
  - **Value converters** for the codes, `Money`, `Sku` and `ParcelWeight`, and `DateTimeOffset` → UTC.
  - **Owned types:** `ParcelDimensions` in the shipment row; `TransactionLines` and `Payments` in their own tables.
  - **A complex property** for `Product.UnitPrice`, so it can be updated with `ExecuteUpdateAsync`.
  - **Shadow properties** for the surrogate keys, the `RowVersion` columns and the audit columns.
  - **Private constructors** so EF Core can materialise the entities.
- **Money orders have their own persistence model.** `MoneyOrderEntity` and `IdentityVerificationEntity`, with `MoneyOrderMapper`, make sure only a masked document reference can be stored or read back.
- **`AuditColumnsInterceptor`** stamps `CreatedAtUtc`, `CreatedBy` and `ModifiedAtUtc` on every `SaveChanges`, using `ICurrentStaffContext`.
- **`DataChangeAuditInterceptor`** adds a `DataChanges` row for every inserted, updated or deleted row to the same `SaveChanges`, with the business key and the old and new values of the changed columns. The password hash is recorded only as `(hidden)` ([ADR 0024](docs/adr/0024-complete-audit-trail-and-audit-log-screen.md)). It is registered before `AuditColumnsInterceptor`, and it skips the audit columns that interceptor sets.

### Migrations

| Migration | Contents |
|---|---|
| `InitialCreate` | 17 tables, keys, alternate keys, CHECK and DEFAULT constraints, FK indexes; roles and the `GENERAL` category seeded with `HasData` |
| `AddStoredProcedures` | Deploys the three `CREATE OR ALTER` procedures, with the text they shipped kept in the migration ([ADR 0012](docs/adr/0012-stored-procedures-for-reports-and-stock-adjustment.md)) |
| `AddWorkloadIndexes` | The five workload indexes, added after the baseline measurements ([ADR 0014](docs/adr/0014-index-choices-from-execution-plan-evidence.md)) |
| `RedeployDailyBranchSales` | Fixes `usp_DailyBranchSales`'s cardinality misestimate; `Down` restores the previous body |
| `RequirePositivePaymentAmount` | `CK_Payments_Amount` becomes `[Amount] > 0`, as the brief requires |
| `AdjustStockRequiresBranchManager` | `usp_AdjustStock` accepts only an active Branch Manager of the branch; `Down` restores the previous body |
| `AddBranchSalesForPeriod` | Adds `usp_BranchSalesForPeriod`, sales per day for a from-to period; `Down` drops it |
| `AddAuditTrail` | Adds `DataChanges` and `SecurityEvents` with their CHECKs, plus the eleven audit-screen indexes on the three audit tables; `Down` drops them ([ADR 0024](docs/adr/0024-complete-audit-trail-and-audit-log-screen.md)) |
| `AddShipmentTracking` (Week 4) | Adds `TrackedShipments` and `TrackingScans` for the tracking API, with their keys, CHECKs, `rowversion` and indexes; no existing table changes; `Down` drops them ([ADR 0025](docs/adr/0025-tracked-shipments-beside-counter-shipments.md)) |
| `AddIntakes` (Week 10) | Adds `Intakes`, the parcels received at a counter, with its key, CHECKs, index and a foreign key to `TrackedShipments` that refuses a delete; no existing table changes; `Down` drops it |
| `AddIdempotencyKeys` (Week 10) | Adds `IdempotencyKeys`: the key, device and first response of each POST or PATCH that was handled once, with a unique key and two CHECKs; `Down` drops it |

- **Migrations are immutable snapshots.** A migration that deploys a procedure keeps the exact text it deployed, so replaying it on a new database always gives the same result. The `.sql` files hold the current version. `StoredProcedureMigrationTests` and `StoredProcedureTests` check both rules: the migrations keep their shipped text, and the migrated database runs exactly the files in source control.

- **Review before applying.** Every migration was reviewed before it was applied. `database/ApexPostDb.idempotent.sql` is regenerated each time and verified by running it twice on an empty database.
- **The application never creates or migrates the schema.** There is no `EnsureCreated()`; see the README for `dotnet ef database update`.
- **Demo data** for Development comes from `DemoDataSeeder`:
  - 5 branches, 20 staff, 30 products in 3 categories, 10 zones with 60 rates, and 240 sales over 60 days, with their shipments, money orders and verifications.
  - It runs only on an empty, fully migrated database and saves everything in one `SaveChanges`.

## Data access patterns

### Commands: repositories and the unit of work

[ADR 0015](docs/adr/0015-repository-and-unit-of-work-boundaries.md) explains the boundaries in full. In short:

- **Specific repositories per aggregate** find by business key and **stage** changes (`Add`/`Update`). They never call `SaveChanges` and never return `IQueryable`.
- **`IUnitOfWork.SaveChangesAsync`** commits a use case once.
- **`ExecuteInTransactionAsync`** runs one explicit transaction inside the execution strategy, for use cases that mix `SaveChanges` with a procedure or `ExecuteUpdate`.
- **Database errors become application exceptions:** concurrency conflicts and duplicate keys become `ConflictException`s.
- **Lifetimes:** the `DbContext`, repositories, unit of work and services are **scoped**, so one context serves one request.

### Queries: projection-based read models

- **Interfaces in Application, implementations in Infrastructure.** Dashboard, catalogue, transaction list, staff list, shipping label, money-order verification and reports go through `IBranchQueries`, `ICatalogueQueries`, `ITransactionQueries`, `IStaffQueries`, `IShippingQueries`, `IMoneyOrderQueries`, `IBranchReportQueries` and `IBranchReportPageQueries`. The implementations in Infrastructure read the `DbContext` directly.
- **How they read:** `AsNoTracking()` projections into read-model records, one SQL statement per screen query, aggregation in SQL Server, or one of the stored procedures.
- **The shipping label and money-order verification screens** read through `IShippingQueries` and `IMoneyOrderQueries`. Each is one no-tracking projection (the verification is a `LEFT JOIN`), not a repository load of the aggregate.
- **The reports page runs its four reports in parallel** with `Task.WhenAll`, each on its own short-lived context from `IDbContextFactory<ApexPostDbContext>` ([ADR 0021](docs/adr/0021-parallel-report-reads-with-separate-contexts.md)). The request's scoped context is never shared between threads.
- **Command logging** is on in Development (`Microsoft.EntityFrameworkCore.Database.Command`). Tests count the commands per screen to prove there is no N+1.
- **No `Include` or split queries on read screens.** Projections select exactly the columns shown and never load the owned lines of a list of sales, so nothing needs `Include` or `AsSplitQuery`. Tracked aggregates with their lines are loaded only on the write side, where the domain needs them.
- **`Include` and `AsSplitQuery` on the write side.**
  - `Include` is used once, by `EfMoneyOrderRepository`, to load the tracked money order with its verification for an update.
  - `AsSplitQuery` is not used, because no query can multiply rows. A cartesian explosion needs two or more collection navigations in one query, and no aggregate has two. [ADR 0020](docs/adr/0020-single-or-split-queries.md) measures both forms for a branch's sales with their lines: the single query made 1 round trip and 383 logical reads; the split query made 2 round trips and 471 logical reads. Any future query with two collections must use `AsSplitQuery()`.
  - The sale has one owned collection (its lines) plus a one-to-one payment, and a money order has at most one verification. One joined query therefore returns one row per line at most.

**Query/command separation uses one database.** Reads and writes are separated in code: query services versus repositories plus the unit of work. Both use the same SQL Server database. There is **no separate read database** and no replication; none is needed, and a screen must show what was just committed.

### DTOs and explicit mapping

Every POST binds a **request view model** with validation attributes, and every screen renders a **view model** or an Application read model. Mapping is explicit, layer by layer:

```mermaid
flowchart LR
    Form[HTML form] --> VM[CounterBasketViewModel<br/>Web input model, validated]
    VM -->|controller adds the clerk from the cookie| Cmd[CounterCheckoutRequest<br/>Application command, identifiers only]
    Cmd -->|service prices every line on the server| Entity[CounterTransaction<br/>Domain entity]
    Entity -->|Fluent API mapping| Rows[(CounterTransactions,<br/>TransactionLines, Payments)]
```

- **No input model contains a status, key or audit field.** `Status`, `Id`, `CreatedBy` and similar values posted by an attacker are not bound. The service sets them, or the interceptor and the database do.
- **The same pattern applies to every form:** `StaffFormViewModel` → staff request, `MoneyOrderFormViewModel` → money-order request, `StockAdjustmentViewModel` → `StockAdjustmentRequest`, and so on.
- **Over-posting is proven by integration tests:**
  - `Over_posted_status_identity_and_audit_fields_have_no_effect_on_a_sale`;
  - `Over_posted_activity_password_and_audit_fields_have_no_effect_on_a_staff_edit`.

### Set-based writes and stored procedures

- **Price revision** (`PriceRevisionService` → `ICatalogueBulkUpdates`): one `ExecuteUpdateAsync` statement updates a category's prices without loading products. The setter is `SetProperty(p => p.UnitPrice.Amount, …)`. Because it bypasses `SaveChanges`, it sets `ModifiedAtUtc` itself.
- **Stock adjustment** (`StockAdjustmentService` → `IStockAdjustments` → `usp_AdjustStock`):
  - a first delivery inserts the stock row with `SaveChangesAsync`, then calls the procedure;
  - both run inside one `ExecuteInTransactionAsync`, so a failure in either rolls back both.
- **Reports:** `usp_DailyBranchSales` (one day), `usp_BranchSalesForPeriod` (a from-to period, `OPTION (RECOMPILE)`, PERFORMANCE.md Investigation 4) and `usp_LowStockReport`.
- **Their history is recorded by decorators.** `AuditedCatalogueBulkUpdates` and `AuditedStockAdjustments` wrap the two ports. They write the `DataChanges` rows that `SaveChanges` cannot see, in the same transaction: the old and new price of each repriced product, and the stock quantity with its adjustment row. The inner classes, and the single `UPDATE`, are unchanged (ADR 0024).
- **Calls are always parameterised** (`SqlQuery`/`ExecuteSql` with interpolated values that become parameters). Procedure `THROW` errors become `RuleViolationException`, shown as 400.
- **Least privilege:** the role `apexpost_app` (`database/security/apexpost-app-role.sql`) has no `DELETE` and no DDL, and can only append and read the audit trail ([ADR 0012](docs/adr/0012-stored-procedures-for-reports-and-stock-adjustment.md)).

## Transactions and concurrency

[ADR 0017](docs/adr/0017-optimistic-concurrency-for-stock-and-transactions.md) explains the strategy; the main points:

- **Optimistic concurrency.** `BranchStock` and `CounterTransactions` have a `rowversion`. A stale update affects no row, the whole `SaveChanges` rolls back, and the user gets **409**. Stock never goes negative: the domain refuses it, the CHECK constraint refuses it, and `usp_AdjustStock` checks inside its `UPDATE`.
- **Versions across requests (Week 10).** `TrackedShipments` has a `rowversion` too. The tracking API's v2 gives it to the client, and a status change can send it back, so a change decided offline on an old copy is a 409 with the stored shipment ([API-NOTES.md](API-NOTES.md#row-versions)).
- **Atomic use cases.** A checkout commits the stock decrements, the sale, its lines and its payment in one transaction. A void or refund commits the new status and the returned stock together. There are no compensating writes.
- **Retries and isolation.** The execution strategy (`EnableRetryOnFailure`) retries transient errors, including deadlock victims, by replaying the whole unit. The database runs `READ_COMMITTED_SNAPSHOT`, so readers never wait for writers.
- **Deadlock avoidance:** every writer touches stock rows first, in key order, and transactions are short. See the [blocking demo and deadlock note](sql/README.md).

## Errors and auditing

**Problem Details** ([ADR 0018](docs/adr/0018-exceptions-to-problem-details-status-codes.md)):
- `ConflictException` (concurrency, duplicate key) → 409.
- `NotFoundException` → 404.
- `RuleViolationException`, and `ArgumentException`/`InvalidOperationException` thrown by Domain or Application code, directly or through a guard helper such as `ArgumentException.ThrowIfNullOrWhiteSpace`, → 400, with the business message. The same types thrown inside a .NET method that business code called (an index out of range, a modified collection) are bugs: 500 without details. Exception types Application declares are 400 by type, and the rule also holds when the JIT inlines business code into a controller (ADR 0018).
- Anything else → 500, with no detail.
- MVC forms catch only the exceptions this mapping recognises and show its message, with status 409 for conflicts. Framework `InvalidOperationException`s are never shown. A refused void or refund redisplays the Manage page with the reason and its status code.

**Audit** ([ADR 0011](docs/adr/0011-audit-store-outside-the-unit-of-work.md)):
- **What is recorded:** `AuditResourceFilter` records every MVC request: staff, role, branch, controller and action, allow-listed route IDs, status, duration, correlation ID and outcome. It never records bodies, arguments or headers.
- **Correct status:** as a resource filter it runs after the result, so the status is the one the client received, including redirects, `Forbid`, 409 pages and mapped exceptions.
- **Separate commit:** `EfAuditStore` appends each record with its own short-lived context. An audit write can neither commit a failed business change nor undo a committed one.

**The complete trail** ([ADR 0024](docs/adr/0024-complete-audit-trail-and-audit-log-screen.md)):
- **Data changes:** `DataChanges` records the old and new values of every changed row, in the business transaction.
- **Security events:** `SecurityEvents` records sign-ins (with a fixed failure reason), sign-outs, 403s and Access Denied redirects, refused API keys and IPs, rate limits and rejected cookies.
- **Application log:** every record also goes to `ILogger` under `ApexPost.Audit`; data changes are logged with column names only.
- **The Audit log screen** reads all three:
  - Auditors and Administrators see every branch;
  - Branch Managers see their own branch, without security events;
  - Counter Clerks get 403.

## Domain model

### Value objects and entities

| Type | Rules it owns |
|---|---|
| `BranchCode`, `StaffId`, `ProductId`, `ZoneCode`, `Sku`, `CounterTransactionId`, … | Required, trimmed, upper-case codes; value equality |
| `Money` | Non-negative decimal; `RoundedToCents` is the one rounding rule |
| `ParcelWeight`, `ParcelDimensions` | Positive; weight at most `ParcelWeight.MaximumKilograms` (30 kg, mirrored in CHECK constraints) |
| `MaskedIdentityDocumentReference` | Only `****` plus at most four characters; a full document number cannot be represented |
| `Branch`, `Counter` | Open/close; name, region and hours validated through C# 14 `field` setters |
| `StaffMember` | Role, home branch, active flag; `CanProcessTransactionsAt(branch)`; PBKDF2 hash |
| `Product`, `ProductCategory` | Price, SKU, category |
| `BranchInventoryItem` | `AddStock`, `RemoveStock` (never below zero), `Adjust` (returns a `StockAdjustment` with reason and staff) |
| `Shipment` | Origin, destination zone, weight, dimensions, type, service level, billing transaction ID |
| `MoneyOrder` | Amount > 0, policy fee, `RequiresVerification(threshold)`, `RecordIdentityVerification`, `IsClearedForPayment` |
| `CounterTransaction` | Lines, totals, payment; state machine below |

```mermaid
stateDiagram-v2
    [*] --> Open
    Open --> Paid: checkout
    Open --> Voided: assigned active Branch Manager + reason
    Paid --> Voided: assigned active Branch Manager + reason (stock returned)
    Paid --> Refunded: assigned active Branch Manager + reason (stock returned)
    Voided --> [*]
    Refunded --> [*]
```

### Pricing, shipping and money orders

- **Every price is decided on the server** ([ADR 0009](docs/adr/0009-server-side-pricing-and-separate-identity-verification.md)). The basket carries identifiers only:
  - **Retail lines** use the catalogue price.
  - **Shipment lines** use `ShippingPriceCalculator` over the rate table. The calculator needs exactly one matching rate and a weight within that rate's maximum.
  - **Money-order lines** use the policy fee (flat fee plus a percentage, from configuration).
- **The rate table is cached** process-wide (`ShippingRateCache`). `IShippingRateProvider` returns a `ValueTask`, which completes synchronously on a cache hit.
- **Identity verification is a separate step.**
  - The clerk issues the order, which is pending. Then the clerk records the document presented, and `IIdentityVerifier` (simulated) decides the outcome.
  - Only the masked reference is stored.
  - Checkout refuses a high-value order unless it was verified for the same transaction.

## HTTP pipeline and security

```mermaid
flowchart TD
    Request --> Correlation[Correlation ID: validate or generate, echo]
    Correlation --> Timing[Request timing and logging]
    Timing --> Errors[Problem Details exception boundary]
    Errors --> Headers[Security headers]
    Headers --> HTTPS[HSTS outside Development, HTTPS redirect]
    HTTPS --> Routing[Endpoint routing]
    Routing --> Maintenance[Maintenance mode; /health bypass]
    Maintenance --> CORS[Partner widget CORS]
    CORS --> Limits[Rate limits: login per IP; integration per verified partner, wrong keys per IP]
    Limits --> ApiKey[Integration API key]
    ApiKey --> IP[IP allowlist for admin screens and integration]
    IP --> Cookie[Cookie authentication, staff re-checked against the database]
    Cookie --> Authz[Role and same-branch policies]
    Authz --> Mvc[MVC: AuditResourceFilter, ValidationActionFilter, PerformanceActionFilter, action]
```

The order is security-significant ([ADR 0004](docs/adr/0004-order-security-middleware-before-endpoints.md)). Each position, and why it is there:

| # | Component | Why here |
|---|---|---|
| 1 | Correlation ID | First, so every later log line, error body and audit row carries the ID. An incoming `X-Correlation-Id` is reused only if it is short and safe; otherwise a new one is generated |
| 2 | Request timing and logging | Wraps the exception boundary, so failed requests are timed and logged too |
| 3 | Problem Details exception boundary | Before anything that can throw, so no stack trace or framework message reaches a client. A client that hangs up is logged as 499, with no response body |
| 4 | Security headers | Registered before any middleware that can short-circuit, so 401, 403, 429 and 503 responses carry them as well |
| 5 | HSTS and HTTPS redirect | Before routing, so no endpoint ever runs over plain HTTP outside Development |
| 6 | Routing | The controls after it read endpoint metadata (`[RequireIntegrationApiKey]`, `[RequireIpAllowlist]`, `[EnableRateLimiting]`, `[EnableCors]`), which exists only once an endpoint is selected |
| 7 | Maintenance mode | Turns everything away with 503 and `Retry-After` before any work, except `/health`, which the hosting platform still needs |
| 8 | CORS | Answers the partner widget's preflight before the key check: a browser never sends the key on a preflight |
| 9 | Rate limits | Before the key check, so key guessing is limited. The integration budget belongs to the partner its key proves, never to a header the caller chooses (`X-Partner-Id`). A missing or wrong key spends a small budget for its client IP (10 a minute), not the partner's (60 a minute). Sign-in allows 5 posts a minute per IP |
| 10 | Integration API key | Before the IP allowlist and authentication, because the partner is authenticated by its key, not by a cookie. Compared in constant time; the key is never logged |
| 11 | IP allowlist | For the admin screens and the integration endpoint. It uses the direct connection address; behind a proxy, trusted forwarded headers come first |
| 12 | Cookie authentication | Re-checks the staff member against the database on every request, so a deactivated or moved staff member loses access at once |
| 13 | Authorization | Role and same-branch policies. The services still check every business rule; the policies only reduce what reaches them |
| 14 | MVC filters, then the action | Audit, validation and timing around the action (below) |

Authentication and the other controls are described in [docs/security.md](docs/security.md):
- PBKDF2 passwords on staff rows;
- cookie claims re-validated against the `Staff` table on every request;
- `BranchManagerOnly` and `SameBranchOnly` policies;
- antiforgery on every form;
- the connection string from user-secrets;
- masked identity documents;
- the least-privilege database role.

### MVC filters

| Filter | Kind and order | Job |
|---|---|---|
| `AuditResourceFilter` | Resource filter, outermost (-2000) | One safe audit record per MVC request, with the status the client received |
| `ValidationActionFilter` | Action filter (-1000) | Invalid model: re-render the MVC view with the bound model, or `400 ValidationProblemDetails` for `[InvalidModelResponse]` actions and API controllers |
| `PerformanceActionFilter` | Action filter (1000) | Warns when an action exceeds `ApexPost:Performance:WarningThresholdMilliseconds` |

**Why each concern is a filter or a middleware:**

| Concern | Built as | Why |
|---|---|---|
| Audit of each MVC action, with its outcome | Resource filter | Only a filter knows the controller, action, route values and the result. As a resource filter it sees the final status, after redirects, `Forbid` and mapped exceptions |
| Invalid-model response | Action filter | It must choose between re-rendering the MVC view with the bound model and a `400 ValidationProblemDetails`. Middleware has neither the model state nor the view |
| Slow-action warning | Action filter | It measures the action itself and names it. The whole request's time is the logging middleware's job |
| Correlation ID, security headers, HTTPS, exception boundary | Middleware | They apply to every request: static files, `/health`, the integration endpoint and requests that never reach MVC |
| Maintenance, CORS, rate limits, API key, IP allowlist | Middleware | They must stop a request before model binding or any action code runs, and they read only endpoint metadata |
| Authentication and authorization | Middleware (built-in) | The principal must exist before any filter or action reads it |

### Threats and mitigations

| Threat | Mitigation | What remains |
|---|---|---|
| Password guessing | PBKDF2-SHA256 hash per staff row; the same cost for an unknown staff ID; one generic message; 5 sign-in posts a minute per IP, then 429 (recorded as a security event) | No account lockout or MFA |
| API key guessing or leak | Key in user-secrets; constant-time comparison; never logged or audited; wrong keys limited to 10 a minute per IP, without spending the partner's budget | One long-lived shared key; no rotation |
| Price, fee or verification tampering | The basket carries identifiers only; prices, fees and verification outcomes are decided on the server ([ADR 0009](docs/adr/0009-server-side-pricing-and-separate-identity-verification.md)) | The identity verifier is simulated |
| Cross-branch or cross-role access | Cookie claims re-checked against the `Staff` table on every request; role and same-branch policies; the services check the branch again (for example, the shipping label) | No distributed session revocation |
| Over-posting | View models and request DTOs; nothing binds to an entity (two tests) | — |
| SQL injection | EF Core parameters; procedures with static SQL only | — |
| Sensitive data in logs or audit | Masked identity documents; the audit filter keeps allow-listed route IDs only; passwords show as `(hidden)` in the data history | The audit tables are append-only for the app's role, but a DBA can still change them |
| Error details leaking | Problem Details with a generic message for 500; security headers on every response | Behind a proxy, forwarded headers must be configured |
| Lost or conflicting writes | `rowversion` optimistic concurrency and one transaction per use case ([ADR 0017](docs/adr/0017-optimistic-concurrency-for-stock-and-transactions.md)) | — |

## User interface

The screens are server-rendered Razor views on Bootstrap 5.3. There is no client framework and no extra package ([ADR 0023](docs/adr/0023-application-shell-and-theme-under-the-strict-csp.md)).

| Part | Where | What it does |
|---|---|---|
| Application shell | `Views/Shared/_Layout.cshtml` | Left sidebar with grouped navigation, collapsing to an off-canvas menu on phones. Top bar with a breadcrumb, home-branch chip, role and Sign out. Skip link to the main content |
| Role-aware menu | `_Layout.cshtml` | Shows only the entries whose controller admits the role, and marks the current one with `aria-current="page"`. The server still enforces every rule |
| Branch picker | `Views/Shared/_BranchPicker.cshtml`, `ReferenceDataLookup.ViewableBranchesAsync` | A dropdown for roles that may view every branch (administrators, auditors). For a single-branch role, the home branch as fixed text with a hidden `branchCode`. This mirrors `SameBranchOnly` |
| Reference-data dropdowns | `ReferenceDataLookup` | Counters, products, zones and enums come from the query services, so users pick stored values. Enum labels are readable ("Counter Clerk"), and option values are unchanged |
| Report period | `Views/Reports/Index.cshtml`, `ReportsController` | From and To date pickers, plus quick links (today, last 7 or 30 days, this month). One day runs `usp_DailyBranchSales`; a longer period runs `usp_BranchSalesForPeriod` and adds a "Sales by day" table. A reversed or longer-than-366-day period is shown as a message with a 400. The earlier `?day=` link still works |
| Opening-hours pickers | `Views/BranchAdmin/_BranchFields.cshtml`, `OpeningHoursSchedule` | Time pickers for Monday to Friday, Saturday and Sunday. The server writes them as the stored text ("Mon-Fri 08:30-17:30; Sat 09:00-12:30"), so the domain and the schema are unchanged. Editing reads the text back into the pickers, and hours in any other format are kept unless new times are picked |
| Low-stock badge | `Views/Catalogue/Index.cshtml`, `.badge-low-stock` | Only the badge is highlighted; the row keeps the list colours |
| Audit log | `Views/AuditLog/`, `AuditLogController`, `.audit-*` in `site.css` | Tabs for requests, data changes (old value struck through, new value highlighted) and security events. Filters, paging, CSV export and a per-request trace. The shell, colours and icon sprite are the same as every other screen. Shown in the menu to Auditors, Administrators and Branch Managers only |
| Icons | `Views/Shared/_Icons.cshtml` | One inline SVG sprite (`<symbol>` + `<use>`); no icon font or CDN |
| Theme and watermark | `wwwroot/css/site.css`, `wwwroot/img/logo-watermark.svg` | About 50% yellow (surfaces), 30% red (actions and the current place) and 20% black (text, footer). List tables in a slate palette. The logo is drawn as a fixed watermark |

Everything works under the strict CSP (`script-src 'self'; style-src 'self'`). The theme is one same-origin stylesheet, the icons are markup, and the watermark is a same-origin image. A test scans every view for inline script or style.

## Performance

Measured on a 200,000-sale data set, the five workload indexes cut the per-branch screens and reports by one to three orders of magnitude in logical reads. Two examples: the dashboard went from 6,126 to 20 logical reads, and the daily sales report from 20,885 to 371. The cost is about 23 MB of index storage and about 30% more transaction log. The non-SARGable rewrite, the estimated-vs-actual and parameter-sensitivity investigations, and the generated SQL are in [PERFORMANCE.md](PERFORMANCE.md).

## C# features where they solve a problem

| Feature | Where | Problem it solves |
|---|---|---|
| Records and value objects | `Money`, codes, `ParcelWeight`, request and read-model records | Invalid values cannot be constructed; read models are immutable |
| C# 14 extension members | `MoneyExtensions` (`RoundedToCents`, `Total`), `CounterTransactionExtensions` | One rounding rule; basket totals read as properties |
| `field` keyword | `Branch`, `StaffMember` setters | Validation in setters without hand-written backing fields |
| Pattern matching | `ExceptionProblemMapping`, `NotificationEventObserver`, `ShippingPriceCalculator` | One readable decision table per concern |
| Generics | `IUnitOfWork.ExecuteInTransactionAsync<TResult>`, `Staging.EnsureTracked<TEntity>`, `RequestValidator.Validate<TRequest>` | One transaction wrapper and one validator for every type |
| Delegates (`Func`) | `MoneyOrderPolicy` fee rule; the operation passed to `ExecuteInTransactionAsync` | Fee rule configured in the composition root; the unit of work owns the transaction boundary |
| Events and observers | `TransactionCompleted`, `TransactionVoided`, `TransactionRefunded`, `StockLow`, `MoneyOrderIssued`, `IEventPublisher` | Notifications are added without touching workflows; raised only after the commit |
| Custom attributes + cached reflection | `NotBlankAttribute` with `RequestValidator`; endpoint metadata such as `RequireIpAllowlist` | Declarative rules; reflection once per type |
| async/await + `CancellationToken` | Controller → service → repository → EF Core | No blocking I/O; no `.Result`, `.Wait()` or `Thread.Sleep` anywhere |
| `ValueTask` + cache | `EfShippingRateProvider` with `ShippingRateCache` | Cache hits complete synchronously |
| Timeout + `SemaphoreSlim` | `ParcelStatusService` and the simulated courier client | A slow courier degrades to "Unavailable"; bounded concurrent lookups |

## SOLID mapping

| Principle | Where | Why it applies |
|---|---|---|
| Single responsibility | Repositories only stage; `EfUnitOfWork` only commits and translates errors; query services only read; `AuditColumnsInterceptor` only stamps audit columns; controllers only translate HTTP | Each class changes for one reason; a change to commit behaviour touches one class |
| Open/closed | `IStockAdjustments`, `ICatalogueBulkUpdates`, `IShippingRateProvider`, `IAuditStore`, `IEventObserver` | Swapping the JSON adapters for EF Core, or a LINQ report for a procedure, did not change the services that use them. The audit trail wraps the two set-based ports in decorators, so neither the services nor the inner adapters changed |
| Liskov substitution | EF repositories and the in-memory fakes; `EfUnitOfWork` and `SpyUnitOfWork` | Application tests run the services against fakes, and the Week 2 web workflow tests run the same services against SQL Server |
| Interface segregation | Separate repository per aggregate; `IUnitOfWork` separate from repositories; query interfaces per screen area; `IAuditStore` with append and read only | Consumers depend only on what they call; no "god repository" |
| Dependency inversion | Application defines every port; Infrastructure implements them; `Program.cs` binds them | Business code does not reference EF Core, SQL Server or ASP.NET Core |

## Dependency injection lifetimes

| Lifetime | Registrations | Why |
|---|---|---|
| Scoped | `ApexPostDbContext`, `AuditColumnsInterceptor`, `DataChangeAuditInterceptor`, `ICurrentStaffContext`, `ICorrelationContext`, every repository, `IUnitOfWork`, query services (including `IAuditLogQueries`), `IStockAdjustments`, `ICatalogueBulkUpdates` and their inner adapters, `EfShippingRateProvider`, `IAuditStore`, `ISecurityEventStore`, `SecurityEventRecorder`, application services (including `AuditLogService`), `DemoDataSeeder`, MVC filters | One `DbContext` per request, shared by the repositories and the unit of work of that request; nothing scoped is captured by a singleton |
| Singleton | `ShippingRateCache`, policies and options, `IPasswordHasher`, event publisher and observers, notification sender, simulated verifier and courier client, `TimeProvider`, `AuditTrailLogger` | Stateless or process-wide state that holds no `DbContext` |
| Hosted service | `DemoDataSeedHostedService` | Creates its own scope for the seeder at startup, in Development only |

## Tests

Since Week 5 the tests are organised by level of the test pyramid ([TESTING-STRATEGY.md](TESTING-STRATEGY.md)). `ApexPost.UnitTests` holds everything that needs no real dependency: the former Domain and Application test projects and the pure classes from the others. Each integration project boots one real dependency. The Week 2 and 3 projects map as follows:

| Project | Uses | Covers |
|---|---|---|
| `ApexPost.UnitTests` (`Domain/`) | No database | Value objects, entities, state transitions (Week 2 tests unchanged) |
| `ApexPost.UnitTests` (`Application/`) | Fakes + `SpyUnitOfWork` | Workflows commit once, or never on failure; pricing; stock adjustment; price revision |
| `ApexPost.Infrastructure.IntegrationTests` | A disposable SQL Server database per run (`ApexPostDb_Test_<guid>`), built by the migrations | Mapping; rollback; concurrency; procedures; audit store; data-change history and audit-log queries; query shape and N+1; generated SQL; index definitions |
| `ApexPost.Web.IntegrationTests` | `WebApplicationFactory` + a disposable database | Sales persist; voids need a manager; report totals; Problem Details; over-posting; security pipeline; audit statuses; security events; Audit log access by role; role-aware menu and branch picker |

A guard refuses to run tests against any database whose name is not a test database. See [docs/testing.md](docs/testing.md).

## Architecture decision records

| ADR | Decision | Status |
|---|---|---|
| [0001](docs/adr/0001-layered-project-dependencies.md) | Layered project dependencies | Accepted |
| [0002](docs/adr/0002-json-persistence-and-same-process-locking.md) | JSON persistence with same-process locking | Superseded by 0013, 0015, 0017 |
| [0003](docs/adr/0003-local-cookie-authentication.md) | Local cookie authentication | Accepted |
| [0004](docs/adr/0004-order-security-middleware-before-endpoints.md) | Security middleware order | Accepted |
| [0005](docs/adr/0005-mvc-action-audit-with-json-store.md) | MVC audit with a JSON store | Partly superseded by 0011 |
| [0006](docs/adr/0006-parallelize-only-independent-checkout-reads.md) | Parallel checkout reads | Superseded by 0017; parallel reads return for reports in 0021 |
| [0007](docs/adr/0007-complete-compensation-after-cancellation.md) | Compensation after cancellation | Superseded by 0017 |
| [0008](docs/adr/0008-greenfield-solution-instead-of-week-one-refactor.md) | New solution instead of refactoring Week 1 | Accepted |
| [0009](docs/adr/0009-server-side-pricing-and-separate-identity-verification.md) | Server-side pricing, separate identity verification | Accepted |
| [0010](docs/adr/0010-pbkdf2-staff-passwords-and-development-seed.md) | PBKDF2 passwords and the Development seed | Accepted (the seed now fills SQL Server) |
| [0011](docs/adr/0011-audit-store-outside-the-unit-of-work.md) | **How the audit store interacts with the unit of work** | Accepted |
| [0012](docs/adr/0012-stored-procedures-for-reports-and-stock-adjustment.md) | **Which operations are stored procedures, and why** | Accepted |
| [0013](docs/adr/0013-schema-design-and-delete-behaviours.md) | **Schema design and delete behaviours** | Accepted |
| [0014](docs/adr/0014-index-choices-from-execution-plan-evidence.md) | **Index choices backed by execution-plan evidence** | Accepted |
| [0015](docs/adr/0015-repository-and-unit-of-work-boundaries.md) | **Repository and unit-of-work boundaries; where direct DbContext projections are acceptable** | Accepted |
| [0016](docs/adr/0016-domain-and-persistence-model-separation.md) | **Where domain and persistence models are separated** | Accepted |
| [0017](docs/adr/0017-optimistic-concurrency-for-stock-and-transactions.md) | **Concurrency strategy for stock and transactions** | Accepted |
| [0018](docs/adr/0018-exceptions-to-problem-details-status-codes.md) | Exceptions to 409/404/400 Problem Details | Accepted |
| [0019](docs/adr/0019-security-pin-for-a-transitive-package.md) | Security pin for a transitive package outside the allowed list | Accepted (trainer approved, 2 November 2026) |
| [0020](docs/adr/0020-single-or-split-queries.md) | Single queries by default; split queries only for several collections (measured) | Accepted |
| [0021](docs/adr/0021-parallel-report-reads-with-separate-contexts.md) | Parallel report reads with `Task.WhenAll`, one `DbContext` per report | Accepted |
| [0022](docs/adr/0022-week-2-business-rule-tests-in-week-3.md) | How the Week 2 business-rule tests carry into Week 3 | Accepted |
| [0023](docs/adr/0023-application-shell-and-theme-under-the-strict-csp.md) | Application shell, role-aware navigation and theme under the strict CSP | Accepted |
| [0024](docs/adr/0024-complete-audit-trail-and-audit-log-screen.md) | A complete audit trail (data changes, security events, `ApexPost.Audit` log) and an Audit log screen by role | Accepted |
| [0025](docs/adr/0025-tracked-shipments-beside-counter-shipments.md) | Tracked shipments (tracking API) as a new aggregate beside the counter's `Shipment`; additive migration only | Accepted |
| [0026](docs/adr/0026-api-errors-by-exception-type.md) | The tracking API maps errors to 400/404/409/500 by exception type only | Accepted |
| [0027](docs/adr/0027-url-segment-api-versioning-with-sunset.md) | The tracking API is versioned by URL segment (v1 deprecated with a published sunset, v2 current); both versions share one service | Accepted |
| [0028](docs/adr/0028-openapi-contracts-and-generated-client.md) | One built-in OpenAPI generator; the documents are committed contracts checked by a test; the C# client is generated from `contracts/v2.json` by NSwag | Accepted |
| [0029](docs/adr/0029-courier-app-as-console-program.md) | The courier app is a console program on the Generic Host, with stand-ins for SecureStorage and ConnectivityChanged; no MAUI head yet | Accepted |
| [0030](docs/adr/0030-api-security-tokens-roles-and-partner-keys.md) | The tracking API is secure by default: JWT bearer tokens from configuration, roles per action, a courierId filter, a partner API key endpoint filter, HTTPS and HSTS | Accepted |
| [0031](docs/adr/0031-courier-sync-through-one-resilient-client.md) | The courier app syncs through one typed client with retry, circuit breaker and timeouts; only transient failures of safe requests are retried; a lost answer leaves scans Pending | Accepted |
| [0032](docs/adr/0032-courier-core-library-for-every-app-head.md) | The courier app's logic (typed client, resilience, uploader, automatic sync, session) is the class library `ApexPost.Courier.Core`; each app head adds only its screens, token store and network status | Accepted |

Week 3 added thirteen ADRs (0011–0023). The seven the brief requires are in bold. ADR 0024 answers the final review's remark that auditing was not visible anywhere. Week 4 added ADRs 0025 and 0026 for the tracking API ([API-NOTES.md](API-NOTES.md)), 0027 and 0028 for its versions, documentation and generated client ([VERSIONING.md](VERSIONING.md)), and 0029–0031 for its security and the courier app ([SECURITY.md](SECURITY.md), [RESILIENCE.md](RESILIENCE.md)). Week 5 added ADR 0032, which moves the courier app's logic into a library the future MAUI app will share ([TESTING-STRATEGY.md](TESTING-STRATEGY.md)).

## Known limitations

- **The request and security audit are best-effort.** A crash between the business commit and the request's audit insert loses that record (ADR 0011). The data-change history does not have this gap: it commits with the change (ADR 0024).
- **Audit rows are kept forever.** Nothing deletes them, and the history adds about 7 KB of log per one-line sale (PERFORMANCE.md). Retention or partitioning is a deployment decision.
- **Simulated services.** Notifications are log entries. Identity verification and courier tracking are simulated. There is no payment processing, MFA, account lockout or password rotation.
- **IP allowlist and proxies.** The allowlist uses the direct connection address. Behind a reverse proxy, trusted forwarded headers must be configured first.
- **Applying the index migration.** It blocks writes on the indexed tables while the indexes build. Apply it in a quiet period, or with online index creation where the edition supports it (PERFORMANCE.md).
