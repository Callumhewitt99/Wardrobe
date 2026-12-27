using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Wardrobe.Application.Security;

namespace Wardrobe.Api.Security;

public sealed class OwnerCookieEvents(IOwnerAuthentication authentication, TimeProvider timeProvider) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (!context.Request.IsHttps ||
            !Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var ownerId) ||
            !Guid.TryParse(principal?.FindFirstValue(OwnerClaims.SessionId), out var sessionId))
        {
            await RejectAsync(context);
            return;
        }

        var session = await authentication.ValidateSessionAsync(ownerId, sessionId, context.HttpContext.RequestAborted);
        if (session is null)
        {
            await RejectAsync(context);
            return;
        }

        context.HttpContext.Items[typeof(OwnerSummary)] = session.Owner;
        if (session.RenewCookie)
        {
            context.Properties.IssuedUtc = timeProvider.GetUtcNow();
            context.Properties.ExpiresUtc = new DateTimeOffset(session.ExpiresUtc);
            context.ShouldRenew = true;
        }
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
