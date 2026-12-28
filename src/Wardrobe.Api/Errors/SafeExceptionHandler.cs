using Microsoft.AspNetCore.Diagnostics;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Security;
using Wardrobe.Application.Styling;
using Wardrobe.Application.Trips;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Api.Errors;

/// <summary>Always produce a safe ProblemDetails body, including in Development.</summary>
public sealed class SafeExceptionHandler(ILogger<SafeExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is TripException trip)
        {
            var problem = ApiProblems.Create(context, trip.Status, trip.Code, trip.Message);
            if (trip.Dates.Count != 0) problem.Extensions["dates"] = trip.Dates;
            await ApiProblems.WriteAsync(context, problem);
            return true;
        }
        if (exception is OutfitSelectionException selection)
        {
            var problem = ApiProblems.Create(context, selection.StatusCode, selection.Code, selection.Message);
            if (selection.Code == "outfit_infeasible") problem.Extensions["missingCategories"] = selection.MissingCategories;
            await ApiProblems.WriteAsync(context, problem);
            return true;
        }
        if (exception is VisionProviderException vision)
        {
            await ApiProblems.WriteAsync(context, ApiProblems.Create(context, 502, vision.Code, vision.Message));
            return true;
        }
        if (exception is WardrobeRequestException wardrobe)
        {
            if (wardrobe.Code == "upload_in_progress") context.Response.Headers.RetryAfter = "2";
            await ApiProblems.WriteAsync(context, ApiProblems.Create(context, wardrobe.StatusCode, wardrobe.Code, wardrobe.Message));
            return true;
        }
        if (exception is BadHttpRequestException { StatusCode: >= 400 and < 500 } badRequest)
        {
            await ApiProblems.WriteAsync(context, badRequest.StatusCode);
            return true;
        }
        if (exception is OwnerSetupRequiredException)
        {
            await ApiProblems.WriteAsync(context, ApiProblems.Create(context, 503, "owner_setup_required",
                "Complete local owner setup on the host before signing in."));
            return true;
        }
        if (exception is ConcurrencyConflictException conflict)
        {
            var problem = ApiProblems.Create(context, 409, "stale_version");
            if (conflict.CurrentVersion is long version) problem.Extensions["currentVersion"] = version;
            await ApiProblems.WriteAsync(context, problem);
            return true;
        }
        // Avoid logging exception messages, which may contain paths or user/provider data.
        logger.LogError("Unhandled request failure. Type={ExceptionType}; traceId={TraceId}",
            exception.GetType().Name, context.TraceIdentifier);
        await ApiProblems.WriteAsync(context, StatusCodes.Status500InternalServerError);
        return true;
    }
}
