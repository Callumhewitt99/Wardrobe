using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Wardrobe.Api.Errors;

namespace Wardrobe.Api.Security;

public sealed class ApiAntiforgeryFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter, IOrderedFilter
{
    public int Order => 1000;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
            return;
        try
        {
            if (context.HttpContext.Request.HasFormContentType &&
                !context.HttpContext.Request.Headers.ContainsKey(CsrfTokens.Header))
                throw new AntiforgeryValidationException("A CSRF header is required for multipart requests.");
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(ApiProblems.Create(context.HttpContext, 403, "csrf_invalid",
                "The security token is missing or expired. Refresh it and try again."))
            {
                StatusCode = 403,
                ContentTypes = { "application/problem+json" }
            };
        }
    }
}

public sealed class RequireHttpsForAuthFilter : IAuthorizationFilter, IOrderedFilter
{
    public int Order => -2000;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (context.HttpContext.Request.IsHttps) return;
        context.Result = new ObjectResult(ApiProblems.Create(context.HttpContext, 403, "https_required",
            "Authentication requires a trusted HTTPS connection."))
        {
            StatusCode = 403,
            ContentTypes = { "application/problem+json" }
        };
    }
}
