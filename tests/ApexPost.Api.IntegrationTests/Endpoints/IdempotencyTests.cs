using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ApexPost.Api.IntegrationTests.Hosting;
using ApexPost.Api.Security;
using ApexPost.Domain.Entities;
using ApexPost.Domain.ValueObjects;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.Api.IntegrationTests.Endpoints;

/// <summary>Week 10, OF5: a request that is sent twice with one Idempotency-Key reaches SQL Server once.</summary>
[Collection(SqlApiCollection.Name)]
public sealed class IdempotencyTests(SqlApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task A_repeated_create_returns_the_first_response_and_adds_no_second_row()
    {
        var number = SqlApiFactory.NextTrackingNumber();
        var (key, device) = (Guid.NewGuid(), Guid.NewGuid());

        using var first = await SendAsync(HttpMethod.Post, "/api/v2/shipments", ApiClient.NewShipment(number), key, device);
        using var second = await SendAsync(HttpMethod.Post, "/api/v2/shipments", ApiClient.NewShipment(number), key, device);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.False(first.Headers.Contains("Idempotency-Replayed"));
        await AssertReplayAsync(first, second);
        Assert.NotNull(second.Headers.Location);
        var row = await KeyRowAsync(key);
        Assert.Equal((device, "POST", "/api/v2/shipments", 201), (row!.DeviceId, row.HttpMethod, row.Path, row.StatusCode));
    }

    // Without the key the second request is a 409: the shipment is already PickedUp.
    [Fact]
    public async Task A_repeated_status_change_returns_the_first_response()
    {
        var number = await NewShipmentAsync();
        var (path, key) = ($"/api/v2/shipments/{number}/status", Guid.NewGuid());

        using var first = await SendAsync(HttpMethod.Patch, path, new { status = "PickedUp" }, key);
        using var second = await SendAsync(HttpMethod.Patch, path, new { status = "PickedUp" }, key);
        using var withoutKey = await SendAsync(HttpMethod.Patch, path, new { status = "PickedUp" }, key: null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await AssertReplayAsync(first, second);
        Assert.Equal(HttpStatusCode.Conflict, withoutKey.StatusCode);
    }

    [Fact]
    public async Task Eight_intakes_that_arrive_together_with_one_key_are_one_row()
    {
        var number = await NewShipmentAsync();
        var key = Guid.NewGuid();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SendAsync(HttpMethod.Post, "/api/intakes", Intake(number), key)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Single(responses, response => !response.Headers.Contains("Idempotency-Replayed"));
        Assert.Single((await Task.WhenAll(responses.Select(response => response.Content.ReadAsStringAsync()))).Distinct());
        Assert.Equal(1, await IntakesAsync(number));
        foreach (var response in responses) response.Dispose();
    }

    [Fact]
    public async Task Other_keys_and_requests_without_a_key_are_new_intakes()
    {
        var number = await NewShipmentAsync();

        foreach (var key in new Guid?[] { Guid.NewGuid(), Guid.NewGuid(), null, null })
        {
            using var response = await SendAsync(HttpMethod.Post, "/api/intakes", Intake(number), key);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        Assert.Equal(4, await IntakesAsync(number));
    }

    [Fact]
    public async Task A_failed_request_is_not_remembered_so_its_key_works_once_the_cause_is_gone()
    {
        var number = SqlApiFactory.NextTrackingNumber();
        var key = Guid.NewGuid();

        using var unknown = await SendAsync(HttpMethod.Post, "/api/intakes", Intake(number), key);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("application/problem+json", unknown.Content.Headers.ContentType?.MediaType);
        Assert.Null(await KeyRowAsync(key));

        using var created = await _client.CreateAsync(number);
        using var retried = await SendAsync(HttpMethod.Post, "/api/intakes", Intake(number), key);

        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
        Assert.Equal(1, await IntakesAsync(number));
    }

    [Fact]
    public async Task A_key_that_was_used_for_a_different_request_is_a_400()
    {
        var number = await NewShipmentAsync();
        var key = Guid.NewGuid();
        (await SendAsync(HttpMethod.Post, "/api/intakes", Intake(number), key)).Dispose();

        using var response = await SendAsync(HttpMethod.Post, "/api/intakes", Intake(number, "Wet"), key);

        await AssertHeaderErrorAsync(response, "Idempotency-Key", "This key was already used for a different request.");
        Assert.Equal(1, await IntakesAsync(number));
    }

    [Theory]
    [InlineData("Idempotency-Key", "not-a-guid")]
    [InlineData("Idempotency-Key", "00000000-0000-0000-0000-000000000000")]
    [InlineData("X-Device-Id", "my phone")]
    public async Task A_header_that_is_not_a_guid_is_a_400_and_nothing_is_stored(string header, string value)
    {
        var number = await NewShipmentAsync();
        using var request = Request(HttpMethod.Post, "/api/intakes", Intake(number), Guid.NewGuid(), Guid.NewGuid());
        request.Headers.Remove(header);
        request.Headers.Add(header, value);

        using var response = await _client.SendAsync(request);

        await AssertHeaderErrorAsync(response, header, $"{header} must be one GUID.");
        Assert.Equal(0, await IntakesAsync(number));
    }

    // Knowing a key is not enough to read its response: the token and the role are checked first.
    [Fact]
    public async Task A_repeat_without_the_role_or_the_token_is_refused()
    {
        var number = SqlApiFactory.NextTrackingNumber();
        var key = Guid.NewGuid();
        (await SendAsync(HttpMethod.Post, "/api/v2/shipments", ApiClient.NewShipment(number), key)).Dispose();

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create([ApiRoles.Courier]));
        using var wrongRole = await SendAsync(HttpMethod.Post, "/api/v2/shipments", ApiClient.NewShipment(number), key);
        _client.DefaultRequestHeaders.Authorization = null;
        using var noToken = await SendAsync(HttpMethod.Post, "/api/v2/shipments", ApiClient.NewShipment(number), key);

        Assert.Equal(HttpStatusCode.Forbidden, wrongRole.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
    }

    // The answer of a sign-in is an access token. It must never be in the table.
    [Theory]
    [InlineData("/dev/token")]
    [InlineData("/api/v2/auth/token")]
    public async Task A_sign_in_is_never_stored(string path)
    {
        var key = Guid.NewGuid();

        using var response = await SendAsync(HttpMethod.Post, path, new { name = "Kofi Boateng", roles = new[] { "Courier" }, courierId = "CR-001", userName = "nobody", password = "wrong" }, key);

        Assert.Null(await KeyRowAsync(key));
    }

    [Fact]
    public async Task The_key_row_is_not_copied_into_the_data_change_history()
    {
        var number = SqlApiFactory.NextTrackingNumber();
        (await SendAsync(HttpMethod.Post, "/api/v2/shipments", ApiClient.NewShipment(number), Guid.NewGuid())).Dispose();

        await using var scope = factory.Services.CreateAsyncScope();
        var changes = scope.ServiceProvider.GetRequiredService<ApexPostDbContext>().DataChanges;
        Assert.Equal(1, await changes.CountAsync(row => row.RecordKey == $"TrackingNumber={number}"));
        Assert.False(await changes.AnyAsync(row => row.TableName == "IdempotencyKeys"));
    }

    private static async Task AssertReplayAsync(HttpResponseMessage first, HttpResponseMessage second)
    {
        Assert.Equal((first.StatusCode, first.Content.Headers.ContentType, first.Headers.Location), (second.StatusCode, second.Content.Headers.ContentType, second.Headers.Location));
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal("true", Assert.Single(second.Headers.GetValues("Idempotency-Replayed")));
    }

    private static async Task AssertHeaderErrorAsync(HttpResponseMessage response, string header, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single((await response.JsonAsync()).GetProperty("errors").EnumerateObject());
        Assert.Equal((header, message), (error.Name, Assert.Single(error.Value.EnumerateArray()).GetString()));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object body, Guid? key, Guid? device = null)
    {
        using var request = Request(method, path, body, key, device);
        return await _client.SendAsync(request);
    }

    private static HttpRequestMessage Request(HttpMethod method, string path, object body, Guid? key, Guid? device)
    {
        var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body, options: JsonSerializerOptions.Web) };
        if (key is not null) request.Headers.Add("Idempotency-Key", key.ToString());
        if (device is not null) request.Headers.Add("X-Device-Id", device.ToString());
        return request;
    }

    private static object Intake(string trackingNumber, string condition = "Good") => new { trackingNumber, condition, capturedAtUtc = "2026-11-02T08:30:00Z" };

    private async Task<string> NewShipmentAsync()
    {
        var number = SqlApiFactory.NextTrackingNumber();
        using var created = await _client.CreateAsync(number);
        created.EnsureSuccessStatusCode();
        return number;
    }

    private async Task<int> IntakesAsync(string trackingNumber)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = new TrackingNumber(trackingNumber);
        return await scope.ServiceProvider.GetRequiredService<ApexPostDbContext>().Set<Intake>().CountAsync(intake => intake.TrackingNumber == number);
    }

    private async Task<IdempotencyKeyEntity?> KeyRowAsync(Guid key)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApexPostDbContext>().IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(row => row.Key == key);
    }
}
