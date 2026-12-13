using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RoomBooking.Api.Exceptions;
using RoomBooking.Api.Infrastructure.Errors;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Infrastructure.Errors;

public class GlobalExceptionHandlerTests
{
    private readonly CapturingLogger<GlobalExceptionHandler> _logger = new();

    [Fact]
    public async Task ValidationException_Returns400_WithAllErrorsByField()
    {
        var exception = new ValidationException(new Dictionary<string, string[]>
        {
            ["title"] = ["Title is required."],
            ["endTime"] = ["End time must be after start time.", "Booking cannot be longer than 4 hours."],
        });

        var (status, contentType, body) = await HandleAsync(exception);

        Assert.Equal(400, status);
        Assert.Equal("application/problem+json", contentType);
        Assert.Equal(ErrorTitles.Validation, body.GetProperty("title").GetString());
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        var errors = body.GetProperty("errors");
        Assert.Equal(["Title is required."], ReadStrings(errors.GetProperty("title")));
        Assert.Equal(["End time must be after start time.", "Booking cannot be longer than 4 hours."], ReadStrings(errors.GetProperty("endTime")));
    }

    [Fact]
    public async Task NotFoundException_Returns404_WithMessageAsDetail()
    {
        var (status, contentType, body) = await HandleAsync(new NotFoundException("Room 42 was not found."));

        Assert.Equal(404, status);
        Assert.Equal("application/problem+json", contentType);
        Assert.Equal(ErrorTitles.NotFound, body.GetProperty("title").GetString());
        Assert.Equal("Room 42 was not found.", body.GetProperty("detail").GetString());
        Assert.False(body.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task ConflictException_Returns409_WithMessageAsDetail()
    {
        var (status, _, body) = await HandleAsync(new ConflictException("This room is already booked for the selected time."));

        Assert.Equal(409, status);
        Assert.Equal(ErrorTitles.Conflict, body.GetProperty("title").GetString());
        Assert.Equal("This room is already booked for the selected time.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task ForbiddenException_Returns403_WithMessageAsDetail()
    {
        var (status, _, body) = await HandleAsync(new ForbiddenException("The PIN is incorrect."));

        Assert.Equal(403, status);
        Assert.Equal(ErrorTitles.Forbidden, body.GetProperty("title").GetString());
        Assert.Equal("The PIN is incorrect.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task TooManyAttemptsException_Returns429_WithMessageAsDetail()
    {
        var (status, _, body) = await HandleAsync(new TooManyAttemptsException("Too many wrong PINs. Try again in 15 minutes."));

        Assert.Equal(429, status);
        Assert.Equal(ErrorTitles.TooManyAttempts, body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task UnexpectedException_Returns500_WithoutLeakingInternals()
    {
        var exception = new InvalidOperationException("Connection string 'secret-db-password' is invalid");

        var (status, _, body) = await HandleAsync(exception);
        var rawBody = body.GetRawText();

        Assert.Equal(500, status);
        Assert.Equal(ErrorTitles.Unexpected, body.GetProperty("title").GetString());
        Assert.DoesNotContain("secret-db-password", rawBody);
        Assert.DoesNotContain(nameof(InvalidOperationException), rawBody);
        Assert.DoesNotContain("   at ", rawBody); // no stack trace
    }

    [Fact]
    public async Task UnexpectedException_IsLoggedAsError()
    {
        var exception = new InvalidOperationException("boom");

        await HandleAsync(exception);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(exception, entry.Exception);
    }

    [Theory]
    [MemberData(nameof(ExpectedExceptions))]
    public async Task ExpectedExceptions_AreNotLoggedAsErrors(Exception exception)
    {
        await HandleAsync(exception);

        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task Response_IncludesTraceId_ForSupport()
    {
        var (_, _, body) = await HandleAsync(new NotFoundException("Booking 7 was not found."));

        Assert.True(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task ClientDisconnect_IsNotAServerError_AndNotLoggedAsError()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var httpContext = new DefaultHttpContext { RequestServices = services, RequestAborted = aborted.Token };
        var handler = new GlobalExceptionHandler(services.GetRequiredService<IProblemDetailsService>(), _logger);

        var handled = await handler.TryHandleAsync(httpContext, new OperationCanceledException(aborted.Token), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(GlobalExceptionHandler.ClientClosedRequestStatus, httpContext.Response.StatusCode);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
    }

    [Fact]
    public async Task CancellationWithoutClientDisconnect_IsStillAServerError()
    {
        // e.g. an internal timeout: the client is still waiting and must get an answer.
        var (status, _, _) = await HandleAsync(new OperationCanceledException());

        Assert.Equal(500, status);
    }

    public static TheoryData<Exception> ExpectedExceptions() => new()
    {
        new ValidationException(new Dictionary<string, string[]> { ["title"] = ["Title is required."] }),
        new NotFoundException("Room 1 was not found."),
        new ConflictException("This room is already booked for the selected time."),
        new ForbiddenException("The PIN is incorrect."),
        new TooManyAttemptsException("Too many wrong PINs. Try again in 15 minutes."),
    };

    private async Task<(int Status, string? ContentType, JsonElement Body)> HandleAsync(Exception exception)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomization.AddTraceId)
            .BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        httpContext.Response.Body = new MemoryStream();

        var handler = new GlobalExceptionHandler(services.GetRequiredService<IProblemDetailsService>(), _logger);
        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        Assert.True(handled);
        httpContext.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(httpContext.Response.Body);
        return (httpContext.Response.StatusCode, httpContext.Response.ContentType, document.RootElement.Clone());
    }

    private static string?[] ReadStrings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()).ToArray();
}
