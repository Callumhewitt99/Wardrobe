using System.Text.RegularExpressions;
using Wardrobe.Api.Errors;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Api.Configuration;

internal static partial class BrowserHost
{
    private const string DocumentPolicy = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self'; manifest-src 'self'; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; " +
        "base-uri 'self'; form-action 'self'";

    public static void Map(WebApplication app, string root)
    {
        var index = Path.Combine(root, "index.html");
        PrivateDataDirectory.RejectLinks(index);
        if (!File.Exists(index))
            throw new InvalidOperationException("The browser directory must contain the owner's built index.html.");

        app.Use(async (context, next) =>
        {
            if (!CanRead(context) || context.Request.Path.Value is not string requested ||
                MediaType(requested) is not string type)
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

    private static string? MediaType(string path) => path switch
    {
        "/manifest.webmanifest" => "application/manifest+json",
        "/threadkeep-192.png" or "/threadkeep-512.png" or "/threadkeep-maskable.png" or "/threadkeep-touch.png" => "image/png",
        _ when AssetName().IsMatch(path) => Path.GetExtension(path) switch
        {
            ".js" => "text/javascript",
            ".css" => "text/css",
            ".woff2" => "font/woff2",
            _ => null
        },
        _ => null
    };

    [GeneratedRegex(@"\A/[a-zA-Z0-9][a-zA-Z0-9._-]{0,160}\.(js|css|woff2)\z", RegexOptions.CultureInvariant)]
    private static partial Regex AssetName();
}
