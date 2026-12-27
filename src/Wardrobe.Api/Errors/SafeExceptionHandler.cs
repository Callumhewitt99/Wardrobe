using Microsoft.AspNetCore.Diagnostics;

namespace Wardrobe.Api.Errors;

/// <summary>Always produce a safe ProblemDetails body, including in Development.</summary>
public sealed class SafeExceptionHandler(ILogger<SafeExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        // Avoid logging exception messages, which may contain paths or user/provider data.
        logger.LogError("Unhandled request failure. Type={ExceptionType}; traceId={TraceId}",
            exception.GetType().Name, context.TraceIdentifier);
        await ApiProblems.WriteAsync(context, StatusCodes.Status500InternalServerError);
        return true;
    }
}
