using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ApexPost.Api.Security;

/// <summary>
/// The admin sign-in's rate limit: a fixed number of attempts per client IP address per minute, five unless
/// Authentication:SignInRateLimit:PermitLimit says otherwise. Every attempt counts, right or wrong, so guessing a
/// password is slow whichever user name is tried. The 429 is ProblemDetails with Retry-After.
/// </summary>
internal static class SignInRateLimit
{
    public const string PolicyName = "admin-sign-in";
    public const string PermitLimitSetting = "Authentication:SignInRateLimit:PermitLimit";
    public const int DefaultPermitLimit = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddSignInRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        var permitLimit = Math.Max(1, configuration.GetValue<int?>(PermitLimitSetting) ?? DefaultPermitLimit);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteTooManyRequestsAsync;
            options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = Window, QueueLimit = 0, AutoReplenishment = true }));
        });
        return services;
    }

    private static async ValueTask WriteTooManyRequestsAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var http = context.HttpContext;
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : Window;
        http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SignInRateLimit))
            .LogWarning("Admin sign-in rate limit reached; the request was refused with 429");
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many sign-in attempts.",
                Detail = "Wait a minute before trying again.",
            },
        });
    }
}
