using System.Data;
using ApexPost.Application.Abstractions;
using ApexPost.Application.Validation;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.Persistence.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ApexPost.Infrastructure.Idempotency;

/// <summary>
/// Keeps handled keys in the IdempotencyKeys table. It works in the request's own <see cref="ApexPostDbContext"/>, so
/// what the request saves and its key commit together or not at all.
/// </summary>
public sealed class EfIdempotencyStore(ApexPostDbContext db) : IIdempotencyStore
{
    // Shorter than the 30 seconds a SQL command may take, so a repeat that waits too long fails here, with this reason.
    private const int LockTimeoutMilliseconds = 15_000;

    public Task<IdempotentResponse?> RunOnceAsync(IdempotentRequest request, Func<Task<IdempotentResponse?>> handle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(handle);
        return new OneAttempt(db).ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await LockAsync(request.Key, cancellationToken).ConfigureAwait(false);

            var earlier = await db.Set<IdempotencyKeyEntity>().AsNoTracking().SingleOrDefaultAsync(row => row.Key == request.Key, cancellationToken).ConfigureAwait(false);
            if (earlier is not null)
            {
                return earlier.RequestHash.AsSpan().SequenceEqual(request.Hash)
                    ? new IdempotentResponse(earlier.StatusCode, earlier.ContentType, earlier.Location, earlier.ResponseBody)
                    : throw new RequestValidationException(["Idempotency-Key: This key was already used for a different request."]);
            }

            var response = await handle().ConfigureAwait(false);
            // Without a commit, disposing the transaction rolls back whatever the request saved.
            if (response is null) return null;

            db.Add(new IdempotencyKeyEntity
            {
                Key = request.Key,
                DeviceId = request.DeviceId,
                HttpMethod = request.Method,
                Path = request.Path,
                RequestHash = request.Hash,
                StatusCode = response.StatusCode,
                ContentType = response.ContentType,
                Location = response.Location,
                ResponseBody = response.Body,
            });
            // The work is done, so a caller that hangs up now no longer stops it.
            await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
            return null;
        });
    }

    // A lock on the key itself, held until the transaction ends. Waiting on the unique index would do the same, but only
    // after the second request had done all its work, and it would end in an error instead of the first response.
    private async Task LockAsync(Guid key, CancellationToken cancellationToken)
    {
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout",
            [result, new SqlParameter("@resource", $"IdempotencyKey:{key:N}"), new SqlParameter("@timeout", LockTimeoutMilliseconds)],
            cancellationToken).ConfigureAwait(false);
        if ((int)result.Value < 0) throw new TimeoutException("Another request with the same Idempotency-Key is still running.");
    }

    /// <summary>
    /// The context retries a lost connection by itself, which would run half of the request again. Inside this strategy
    /// it does not: the request fails as a whole, and the device sends it again with the same key.
    /// </summary>
    private sealed class OneAttempt(DbContext context) : ExecutionStrategy(context, maxRetryCount: 0, maxRetryDelay: TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => false;
    }
}
