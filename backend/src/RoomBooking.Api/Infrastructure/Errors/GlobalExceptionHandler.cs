using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RoomBooking.Api.Exceptions;

namespace RoomBooking.Api.Infrastructure.Errors;

/// <summary>
/// Turns every exception into a <see cref="ProblemDetails"/> response, so the frontend always gets
/// one error shape. Unexpected exceptions are logged and answered with a generic 500 that reveals
/// nothing about the server.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>Non-standard status (used by nginx) for "the client closed the connection before the response".</summary>
    public const int ClientClosedRequestStatus = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The client disconnected, so the request was cancelled on purpose: not a server error, and
        // there is nobody to send a body to.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Request {Method} {Path} was cancelled by the client",
                httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = ClientClosedRequestStatus;
            return true;
        }

        var problem = MapToProblemDetails(exception);

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
        });
    }

    public static ProblemDetails MapToProblemDetails(Exception exception) => exception switch
    {
        ValidationException validation => new ValidationProblemDetails(validation.Errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = ErrorTitles.Validation,
        },
        NotFoundException notFound => new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = ErrorTitles.NotFound,
            Detail = notFound.Message,
        },
        ConflictException conflict => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = ErrorTitles.Conflict,
            Detail = conflict.Message,
        },
        ForbiddenException forbidden => new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = ErrorTitles.Forbidden,
            Detail = forbidden.Message,
        },
        TooManyAttemptsException tooMany => new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = ErrorTitles.TooManyAttempts,
            Detail = tooMany.Message,
        },
        _ => new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = ErrorTitles.Unexpected,
            Detail = "Something went wrong on our side. Please try again later.",
        },
    };
}
