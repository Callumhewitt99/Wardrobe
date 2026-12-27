using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Wardrobe.Api.Contracts;

namespace Wardrobe.Api.Security;

public sealed class SessionAntiforgeryData : IAntiforgeryAdditionalDataProvider
{
    public string GetAdditionalData(HttpContext context) =>
        context.User.Identity?.IsAuthenticated == true
            ? context.User.FindFirstValue(OwnerClaims.SessionId) ?? ""
            : "anonymous";

    public bool ValidateAdditionalData(HttpContext context, string additionalData) =>
        string.Equals(GetAdditionalData(context), additionalData, StringComparison.Ordinal);
}

public sealed class CsrfTokens(IAntiforgery antiforgery)
{
    public const string AntiforgeryCookie = "__Host-Wardrobe.Antiforgery";
    public const string RequestCookie = "XSRF-TOKEN";
    public const string Header = "X-XSRF-TOKEN";

    public CsrfTokenResponse Issue(HttpContext context)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        var token = tokens.RequestToken ?? throw new InvalidOperationException("An antiforgery request token was not issued.");
        context.Response.Cookies.Append(RequestCookie, token, RequestCookieOptions());
        context.Response.Headers.CacheControl = "no-store";
        return new CsrfTokenResponse(token, Header);
    }

    public static void Invalidate(HttpContext context)
    {
        context.Response.Cookies.Delete(AntiforgeryCookie, new CookieOptions
        {
            Path = "/", Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict
        });
        context.Response.Cookies.Delete(RequestCookie, RequestCookieOptions());
        // A separate GET uses the new authentication identity and an uncached antiforgery feature.
        context.Response.Headers["X-CSRF-Refresh"] = "required";
    }

    private static CookieOptions RequestCookieOptions() => new()
    {
        Path = "/", Secure = true, HttpOnly = false, SameSite = SameSiteMode.Strict, IsEssential = true
    };
}
