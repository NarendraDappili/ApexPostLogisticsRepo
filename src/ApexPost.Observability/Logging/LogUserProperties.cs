using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Serilog.Context;
using Serilog.Core;
using Serilog.Core.Enrichers;

namespace ApexPost.Observability.Logging;

/// <summary>
/// Who made the request, as log properties: an ID that is not personal data (the API's courier ID, the Web app's staff
/// code) and the roles. Never the name, email or the token itself (OBSERVABILITY.md).
/// </summary>
/// <param name="UserIdClaimType">The claim that holds the ID, for example courierId.</param>
/// <param name="UserIdProperty">The log property it is written to, for example CourierId.</param>
public sealed record LogUserProperties(string UserIdClaimType, string UserIdProperty)
{
    public const string RoleProperty = "Role";

    /// <summary>The properties for a signed-in user; none for an anonymous caller.</summary>
    public IEnumerable<(string Name, string Value)> Read(ClaimsPrincipal? user)
    {
        if (user?.Identity is not ClaimsIdentity { IsAuthenticated: true } identity) yield break;
        if (user.FindFirst(UserIdClaimType)?.Value is { Length: > 0 } id) yield return (UserIdProperty, id);
        var roles = string.Join(",", identity.FindAll(identity.RoleClaimType).Select(claim => claim.Value).Order(StringComparer.Ordinal));
        if (roles.Length > 0) yield return (RoleProperty, roles);
    }
}

/// <summary>
/// After authentication: puts <see cref="LogUserProperties"/> on every log event written while the request runs. The
/// request completion event gets the same properties from <see cref="ApexPostLogging.UseApexPostRequestLogging"/>.
/// The request's span gets them too, as tags such as <c>apexpost.courier_id</c> (OBSERVABILITY.md §7).
/// </summary>
public sealed class LogUserMiddleware(RequestDelegate next, LogUserProperties properties)
{
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var user = properties.Read(context.User).ToList();
        var span = context.Features.Get<IHttpActivityFeature>()?.Activity;
        foreach (var (name, value) in user) span?.SetTag(TagName(name), value);
        ILogEventEnricher[] enrichers = [.. user.Select(property => new PropertyEnricher(property.Name, property.Value))];
        using (LogContext.Push(enrichers))
        {
            await next(context).ConfigureAwait(false);
        }
    }

    /// <summary>CourierId becomes apexpost.courier_id: OpenTelemetry's lower-case, dotted and underscored style.</summary>
    public static string TagName(string property)
    {
        ArgumentNullException.ThrowIfNull(property);
        var words = string.Concat(property.Select((character, index) => index > 0 && char.IsUpper(character) ? "_" + character : character.ToString()));
        return "apexpost." + words.ToLowerInvariant();
    }
}
