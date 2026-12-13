using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RoomBooking.Api.Infrastructure.Errors;
using RoomBooking.Api.Services;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Controllers;

public class BookingsEndpointsTests : IDisposable
{
    private readonly RoomBookingApiFactory _factory = new();
    private readonly HttpClient _client;

    public BookingsEndpointsTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    // ---- POST /api/bookings -------------------------------------------------------------------

    [Fact]
    public async Task Create_Returns201_WithLocationOfTheNewBooking()
    {
        var response = await PostAsync(ValidBooking());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();
        Assert.Equal($"/api/bookings/{id}", response.Headers.Location?.AbsolutePath);
        Assert.Equal("2026-12-14T10:00:00", created.GetProperty("startTime").GetString());
        Assert.Equal("2026-12-14T07:00:00", created.GetProperty("createdAt").GetString());

        var fetched = await _client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal(created.GetRawText(), fetched.GetRawText());
    }

    [Fact]
    public async Task Create_WithUtcTime_StoresOfficeTime()
    {
        var response = await PostAsync(ValidBooking() with { startTime = "2026-12-14T08:00:00Z", endTime = "2026-12-14T09:00:00Z" });

        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-12-14T10:00:00", created.GetProperty("startTime").GetString());
        Assert.Equal("2026-12-14T11:00:00", created.GetProperty("endTime").GetString());
    }

    [Fact]
    public async Task Create_WithBrokenRules_Returns400_WithEveryError()
    {
        var response = await PostAsync(ValidBooking() with { title = "", startTime = "2026-12-14T07:00", endTime = "2026-12-14T12:00" });

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal([BookingErrors.TitleRequired], errors["title"]);
        Assert.Equal([BookingErrors.OutsideWorkingHours], errors["startTime"]);
        Assert.Equal([BookingErrors.TooLong], errors["endTime"]);
    }

    [Fact]
    public async Task Create_WithEmptyObject_Returns400_WithEveryRequiredField()
    {
        var response = await PostRawAsync("{}");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["roomId", "title", "bookedBy", "startTime", "endTime", "pin"], errors.Keys);
    }

    [Fact]
    public async Task Create_WithMalformedJson_Returns400_OnBody()
    {
        var response = await PostRawAsync("this is not json");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal([InvalidModelStateResponse.InvalidJsonMessage], errors[InvalidModelStateResponse.BodyKey]);
        Assert.Single(errors);
    }

    [Fact]
    public async Task Create_WithTruncatedJson_Returns400_OnTheFieldWhereParsingStopped()
    {
        var response = await PostRawAsync("""{"roomId": 1, "title": """);

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["The value of 'title' is not valid."], errors["title"]);
        Assert.Single(errors);
    }

    [Fact]
    public async Task Create_WithoutBody_Returns400()
    {
        var response = await _client.PostAsync("/api/bookings", new StringContent("", Encoding.UTF8, "application/json"));

        var errors = await ReadValidationErrorsAsync(response);
        Assert.True(errors.ContainsKey(InvalidModelStateResponse.BodyKey));
    }

    [Fact]
    public async Task Create_WithInvalidDate_Returns400_WithFormatHint()
    {
        var response = await PostRawAsync("""{"roomId": 1, "title": "t", "bookedBy": "b", "startTime": "14/12/2026 10:00", "endTime": "2026-12-14T11:00"}""");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["Invalid date and time. Use ISO 8601, for example 2026-12-14T09:00."], errors["startTime"]);
    }

    [Fact]
    public async Task Create_WithWrongType_Returns400_WithoutTypeNames()
    {
        var response = await PostRawAsync("""{"roomId": "one", "title": "t", "bookedBy": "b", "startTime": "2026-12-14T10:00", "endTime": "2026-12-14T11:00"}""");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["The value of 'roomId' is not valid."], errors["roomId"]);
    }

    [Fact]
    public async Task Create_ForUnknownRoom_Returns404()
    {
        var response = await PostAsync(ValidBooking() with { roomId = 99 });

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Room 99 was not found.");
    }

    [Fact]
    public async Task Create_OverlappingBooking_Returns409()
    {
        await PostAsync(ValidBooking());

        var response = await PostAsync(ValidBooking() with { title = "Same slot" });

        await AssertProblemAsync(response, HttpStatusCode.Conflict, BookingService.OverlapMessage);
    }

    [Fact]
    public async Task Create_BackToBackBooking_Returns201()
    {
        await PostAsync(ValidBooking());

        var response = await PostAsync(ValidBooking() with { startTime = "2026-12-14T11:00", endTime = "2026-12-14T12:00" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- GET /api/bookings/{id} -----------------------------------------------------------------

    [Fact]
    public async Task GetById_ForUnknownBooking_Returns404()
    {
        var response = await _client.GetAsync("/api/bookings/404");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Booking 404 was not found.");
    }

    // ---- DELETE /api/bookings/{id} --------------------------------------------------------------

    [Fact]
    public async Task Cancel_Returns204_AndTheBookingIsGone()
    {
        var created = await PostAsync(ValidBooking());

        var response = await DeleteAsync(created.Headers.Location!, "1234");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(created.Headers.Location)).StatusCode);
    }

    [Fact]
    public async Task Cancel_UnknownBooking_Returns404()
    {
        var response = await DeleteAsync(new Uri("/api/bookings/404", UriKind.Relative), "1234");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Booking 404 was not found.");
    }

    [Fact]
    public async Task CancelledSlot_CanBeBookedAgain()
    {
        var created = await PostAsync(ValidBooking());
        await DeleteAsync(created.Headers.Location!, "1234");

        var response = await PostAsync(ValidBooking());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutPin_Returns400_OnPin()
    {
        var response = await PostAsync(ValidBooking() with { pin = null });

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["PIN is required."], errors["pin"]);
    }

    [Fact]
    public async Task CreatedBooking_NeverContainsThePinOrItsHash()
    {
        var created = await PostAsync(ValidBooking());

        var json = await created.Content.ReadAsStringAsync();
        Assert.DoesNotContain("pin", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("1234", json);
    }

    [Fact]
    public async Task Cancel_WithWrongPin_Returns403_AndKeepsTheBooking()
    {
        var created = await PostAsync(ValidBooking());

        var response = await DeleteAsync(created.Headers.Location!, "9999");

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "The PIN is incorrect.");
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(created.Headers.Location)).StatusCode);
    }

    [Fact]
    public async Task Cancel_WithoutPin_Returns400_OnPin()
    {
        var created = await PostAsync(ValidBooking());

        var response = await DeleteAsync(created.Headers.Location!, pin: null);

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["PIN is required."], errors["pin"]);
    }

    [Fact]
    public async Task Cancel_AfterFiveWrongPins_Returns429()
    {
        var created = await PostAsync(ValidBooking());
        for (var i = 0; i < 5; i++)
        {
            await DeleteAsync(created.Headers.Location!, "0000");
        }

        var response = await DeleteAsync(created.Headers.Location!, "1234");

        await AssertProblemAsync(response, (HttpStatusCode)429, "Too many wrong PINs. Try again in 15 minutes.");
    }

    // ---- Helpers ----------------------------------------------------------------------------------

    private sealed record BookingBody(int? roomId, string? title, string? bookedBy, string? startTime, string? endTime, string? pin = "1234");

    private static BookingBody ValidBooking() =>
        new(1, "Sprint planning", "test.user@example.com", "2026-12-14T10:00", "2026-12-14T11:00");

    private Task<HttpResponseMessage> PostAsync(BookingBody body) => _client.PostAsJsonAsync("/api/bookings", body);

    private Task<HttpResponseMessage> DeleteAsync(Uri url, string? pin)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, url);
        if (pin is not null) request.Headers.Add("X-Booking-Pin", pin);
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> PostRawAsync(string json) =>
        _client.PostAsync("/api/bookings", new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<Dictionary<string, string[]>> ReadValidationErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ErrorTitles.Validation, problem.GetProperty("title").GetString());
        Assert.True(problem.TryGetProperty("traceId", out _));
        return problem.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(detail, problem.GetProperty("detail").GetString());
        Assert.True(problem.TryGetProperty("traceId", out _));
    }
}
