using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Wardrobe.Api.Errors;

public static class ApiProblems
{
    public static void Enrich(HttpContext context, ProblemDetails problem)
    {
        var status = problem.Status ?? StatusCodes.Status500InternalServerError;
        problem.Extensions.TryAdd("code", CodeFor(status));
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        problem.Detail ??= MessageFor(status);
        context.Response.Headers.CacheControl = "no-store";
    }

    public static ProblemDetails Create(HttpContext context, int status, string? code = null, string? detail = null)
    {
        var problem = new ProblemDetails { Status = status, Title = ReasonPhrases.GetReasonPhrase(status), Detail = detail };
        if (code is not null) problem.Extensions["code"] = code;
        Enrich(context, problem);
        return problem;
    }

    public static Task WriteAsync(HttpContext context, int status) => WriteAsync(context, Create(context, status));

    public static Task WriteAsync(HttpContext context, ProblemDetails problem)
    {
        Enrich(context, problem);
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        // Write the API contract directly instead of negotiating against browser Accept headers.
        return context.Response.WriteAsJsonAsync(problem, options: (JsonSerializerOptions?)null,
            contentType: "application/problem+json", cancellationToken: context.RequestAborted);
    }

    public static string CodeFor(int status) => status switch
    {
        400 => "validation_failed",
        401 => "authentication_required",
        403 => "forbidden",
        404 => "not_found",
        405 => "method_not_allowed",
        409 => "conflict",
        413 => "payload_too_large",
        415 => "unsupported_media_type",
        422 => "invalid_selection",
        429 => "rate_limited",
        502 => "provider_response_invalid",
        503 => "integration_unavailable",
        504 => "provider_timeout",
        _ => "unexpected_error"
    };

    private static string MessageFor(int status) => status switch
    {
        400 => "Check the request and try again.",
        401 => "Sign in to continue.",
        403 => "This request is not permitted.",
        404 => "The requested resource was not found.",
        405 => "The HTTP method is not supported for this resource.",
        409 => "The resource changed or the selection is no longer available. Refresh and try again.",
        413 => "The request exceeds the allowed size.",
        415 => "The supplied content type is not supported.",
        422 => "The selection could not be used. Check the available items and try again.",
        429 => "Too many requests. Wait before trying again.",
        >= 500 => "The request could not be completed. Try again later.",
        _ => "The request could not be completed."
    };
}
