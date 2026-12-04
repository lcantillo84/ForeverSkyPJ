using Microsoft.Extensions.Options;

namespace ForeverSky.Api.Security;

public class OriginCheckMiddleware(RequestDelegate next, IOptions<SecurityOptions> options)
{
    private static readonly HashSet<string> SafeMethods = ["GET", "HEAD", "OPTIONS"];

    public static readonly HashSet<string> ExemptPaths = ["/api/store/stripe-webhook", "/api/ingest/app-record"];

    public async Task InvokeAsync(HttpContext context)
    {
        if (!IsAllowed(context.Request, options.Value.AllowedOrigins))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    }

    public static bool IsAllowed(HttpRequest request, IReadOnlyCollection<string> allowedOrigins)
    {
        if (SafeMethods.Contains(request.Method) || ExemptPaths.Contains(request.Path.Value ?? string.Empty))
        {
            return true;
        }

        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin))
        {
            var referer = request.Headers.Referer.ToString();
            if (!Uri.TryCreate(referer, UriKind.Absolute, out var refererUri))
            {
                return false;
            }
            origin = refererUri.GetLeftPart(UriPartial.Authority);
        }

        if (allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        var self = $"{request.Scheme}://{request.Host}";
        return string.Equals(origin, self, StringComparison.OrdinalIgnoreCase);
    }
}
