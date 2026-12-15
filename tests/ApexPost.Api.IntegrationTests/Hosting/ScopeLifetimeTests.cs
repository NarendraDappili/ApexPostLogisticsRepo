using System.Runtime.CompilerServices;
using ApexPost.Application.Abstractions;
using ApexPost.Application.Repositories;
using ApexPost.Application.Tracking;
using ApexPost.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.Api.IntegrationTests.Hosting;

/// <summary>
/// DEBUGGING-LOG.md investigation 3: nothing that lives as long as the app may keep a request's services alive. In the
/// leak reproduced there, a scoped query service subscribed to a singleton's change event (IOptionsMonitor.OnChange)
/// and dropped the subscription, so the singleton held every request's service and DbContext until the process
/// ended. This test builds the API's real composition, resolves a request's data services in a scope, ends the scope
/// and checks the garbage collector can reclaim every one of them.
/// </summary>
public sealed class ScopeLifetimeTests
{
    [Fact]
    public async Task A_requests_dbcontext_and_tracking_services_are_collected_once_the_request_ends()
    {
        await using var factory = new OfflineApiFactory();

        var resolved = ResolveInAScopeThatEnds(factory.Services);
        for (var attempt = 0; attempt < 3 && resolved.Any(service => service.Reference.IsAlive); attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.Equal(5, resolved.Length);
        Assert.Empty(resolved.Where(service => service.Reference.IsAlive).Select(service => service.Name));
    }

    // In a method of its own, so no local variable of the test keeps a service reachable while it checks.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (string Name, WeakReference Reference)[] ResolveInAScopeThatEnds(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        object[] perRequest =
        [
            provider.GetRequiredService<ApexPostDbContext>(),
            provider.GetRequiredService<IUnitOfWork>(),
            provider.GetRequiredService<ITrackedShipmentRepository>(),
            provider.GetRequiredService<ITrackingQueries>(),
            provider.GetRequiredService<ShipmentTrackingService>(),
        ];
        return [.. perRequest.Select(service => (service.GetType().Name, new WeakReference(service)))];
    }
}
