using ApexPost.Application.Abstractions;
using ApexPost.Application.Tracking;
using ApexPost.Application.Validation;
using ApexPost.Domain.Enums;
using Microsoft.Extensions.Time.Testing;

namespace ApexPost.UnitTests.Application.Tracking;

public sealed class RecordIntakeServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Captured = new(2026, 11, 2, 8, 30, 0, TimeSpan.Zero);
    private readonly InMemoryTrackingStore _store = new();
    private readonly SpyUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task RecordIntake_KnownShipment_StoresItOnceAndLeavesTheStatusAlone()
    {
        _store.Seed(TrackedShipmentFactory.Create("APX-24000001"));

        var view = await Service().RecordIntakeAsync(Intake("APX-24000001"));

        var stored = Assert.Single(_store.Intakes);
        Assert.Equal((stored.Id, "APX-24000001", ParcelCondition.Damaged, "Dented", Captured, Now),
            (view.Id, view.TrackingNumber, view.Condition, view.Notes, view.CapturedAtUtc, view.ReceivedAtUtc));
        Assert.Equal(TrackingStatus.Created, _store.Find("APX-24000001")!.Status);
        Assert.Equal(1, _unitOfWork.Commits);
    }

    [Fact]
    public async Task RecordIntake_UnknownShipment_IsNotFoundAndStoresNothing()
    {
        await Assert.ThrowsAsync<TrackedShipmentNotFoundException>(() => Service().RecordIntakeAsync(Intake("APX-24000009")));

        Assert.Empty(_store.Intakes);
        Assert.Equal(0, _unitOfWork.Attempts);
    }

    [Theory]
    [InlineData("APX-1", 0d, "trackingNumber: ")]
    [InlineData("APX-24000001", 91d, "latitude: ")]
    public async Task RecordIntake_BadValue_IsAValidationErrorThatNamesTheField(string trackingNumber, double latitude, string prefix)
    {
        _store.Seed(TrackedShipmentFactory.Create("APX-24000001"));

        var exception = await Assert.ThrowsAsync<RequestValidationException>(() => Service().RecordIntakeAsync(Intake(trackingNumber) with { Latitude = latitude, Longitude = 0 }));

        Assert.StartsWith(prefix, Assert.Single(exception.Errors), StringComparison.Ordinal);
        Assert.Equal(0, _unitOfWork.Attempts);
    }

    [Fact]
    public async Task Delete_ShipmentWithAnIntake_IsAConflictAndKeepsIt()
    {
        _store.Seed(TrackedShipmentFactory.Create("APX-24000001"));
        await Service().RecordIntakeAsync(Intake("APX-24000001"));

        var exception = await Assert.ThrowsAsync<ShipmentReceivedException>(() => Service().DeleteAsync("APX-24000001"));

        Assert.IsType<ConflictException>(exception, exactMatch: false);
        Assert.NotNull(_store.Find("APX-24000001"));
    }

    private ShipmentTrackingService Service() => new(_store, _store, _unitOfWork, new FakeTimeProvider(Now));

    private static NewIntake Intake(string trackingNumber) => new(trackingNumber, ParcelCondition.Damaged, "Dented", null, null, null, Captured);
}
