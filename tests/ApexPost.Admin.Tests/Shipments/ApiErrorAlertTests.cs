using ApexPost.Admin.Api;
using ApexPost.Admin.Components.Shared;
using Bunit;

namespace ApexPost.Admin.Tests.Shipments;

/// <summary>"Try again" is offered only where it can help: the API unreachable or failing, not a refusal.</summary>
public sealed class ApiErrorAlertTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors = new Dictionary<string, string[]>();

    [Theory]
    [InlineData(null)]
    [InlineData(500)]
    [InlineData(503)]
    public void Try_again_is_offered_when_the_api_is_down_or_failing(int? status)
    {
        var retries = 0;
        var alert = Render<ApiErrorAlert>(parameters => parameters
            .Add(p => p.Error, new ApiError(status, "Failed", null, null, NoFieldErrors))
            .Add(p => p.OnRetry, () => retries++));

        alert.Find("#retry").Click();

        Assert.Equal(1, retries);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(409)]
    public void Try_again_is_not_offered_for_a_refusal(int status)
    {
        var alert = Render<ApiErrorAlert>(parameters => parameters
            .Add(p => p.Error, new ApiError(status, "Refused", null, null, NoFieldErrors))
            .Add(p => p.OnRetry, () => { }));

        Assert.Empty(alert.FindAll("#retry"));
    }

    [Fact]
    public void Try_again_is_not_offered_where_the_page_cannot_retry()
    {
        var alert = Render<ApiErrorAlert>(parameters => parameters.Add(p => p.Error, new ApiError(null, ApiError.Unreachable, null, null, NoFieldErrors)));

        Assert.Equal("network", alert.Find("[role=alert]").GetAttribute("data-status"));
        Assert.Empty(alert.FindAll("#retry"));
    }

    [Fact]
    public void The_page_can_add_what_to_do_about_the_error()
    {
        var alert = Render<ApiErrorAlert>(parameters => parameters
            .Add(p => p.Error, new ApiError(409, ApiError.Conflict, null, null, NoFieldErrors))
            .AddChildContent("<button id=\"reload\">Reload</button>"));

        Assert.NotNull(alert.Find("[role=alert] #reload"));
    }

    [Fact]
    public void No_error_shows_nothing()
    {
        var alert = Render<ApiErrorAlert>(parameters => parameters.Add(p => p.Error, null));

        Assert.Empty(alert.Markup.Trim());
    }
}
