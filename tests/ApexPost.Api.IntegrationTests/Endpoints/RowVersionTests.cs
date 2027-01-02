using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApexPost.Api.IntegrationTests.Hosting;

namespace ApexPost.Api.IntegrationTests.Endpoints;

/// <summary>Week 10, OF6: a status change that was decided on an old version of the shipment is a 409 with the stored one.</summary>
[Collection(SqlApiCollection.Name)]
public sealed class RowVersionTests(SqlApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Create_get_list_and_replace_all_give_the_stored_version()
    {
        var created = await CreateAsync(city: $"Version{Guid.NewGuid():N}");
        var number = Text(created, "trackingNumber");
        var city = created.GetProperty("recipient").GetProperty("city").GetString()!;

        Assert.Equal(Version(created), Version(await GetAsync(number)));
        using var list = await _client.GetAsync($"/api/v2/shipments?city={city}");
        Assert.Equal(Version(created), Version(Assert.Single((await list.JsonAsync()).GetProperty("items").EnumerateArray())));

        var replaced = await ReplaceAsync(number);

        Assert.NotEqual(Version(created), Version(replaced));
        Assert.Equal(Version(replaced), Version(await GetAsync(number)));
    }

    [Fact]
    public async Task The_current_version_is_accepted_and_the_answer_has_the_next_one()
    {
        var created = await CreateAsync();
        var number = Text(created, "trackingNumber");

        using var pickedUp = await ChangeAsync(number, "PickedUp", Version(created));
        var first = await pickedUp.JsonAsync();
        using var inTransit = await ChangeAsync(number, "InTransit", Version(first));

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (pickedUp.StatusCode, inTransit.StatusCode));
        Assert.NotEqual(Version(created), Version(first));
    }

    // InTransit is the next status on the server too, so without the version the other change would go unnoticed.
    [Fact]
    public async Task An_old_version_is_a_409_with_the_stored_shipment_and_changes_nothing()
    {
        var number = Text(await CreateAsync(), "trackingNumber");
        using var pickedUp = await ChangeAsync(number, "PickedUp", version: null);
        var read = await pickedUp.JsonAsync();
        var others = await ReplaceAsync(number);

        using var response = await ChangeAsync(number, "InTransit", Version(read));
        var problem = await response.JsonAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("The request conflicts with the current data.", Text(problem, "title"));
        Assert.Equal($"Someone else changed shipment {number} after you read it. It is now PickedUp.", Text(problem, "detail"));
        Assert.Equal((409, $"PATCH /api/v2/shipments/{number}/status"), (problem.GetProperty("status").GetInt32(), Text(problem, "instance")));
        Assert.False(string.IsNullOrEmpty(Text(problem, "traceId")));
        Assert.True(JsonElement.DeepEquals(others, problem.GetProperty("currentShipment")), problem.GetRawText());
        Assert.True(JsonElement.DeepEquals(others, await GetAsync(number)));
    }

    [Fact]
    public async Task The_change_can_be_sent_again_with_the_version_from_the_409()
    {
        var created = await CreateAsync();
        var number = Text(created, "trackingNumber");
        await ReplaceAsync(number);
        var key = Guid.NewGuid();

        // The same key for both: a 409 is not remembered, so it does not use the key up.
        using var refused = await ChangeAsync(number, "PickedUp", Version(created), key);
        using var again = await ChangeAsync(number, "PickedUp", Version((await refused.JsonAsync()).GetProperty("currentShipment")), key);

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.OK), (refused.StatusCode, again.StatusCode));
        Assert.Equal("PickedUp", Text(await GetAsync(number), "status"));
    }

    // The first answer was lost. Without the key, the device's own change would look like someone else's.
    [Fact]
    public async Task A_repeat_with_its_key_is_not_a_conflict_with_itself()
    {
        var created = await CreateAsync();
        var (number, key) = (Text(created, "trackingNumber"), Guid.NewGuid());

        using var first = await ChangeAsync(number, "PickedUp", Version(created), key);
        using var repeat = await ChangeAsync(number, "PickedUp", Version(created), key);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (first.StatusCode, repeat.StatusCode));
        Assert.Equal(Version(await first.JsonAsync()), Version(await repeat.JsonAsync()));
    }

    [Fact]
    public async Task Without_a_version_only_the_status_rules_apply()
    {
        var number = Text(await CreateAsync(), "trackingNumber");
        await ReplaceAsync(number);

        using var changed = await ChangeAsync(number, "PickedUp", version: null);
        using var refused = await ChangeAsync(number, "Delivered", version: null);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Conflict), (changed.StatusCode, refused.StatusCode));
        Assert.False((await refused.JsonAsync()).TryGetProperty("currentShipment", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("AAAA")]
    [InlineData("AAAAAAAAB9E=AAAA")]
    public async Task A_value_that_is_no_row_version_is_a_400(string version)
    {
        var number = Text(await CreateAsync(), "trackingNumber");

        using var response = await ChangeAsync(number, "PickedUp", version);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single((await response.JsonAsync()).GetProperty("errors").EnumerateObject());
        Assert.Equal(("rowVersion", "rowVersion must be the rowVersion of a shipment, as the API returned it."), (error.Name, Assert.Single(error.Value.EnumerateArray()).GetString()));
        Assert.Equal("Created", Text(await GetAsync(number), "status"));
    }

    [Fact]
    public async Task Of_eight_devices_that_send_the_same_version_together_one_wins_and_the_others_get_its_shipment()
    {
        var created = await CreateAsync();
        var number = Text(created, "trackingNumber");

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ChangeAsync(number, "PickedUp", Version(created))));

        var stored = await GetAsync(number);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var refused = responses.Where(response => response.StatusCode == HttpStatusCode.Conflict).ToList();
        Assert.Equal(7, refused.Count);
        foreach (var response in refused) Assert.True(JsonElement.DeepEquals(stored, (await response.JsonAsync()).GetProperty("currentShipment")));
        foreach (var response in responses) response.Dispose();
    }

    private async Task<JsonElement> CreateAsync(string city = "Portside")
    {
        using var response = await _client.PostAsJsonAsync("/api/v2/shipments", ApiClient.NewShipment(SqlApiFactory.NextTrackingNumber(), city));
        response.EnsureSuccessStatusCode();
        return await response.JsonAsync();
    }

    private async Task<JsonElement> GetAsync(string number)
    {
        using var response = await _client.GetAsync($"/api/v2/shipments/{number}");
        response.EnsureSuccessStatusCode();
        return await response.JsonAsync();
    }

    /// <summary>Someone else corrects the recipient: another version, the same status.</summary>
    private async Task<JsonElement> ReplaceAsync(string number)
    {
        using var response = await _client.PutAsJsonAsync($"/api/v2/shipments/{number}",
            new { recipientName = "Kofi Mensah", recipientPhone = "+44 20 7946 0001", recipientAddress = "3 Quay Street", city = "Portside", weightKg = 4.5m });
        response.EnsureSuccessStatusCode();
        return await response.JsonAsync();
    }

    private async Task<HttpResponseMessage> ChangeAsync(string number, string status, string? version, Guid? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/v2/shipments/{number}/status") { Content = JsonContent.Create(new { status, rowVersion = version }) };
        if (key is not null) request.Headers.Add("Idempotency-Key", key.ToString());
        return await _client.SendAsync(request);
    }

    private static string Version(JsonElement shipment) => Text(shipment, "rowVersion");

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString()!;
}
