using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace RoomBooking.Api.Infrastructure.Errors;

/// <summary>
/// Shapes the automatic 400 that <c>[ApiController]</c> returns when model binding fails (malformed
/// JSON, a value of the wrong type, an invalid date, a bad query string value) so it matches the
/// validation errors produced by the booking validator: a <see cref="ValidationProblemDetails"/>
/// whose keys are plain field names (<c>startTime</c>, not <c>$.startTime</c>) and whose messages
/// do not leak .NET type names or parser internals.
/// </summary>
public static class InvalidModelStateResponse
{
    public const string BodyKey = "body";
    public const string InvalidJsonMessage = "The request body is not valid JSON.";
    public const string MissingBodyMessage = "A request body is required.";
    public const string ProblemJsonContentType = "application/problem+json";

    private const string JsonRootPath = "$";
    private const string JsonPathPrefix = "$.";

    public static IActionResult Create(ActionContext context)
    {
        var bodyParameterNames = context.ActionDescriptor.Parameters
            .Where(p => p.BindingInfo?.BindingSource == BindingSource.Body)
            .Select(p => p.Name)
            .ToHashSet();

        var problemDetailsFactory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = problemDetailsFactory.CreateValidationProblemDetails(
            context.HttpContext, new ModelStateDictionary(), StatusCodes.Status400BadRequest, title: ErrorTitles.Validation);

        foreach (var (field, messages) in ToErrors(context.ModelState, bodyParameterNames))
        {
            problem.Errors[field] = messages;
        }

        // A JsonResult, not an ObjectResult: a controller's [Produces("application/json")] rewrites the
        // content type of every ObjectResult, which would turn this into plain application/json.
        return new JsonResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentType = ProblemJsonContentType,
        };
    }

    public static IDictionary<string, string[]> ToErrors(ModelStateDictionary modelState, IReadOnlySet<string> bodyParameterNames)
    {
        var errors = new Dictionary<string, List<string>>();
        var bodyIsMissing = false;

        foreach (var (key, entry) in modelState)
        {
            if (entry.Errors.Count == 0)
            {
                continue;
            }

            // A body parameter is reported as "required" whenever the body could not be read. That is
            // only worth reporting when nothing more specific (a field or JSON error) was found.
            if (bodyParameterNames.Contains(key))
            {
                bodyIsMissing = true;
                continue;
            }

            var field = ToFieldName(key);
            var fieldErrors = errors.TryGetValue(field, out var existing) ? existing : errors[field] = [];
            fieldErrors.AddRange(entry.Errors.Select(error => ToMessage(field, error.ErrorMessage)).Distinct());
        }

        if (errors.Count == 0 && bodyIsMissing)
        {
            errors[BodyKey] = [MissingBodyMessage];
        }

        return errors.ToDictionary(pair => pair.Key, pair => pair.Value.Distinct().ToArray());
    }

    private static string ToFieldName(string key)
    {
        if (key is "" or JsonRootPath)
        {
            return BodyKey;
        }

        if (key.StartsWith(JsonPathPrefix, StringComparison.Ordinal))
        {
            var path = key[JsonPathPrefix.Length..];
            return char.ToLowerInvariant(path[0]) + path[1..];
        }

        return key;
    }

    private static string ToMessage(string field, string message)
    {
        if (field == BodyKey)
        {
            return InvalidJsonMessage;
        }

        // System.Text.Json's own messages name .NET types and append "Path: ... | LineNumber: ...".
        // Messages from our converters (e.g. the date format hint) are already user-friendly.
        var isParserInternal = string.IsNullOrWhiteSpace(message)
            || message.Contains("Path: ", StringComparison.Ordinal)
            || message.StartsWith("The JSON value could not be converted", StringComparison.Ordinal);

        return isParserInternal ? $"The value of '{field}' is not valid." : message;
    }
}
