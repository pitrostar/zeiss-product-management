using Microsoft.AspNetCore.Diagnostics;

namespace ProductManagement.Api;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        // ExceptionHandlerMiddleware already short-circuits cancellation when RequestAborted is set.
        // Cancellation on a live request is an unexpected server failure.
        var traceId = ApiErrors.TraceId(context);
        logger.LogError(exception, "Unhandled API failure for {Method} {Endpoint}, trace {TraceId}",
            context.Request.Method, context.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.DisplayName, traceId);

        await Results.Problem(statusCode: 500, title: "An unexpected error occurred.",
            extensions: new Dictionary<string, object?> { ["code"] = "internal_error", ["traceId"] = traceId })
            .ExecuteAsync(context);
        return true;
    }
}
