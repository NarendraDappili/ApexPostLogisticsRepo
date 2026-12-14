using System.Text.Json;
using ApexPost.Admin.Api;
using ApexPost.Admin.Tests.Support;
using ApexPost.Client;

namespace ApexPost.Admin.Tests.Shipments;

/// <summary>Every way an API call can fail becomes a message in plain words (B3), with the reference to quote.</summary>
public sealed class ApiErrorTests
{
    [Fact]
    public void A_refused_form_keeps_each_fields_errors_and_the_reference()
    {
        var error = ApiError.From(ApiAnswers.Invalid(("recipientPhone", "The phone number is not valid."), ("weightKg", "Too heavy.")))!;

        Assert.Equal((400, ApiError.Invalid, ApiAnswers.TraceId), (error.Status, error.Title, error.TraceId));
        Assert.Equal(["The phone number is not valid."], error.FieldErrors["RecipientPhone"]);
        Assert.Equal(["Too heavy."], error.FieldErrors["weightKg"]);
    }

    [Theory]
    [InlineData(403, ApiError.Forbidden)]
    [InlineData(404, ApiError.NotFound)]
    [InlineData(409, ApiError.Conflict)]
    public void A_refusal_has_a_plain_title_and_the_apis_explanation(int status, string title)
    {
        var error = ApiError.From(ApiAnswers.Problem(status, "The shipment is no longer in Created status."))!;

        Assert.Equal((status, title, "The shipment is no longer in Created status.", ApiAnswers.TraceId), (error.Status, error.Title, error.Detail, error.TraceId));
        Assert.Empty(error.FieldErrors);
    }

    [Fact]
    public void A_server_error_shows_only_the_reference_never_the_servers_detail()
    {
        var error = ApiError.From(ApiAnswers.Problem(500, "SqlException: Timeout expired at ApexPost.Infrastructure"))!;

        Assert.Equal((500, ApiError.ServerError, ApiAnswers.TraceId), (error.Status, error.Title, error.TraceId));
        Assert.DoesNotContain("SqlException", error.Detail, StringComparison.Ordinal);
        Assert.True(error.IsServerError);
    }

    [Fact]
    public void A_reference_written_as_json_is_read_too()
    {
        var problem = ApiAnswers.Problem(404, "No shipment.");
        problem.Result.AdditionalProperties["traceId"] = JsonSerializer.SerializeToElement("00-json-reference");

        Assert.Equal("00-json-reference", ApiError.From(problem)!.TraceId);
    }

    [Fact]
    public void An_answer_without_a_body_still_gets_a_title()
    {
        var error = ApiError.From(new ApexPostApiException("The HTTP status code of the response was not expected (418).", 418, null, new Dictionary<string, IEnumerable<string>>(), null))!;

        Assert.Equal((418, "The API refused the request (418)."), (error.Status, error.Title));
    }

    [Theory]
    [InlineData("network")]
    [InlineData("timeout")]
    public void An_unreachable_api_says_nothing_was_changed(string failure)
    {
        Exception exception = failure == "network" ? new HttpRequestException("No connection could be made") : new TaskCanceledException("HttpClient.Timeout");

        var error = ApiError.From(exception)!;

        Assert.Equal((null, ApiError.Unreachable, ApiError.UnreachableDetail), (error.Status, error.Title, error.Detail));
    }

    [Fact]
    public void A_bug_in_the_panel_is_not_disguised_as_an_api_error() =>
        Assert.Null(ApiError.From(new InvalidOperationException("a bug")));
}
