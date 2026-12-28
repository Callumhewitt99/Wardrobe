using System.Text.RegularExpressions;
using Wardrobe.Api.Errors;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Api.Configuration;

internal static partial class BrowserHost
{
    private const string DocumentPolicy = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self'; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; " +
        "base-uri 'self'; form-action 'self'";

    public static void Map(WebApplication app, string root)
    {
        var index = Path.Combine(root, "index.html");
        PrivateDataDirectory.RejectLinks(index);
        if (!File.Exists(index))
            throw new InvalidOperationException("The browser directory must contain the owner's built index.html.");

        app.Use(async (context, next) =>
        {
            var requested = context.Request.Path.Value;
            if (!CanRead(context) || requested is null || !AssetName().IsMatch(requested))
            {
                await next(context);
                return;
            }
            var name = requested[1..];
            var file = Path.Combine(root, name);
            PrivateDataDirectory.RejectLinks(file);
            if (!File.Exists(file))
            {
                await next(context);
                return;
            }
            var type = Path.GetExtension(name) switch
            {
                ".js" => "text/javascript",
                ".css" => "text/css",
                ".woff2" => "font/woff2",
                _ => "application/octet-stream"
            };
            context.Response.Headers.CacheControl = "no-cache";
            await Results.File(file, type).ExecuteAsync(context);
        });

        app.MapFallback(async context =>
        {
            if (!CanRead(context) || context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) ||
                context.Request.Path.StartsWithSegments("/openapi", StringComparison.OrdinalIgnoreCase))
            {
                await ApiProblems.WriteAsync(context, StatusCodes.Status404NotFound);
                return;
            }
            PrivateDataDirectory.RejectLinks(index);
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["Content-Security-Policy"] = DocumentPolicy;
            await Results.File(index, "text/html; charset=utf-8").ExecuteAsync(context);
        }).AllowAnonymous();
    }

    private static bool CanRead(HttpContext context) => context.Request.IsHttps &&
        (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method));

    [GeneratedRegex(@"\A/[a-zA-Z0-9][a-zA-Z0-9._-]{0,160}\.(js|css|woff2)\z", RegexOptions.CultureInvariant)]
    private static partial Regex AssetName();
}
