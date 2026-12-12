using System.Diagnostics;

namespace RoomBooking.Api.Infrastructure.Errors;

public static class ProblemDetailsCustomization
{
    /// <summary>
    /// Adds a <c>traceId</c> to every problem response so a user-reported error can be found in the logs.
    /// MVC's own 400 responses already include one; errors written by the exception handler do not in .NET 8.
    /// </summary>
    public static void AddTraceId(ProblemDetailsContext context)
    {
        var traceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
        context.ProblemDetails.Extensions.TryAdd("traceId", traceId);
    }
}
