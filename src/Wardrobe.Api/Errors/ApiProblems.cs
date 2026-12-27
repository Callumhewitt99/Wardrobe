using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Wardrobe.Api.Errors;

public static class ApiProblems
{
    public static void Enrich(HttpContext context, ProblemDetails problem)
    {
        var status = problem.Status ?? StatusCodes.Status500InternalServerError;
        problem.Extensions["code"] = CodeFor(status);
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;
        problem.Detail = MessageFor(status);
    }

    public static string CodeFor(int status) => status switch
    {
        400 => "validation_failed",
        401 => "authentication_required",
        403 => "forbidden",
        404 => "not_found",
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
        >= 500 => "The request could not be completed. Try again later.",
        _ => "The request could not be completed."
    };
}
