using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wardrobe.Api.Contracts;
using Wardrobe.Api.Errors;
using Wardrobe.Api.Security;
using Wardrobe.Application.Security;

namespace Wardrobe.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[ServiceFilter(typeof(RequireHttpsForAuthFilter), Order = -2000)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(IOwnerAuthentication authentication, CsrfTokens csrf) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("csrf")]
    [ProducesResponseType<CsrfTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public ActionResult<CsrfTokenResponse> GetCsrf() => Ok(csrf.Issue(HttpContext));

    [AllowAnonymous]
    [HttpPost("login")]
    [Consumes("application/json")]
    [RequestSizeLimit(2048)]
    [EnableRateLimiting("owner-login")]
    [ProducesResponseType<OwnerSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<OwnerSummary>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var signedIn = await authentication.SignInAsync(request.Password, cancellationToken);
        if (signedIn is null)
            return new ObjectResult(ApiProblems.Create(HttpContext, 401, "invalid_login", "Unable to sign in with those credentials."))
            {
                StatusCode = 401, ContentTypes = { "application/problem+json" }
            };

        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var previousOwnerId) &&
            Guid.TryParse(User.FindFirstValue(OwnerClaims.SessionId), out var previousSessionId))
            await authentication.SignOutAsync(previousOwnerId, previousSessionId, cancellationToken);

        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, signedIn.Owner.Id.ToString("D")),
            new Claim(OwnerClaims.SessionId, signedIn.SessionId.ToString("D"))
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = false, AllowRefresh = true, ExpiresUtc = new DateTimeOffset(signedIn.ExpiresUtc)
            });
        CsrfTokens.Invalidate(HttpContext);
        return Ok(signedIn.Owner);
    }

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var ownerId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var sessionId = Guid.Parse(User.FindFirstValue(OwnerClaims.SessionId)!);
        await authentication.SignOutAsync(ownerId, sessionId, cancellationToken);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        CsrfTokens.Invalidate(HttpContext);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<OwnerSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public ActionResult<OwnerSummary> Me() =>
        HttpContext.Items.TryGetValue(typeof(OwnerSummary), out var owner) && owner is OwnerSummary summary
            ? Ok(summary) : Unauthorized();
}
