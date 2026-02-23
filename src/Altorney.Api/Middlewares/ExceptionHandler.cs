using Microsoft.AspNetCore.Diagnostics;

namespace Altorney.Api.Middlewares;

public class ExceptionHandler(ILogger<ExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(
            exception,
            "Unhandled exception on {Method} {Path} — {ExceptionType}: {Message}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            exception.GetType().Name,
            exception.Message);

        var problem = Results.Problem(
            title: "Server Error",
            detail: exception.Message,
            statusCode: StatusCodes.Status500InternalServerError,
            instance: httpContext.Request.Path
        );

        await problem.ExecuteAsync(httpContext);

        return !cancellationToken.IsCancellationRequested;
    }
}
