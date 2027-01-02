using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ApexPost.Api.IntegrationTests.Hosting;
using ApexPost.Api.Security;
using ApexPost.Domain.Entities;
using ApexPost.Domain.Enums;
using ApexPost.Domain.ValueObjects;
using ApexPost.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.Api.IntegrationTests.Endpoints;

/// <summary>Week 10, Part B: POST /api/intakes over HTTP on a real database.</summary>
[Collection(SqlApiCollection.Name)]
public sealed class IntakeEndpointTests(SqlApiFactory factory)
{
    // Fixed instants, far from any real now (TESTING-STRATEGY.md §8).
    private static readonly DateTimeOffset Captured = new(2026, 11, 2, 8, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FarFuture = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly HttpClient _client = factory.CreateClient();

    // The address of the brief, and the versioned one it stands for.
    [Theory]
    [InlineData("/api/intakes")]
    [InlineData("/api/v2/intakes")]
    public async Task An_intake_is_stored_and_answered_with_201(string address)
    {
        var number = await NewShipmentAsync();

        using var response = await _client.PostAsJsonAsync(address, Body(number, notes: " One corner is dented. ", latitude: 51.5074, longitude: -0.1278, accuracyMeters: 12.5));
        var body = await response.JsonAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal((number, "Damaged", "One corner is dented."), (body.GetProperty("trackingNumber").GetString(), body.GetProperty("condition").GetString(), body.GetProperty("notes").GetString()));
        var stored = Assert.Single(await StoredAsync(number));
        Assert.Equal(body.GetProperty("id").GetGuid(), stored.Id);
        Assert.Equal((ParcelCondition.Damaged, "One corner is dented.", 51.5074, -0.1278, 12.5, Captured),
            (stored.Condition, stored.Notes, stored.Latitude, stored.Longitude, stored.AccuracyMeters, stored.CapturedAtUtc));
    }

    [Fact]
    public async Task An_intake_without_a_position_or_notes_is_stored()
    {
        var number = await NewShipmentAsync();

        using var response = await _client.PostAsJsonAsync("/api/intakes", Body(number));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stored = Assert.Single(await StoredAsync(number));
        Assert.Equal((null, null, null, null), (stored.Notes, stored.Latitude, stored.Longitude, stored.AccuracyMeters));
    }

    [Theory]
    [InlineData(ApiRoles.Courier)]
    [InlineData(ApiRoles.Admin)]
    public async Task Either_role_can_record_an_intake(string role)
    {
        var number = await NewShipmentAsync();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create([role]));

        using var response = await client.PostAsJsonAsync("/api/intakes", Body(number));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task An_intake_for_an_unknown_shipment_is_404()
    {
        using var response = await _client.PostAsJsonAsync("/api/intakes", Body(SqlApiFactory.NextTrackingNumber()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Missing_fields_are_each_named()
    {
        using var response = await _client.PostAsync("/api/intakes", ApiClient.RawJson("{}"));

        await AssertErrorsAsync(response, "capturedAtUtc", "condition", "trackingNumber");
    }

    [Fact]
    public async Task Values_out_of_range_are_each_named_and_nothing_is_stored()
    {
        var number = await NewShipmentAsync();

        using var response = await _client.PostAsJsonAsync("/api/intakes",
            Body(number, notes: new string('n', 301), latitude: 91, longitude: 181, accuracyMeters: -1, capturedAtUtc: FarFuture));

        await AssertErrorsAsync(response, "accuracyMeters", "capturedAtUtc", "latitude", "longitude", "notes");
        Assert.Empty(await StoredAsync(number));
    }

    [Theory]
    [InlineData(51.5, null, null, "longitude")]
    [InlineData(null, -0.12, null, "latitude")]
    [InlineData(null, null, 12.5, "accuracyMeters")]
    public async Task Half_a_position_is_refused(double? latitude, double? longitude, double? accuracyMeters, string field)
    {
        var number = await NewShipmentAsync();

        using var response = await _client.PostAsJsonAsync("/api/intakes", Body(number, latitude: latitude, longitude: longitude, accuracyMeters: accuracyMeters));

        await AssertErrorsAsync(response, field);
    }

    [Fact]
    public async Task A_shipment_that_a_counter_received_cannot_be_deleted()
    {
        var number = await NewShipmentAsync();
        (await _client.PostAsJsonAsync("/api/intakes", Body(number))).Dispose();

        using var response = await _client.DeleteAsync($"/api/v2/shipments/{number}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal($"Shipment {number} has been received at a counter, so it can no longer be deleted.", (await response.JsonAsync()).GetProperty("detail").GetString());
        Assert.Single(await StoredAsync(number));
    }

    private static async Task AssertErrorsAsync(HttpResponseMessage response, params string[] fields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(fields, (await response.JsonAsync()).GetProperty("errors").EnumerateObject().Select(error => error.Name).Order(StringComparer.Ordinal));
    }

    private async Task<string> NewShipmentAsync()
    {
        var number = SqlApiFactory.NextTrackingNumber();
        using var created = await _client.CreateAsync(number);
        created.EnsureSuccessStatusCode();
        return number;
    }

    private async Task<List<Intake>> StoredAsync(string trackingNumber)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = new TrackingNumber(trackingNumber);
        return await scope.ServiceProvider.GetRequiredService<ApexPostDbContext>().Set<Intake>().AsNoTracking().Where(intake => intake.TrackingNumber == number).ToListAsync();
    }

    private static object Body(
        string trackingNumber, string? notes = null, double? latitude = null, double? longitude = null, double? accuracyMeters = null, DateTimeOffset? capturedAtUtc = null) =>
        new { trackingNumber, condition = "Damaged", notes, latitude, longitude, accuracyMeters, capturedAtUtc = capturedAtUtc ?? Captured };
}
