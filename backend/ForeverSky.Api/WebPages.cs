using Microsoft.AspNetCore.StaticFiles;

namespace ForeverSky.Api;

public static class WebPages
{
    public const string Route = "{*path:regex(^(?!api(/|$)).*$)}";
    public const string Page = "index.html";

    public static readonly StaticFileOptions Files = new()
    {
        ContentTypeProvider = new FileExtensionContentTypeProvider(),
        OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = CacheFor(c.Context.Request.Path),
    };

    public static string CacheFor(PathString path) => path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache";
}
