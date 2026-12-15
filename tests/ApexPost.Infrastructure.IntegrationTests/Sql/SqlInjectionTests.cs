using System.Data.Common;
using ApexPost.Domain.Entities;
using ApexPost.Domain.ValueObjects;
using ApexPost.Infrastructure.Auditing;
using ApexPost.Infrastructure.Persistence.StoredProcedures;
using ApexPost.Infrastructure.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ApexPost.Infrastructure.IntegrationTests.Sql;

/// <summary>
/// SECURITY-FINDINGS.md, SQL injection: the two places where ApexPost writes SQL itself, run against a real SQL Server
/// with classic injection strings. Each test checks both the behaviour (the payload is only data) and the command that
/// reached the server (the payload is a parameter value, never part of the SQL text).
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SqlInjectionTests(SqlServerTestDatabase database)
{
    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("x' OR 'a'='a")]
    [InlineData("'; DELETE dbo.Products--")]
    public async Task The_raw_price_query_treats_an_injected_category_as_a_value_that_matches_no_product(string payload)
    {
        var (category, product) = await AddPricedProductAsync();
        var log = new ParameterLog();
        await using var db = database.CreateContext(interceptors: log);

        var repriced = await new AuditedCatalogueBulkUpdates(new EfCatalogueBulkUpdates(db, TimeProvider.System), db).RevisePricesAsync(payload, 2m);

        // Injected, "' OR 1=1 --" would select every product and double its price.
        Assert.Equal(0, repriced);
        await using var check = database.CreateContext();
        Assert.Equal(10m, (await check.Products.AsNoTracking().SingleAsync(item => item.Id == product)).UnitPrice.Amount);
        Assert.True(await check.Products.AnyAsync(item => item.CategoryCode == category));
        // SqlQueryRaw sent the fixed text with @CategoryCode, and the payload only as that parameter's value.
        var query = Assert.Single(log.Commands, command => command.Text.Contains("WITH (UPDLOCK, HOLDLOCK)", StringComparison.Ordinal));
        Assert.Contains("WHERE CategoryCode = @CategoryCode", query.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(payload, query.Text, StringComparison.Ordinal);
        Assert.Equal(payload, query.Parameters["@CategoryCode"]);
    }

    [Fact]
    public async Task The_stored_procedure_call_stores_an_injected_reason_verbatim_and_runs_nothing_else()
    {
        const string payload = "Count'); DROP TABLE dbo.StockAdjustments; --";
        var data = await SqlTestData.SeedAsync(database, stock: 5);
        var log = new ParameterLog();
        await using var db = database.CreateContext(interceptors: log);

        var quantity = await new EfStockAdjustments(db).ApplyAsync(new StockAdjustment(data.Branch, data.Product, 2, payload, data.Manager, SqlTestData.Now), new Sku(data.Product.Value));

        Assert.Equal(7, quantity);
        // The table still exists, and the reason is stored exactly as typed.
        await using var check = database.CreateContext();
        var history = await check.StockAdjustments.AsNoTracking().SingleAsync(adjustment => adjustment.BranchCode == data.Branch);
        Assert.Equal(payload, history.Reason);
        // The interpolated SqlQuery became parameters: the EXEC text holds placeholders, not the reason.
        var call = Assert.Single(log.Commands, command => command.Text.Contains("usp_AdjustStock", StringComparison.Ordinal));
        Assert.DoesNotContain("DROP TABLE", call.Text, StringComparison.Ordinal);
        Assert.Contains(payload, call.Parameters.Values);
    }

    private async Task<(string Category, ProductId Product)> AddPricedProductAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var category = $"SQLI-{suffix}";
        var product = new ProductId($"PRD-SQLI-{suffix}");
        await using var setup = database.CreateContext();
        setup.ProductCategories.Add(new ProductCategory(category, "Injection test"));
        setup.Products.Add(new Product(product, "Injection test product", new Money(10m), categoryCode: category));
        await setup.SaveChangesAsync();
        return (category, product);
    }

    /// <summary>Records each command's SQL text with its parameter values, as they reach SQL Server.</summary>
    private sealed class ParameterLog : DbCommandInterceptor
    {
        public List<(string Text, Dictionary<string, object?> Parameters)> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add((command.CommandText, command.Parameters.Cast<DbParameter>().ToDictionary(parameter => Prefixed(parameter.ParameterName), parameter => parameter.Value, StringComparer.Ordinal)));
            return ValueTask.FromResult(result);
        }

        private static string Prefixed(string name) => name.StartsWith('@') ? name : "@" + name;
    }
}
