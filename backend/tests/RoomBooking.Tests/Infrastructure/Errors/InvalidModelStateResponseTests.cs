using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RoomBooking.Api.Infrastructure.Errors;

namespace RoomBooking.Tests.Infrastructure.Errors;

public class InvalidModelStateResponseTests
{
    private static readonly IReadOnlySet<string> BodyParameters = new HashSet<string> { "request" };

    [Fact]
    public void JsonPathKey_BecomesPlainCamelCaseFieldName_AndKeepsFriendlyConverterMessage()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("$.StartTime", "Invalid date and time. Use ISO 8601, for example 2026-12-14T09:00.");
        modelState.AddModelError("request", "The request field is required.");

        var errors = InvalidModelStateResponse.ToErrors(modelState, BodyParameters);

        var (field, messages) = Assert.Single(errors);
        Assert.Equal("startTime", field);
        Assert.Equal(["Invalid date and time. Use ISO 8601, for example 2026-12-14T09:00."], messages);
    }

    [Fact]
    public void ParserMessage_WithTypeNamesAndPath_IsReplacedWithFriendlyMessage()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("$.roomId",
            "The JSON value could not be converted to System.Nullable`1[System.Int32]. Path: $.roomId | LineNumber: 0 | BytePositionInLine: 15.");

        var errors = InvalidModelStateResponse.ToErrors(modelState, BodyParameters);

        Assert.Equal(["The value of 'roomId' is not valid."], errors["roomId"]);
    }

    [Fact]
    public void MalformedJson_IsReportedOnBody_WithoutTheRedundantRequiredError()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("$", "'n' is an invalid start of a value. Path: $ | LineNumber: 0 | BytePositionInLine: 0.");
        modelState.AddModelError("request", "The request field is required.");

        var errors = InvalidModelStateResponse.ToErrors(modelState, BodyParameters);

        var (field, messages) = Assert.Single(errors);
        Assert.Equal(InvalidModelStateResponse.BodyKey, field);
        Assert.Equal([InvalidModelStateResponse.InvalidJsonMessage], messages);
    }

    [Fact]
    public void EmptyBody_IsReportedAsMissingBody()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("request", "The request field is required.");

        var errors = InvalidModelStateResponse.ToErrors(modelState, BodyParameters);

        Assert.Equal([InvalidModelStateResponse.MissingBodyMessage], errors[InvalidModelStateResponse.BodyKey]);
    }

    [Fact]
    public void QueryStringError_IsKeptAsIs()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("date", "The value 'tomorrow' is not valid for date.");

        var errors = InvalidModelStateResponse.ToErrors(modelState, BodyParameters);

        Assert.Equal(["The value 'tomorrow' is not valid for date."], errors["date"]);
    }

    [Fact]
    public void Create_Returns400ValidationProblemDetails_WithSameTitleAsValidator()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails();
        services.AddControllers();
        var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        var context = new ActionContext(httpContext, new RouteData(), new ActionDescriptor { Parameters = [] });
        context.ModelState.AddModelError("$.startTime", "Invalid date and time. Use ISO 8601, for example 2026-12-14T09:00.");

        var result = Assert.IsType<JsonResult>(InvalidModelStateResponse.Create(context));

        var problem = Assert.IsType<ValidationProblemDetails>(result.Value);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal(400, problem.Status);
        Assert.Equal(ErrorTitles.Validation, problem.Title);
        Assert.True(problem.Errors.ContainsKey("startTime"));
        Assert.Equal("application/problem+json", result.ContentType);
    }
}
