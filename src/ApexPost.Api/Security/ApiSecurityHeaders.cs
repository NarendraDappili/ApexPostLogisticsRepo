namespace ApexPost.Api.Security;

/// <summary>
/// The response headers of every API answer (SECURITY.md, SF-18). Burp found that the API sent none of them, although
/// its answers carry recipients' names, phone numbers and addresses:
/// <list type="bullet">
/// <item><c>Cache-Control: no-store</c>: no browser, proxy or CDN keeps a copy of personal data. An endpoint that sets
/// its own Cache-Control keeps it.</item>
/// <item><c>X-Content-Type-Options: nosniff</c>: a JSON answer is never run as a script or shown as HTML, even if a
/// value in it looks like markup.</item>
/// <item><c>X-Frame-Options: DENY</c> and <c>Content-Security-Policy</c>: no page of the API may be framed. Outside the
/// Swagger UI, which needs its own scripts and styles, the policy also allows nothing to load at all
/// (<c>default-src 'none'</c>): an API answer is data, never a page.</item>
/// <item><c>Referrer-Policy: no-referrer</c>: a URL with a tracking number in it is not sent on to another site.</item>
/// </list>
/// </summary>
internal static class ApiSecurityHeaders
{
    public const string DataPolicy = "default-src 'none'; frame-ancestors 'none'";
    public const string SwaggerUiPolicy = "frame-ancestors 'none'";

    public static IApplicationBuilder UseApiSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        // OnStarting: the headers go on every answer, including errors written later by the exception handler, the
        // status code pages and the authentication challenge.
        context.Response.OnStarting(static state =>
        {
            var context = (HttpContext)state;
            var headers = context.Response.Headers;
            if (!headers.ContainsKey("Cache-Control")) headers.CacheControl = "no-store";
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers.ContentSecurityPolicy = context.Request.Path.StartsWithSegments("/swagger") ? SwaggerUiPolicy : DataPolicy;
            headers["Referrer-Policy"] = "no-referrer";
            return Task.CompletedTask;
        }, context);
        return next(context);
    });
}
