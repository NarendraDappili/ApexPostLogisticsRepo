using ApexPost.Application.Abstractions;
using ApexPost.Domain.Entities;
using ApexPost.Domain.ValueObjects;
using ApexPost.Infrastructure.Idempotency;
using ApexPost.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Infrastructure.IntegrationTests.Sql;

/// <summary>Week 10, OF5: a change and its Idempotency-Key are saved together or not at all.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class IdempotencyStoreTests(SqlServerTestDatabase database)
{
    // TrackingPersistenceTests counts up from 10 million in the same database.
    private static int _nextNumber = 20_000_000;
    private static readonly IdempotentResponse Created = new(201, "application/json", null, "{}");

    [Fact]
    public async Task A_success_is_kept_and_a_repeat_does_not_run_again()
    {
        var (number, request) = (NextNumber(), Request());

        Assert.Null(await RunAsync(request, db => AddAsync(db, number, Created)));
        var repeat = await RunAsync(request, _ => throw new InvalidOperationException("A repeat must not run."));

        Assert.Equal(Created, repeat);
        Assert.True(await ExistsAsync(number));
    }

    // The server stops after the change was saved and before its key was.
    [Fact]
    public async Task A_crash_after_the_change_undoes_it_and_the_key_can_be_used_again()
    {
        var (number, request) = (NextNumber(), Request());

        await Assert.ThrowsAsync<IOException>(() => RunAsync(request, async db =>
        {
            await AddAsync(db, number, Created);
            throw new IOException("The server stopped.");
        }));
        Assert.False(await ExistsAsync(number));

        Assert.Null(await RunAsync(request, db => AddAsync(db, number, Created)));
        Assert.True(await ExistsAsync(number));
    }

    [Fact]
    public async Task A_failed_response_undoes_what_was_saved_and_keeps_no_key()
    {
        var (number, request) = (NextNumber(), Request());

        Assert.Null(await RunAsync(request, db => AddAsync(db, number, response: null)));

        Assert.False(await ExistsAsync(number));
        await using var db = database.CreateContext();
        Assert.False(await db.IdempotencyKeys.AnyAsync(row => row.Key == request.Key));
    }

    // The context retries a lost connection by itself. Half a request must not be run twice, so here it does not.
    [Fact]
    public async Task It_works_with_the_retrying_connection_of_the_api()
    {
        var (number, request) = (NextNumber(), Request());
        await using var db = new ApexPostDbContext(new DbContextOptionsBuilder<ApexPostDbContext>().UseSqlServer(database.ConnectionString, sql => sql.EnableRetryOnFailure()).Options);

        Assert.Null(await new EfIdempotencyStore(db).RunOnceAsync(request, () => AddAsync(db, number, Created)));

        Assert.True(await ExistsAsync(number));
    }

    [Theory]
    [InlineData("PUT", 201, "CK_IdempotencyKeys_HttpMethod")]
    [InlineData("POST", 404, "CK_IdempotencyKeys_StatusCode")]
    public async Task The_database_refuses_other_methods_and_failed_responses(string method, int statusCode, string constraint)
    {
        await using var db = database.CreateContext();

        var exception = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
            $"INSERT INTO dbo.IdempotencyKeys (IdempotencyKey, HttpMethod, Path, RequestHash, StatusCode, ResponseBody) VALUES (NEWID(), {method}, '/api', 0x00, {statusCode}, '')"));

        Assert.Contains(constraint, exception.Message);
    }

    private static string NextNumber() => $"APX-{Interlocked.Increment(ref _nextNumber):D8}";

    private static IdempotentRequest Request() => new(Guid.NewGuid(), null, "POST", "/api/v2/shipments", new byte[32]);

    private async Task<IdempotentResponse?> RunAsync(IdempotentRequest request, Func<ApexPostDbContext, Task<IdempotentResponse?>> handle)
    {
        await using var db = database.CreateContext();
        return await new EfIdempotencyStore(db).RunOnceAsync(request, () => handle(db));
    }

    private static async Task<IdempotentResponse?> AddAsync(ApexPostDbContext db, string number, IdempotentResponse? response)
    {
        db.Add(new TrackedShipment(new TrackingNumber(number), new Recipient("Ama Mensah", "+44 20 7946 0000", "12 Harbour Road", "Portside"), 5m));
        await new EfUnitOfWork(db).SaveChangesAsync();
        return response;
    }

    private async Task<bool> ExistsAsync(string number)
    {
        await using var db = database.CreateContext();
        var key = new TrackingNumber(number);
        return await db.Set<TrackedShipment>().AnyAsync(shipment => shipment.TrackingNumber == key);
    }
}
