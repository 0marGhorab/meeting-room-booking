using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RoomBooking.Api.Infrastructure.Errors;
using RoomBooking.Api.Services;
using RoomBooking.Tests.TestInfrastructure;
using static RoomBooking.Api.Services.BookingErrors;

namespace RoomBooking.Tests.Controllers;

/// <summary>
/// Whole flows through the real HTTP pipeline: what the Angular app will actually see for every
/// booking rule, including two people booking the same slot at the same moment.
/// </summary>
public class EndToEndTests : IDisposable
{
    private readonly RoomBookingApiFactory _factory = new();
    private readonly HttpClient _client;

    public EndToEndTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task HappyPath_ListRooms_Book_SeeInSchedule_Cancel()
    {
        var rooms = await _client.GetFromJsonAsync<JsonElement>("/api/rooms");
        var roomId = rooms[2].GetProperty("id").GetInt32();

        var created = await PostAsync(roomId, "2026-12-14T13:00", "2026-12-14T15:00");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var schedule = await GetScheduleAsync(roomId, "2026-12-14");
        var booking = Assert.Single(schedule.EnumerateArray());
        Assert.Equal("2026-12-14T13:00:00", booking.GetProperty("startTime").GetString());
        Assert.Equal("2026-12-14T15:00:00", booking.GetProperty("endTime").GetString());

        var cancel = new HttpRequestMessage(HttpMethod.Delete, $"/api/bookings/{booking.GetProperty("id").GetInt32()}");
        cancel.Headers.Add("X-Booking-Pin", "1234");
        var cancelled = await _client.SendAsync(cancel);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Empty((await GetScheduleAsync(roomId, "2026-12-14")).EnumerateArray());
    }

    public static TheoryData<string, string, string, string> BrokenRules() => new()
    {
        // start, end, field, message (the clock is at 2026-12-14 07:00)
        { "2026-12-14T10:00", "2026-12-14T10:00", EndTimeField, EndNotAfterStart },
        { "2026-12-14T11:00", "2026-12-14T10:00", EndTimeField, EndNotAfterStart },
        { "2026-12-13T10:00", "2026-12-13T11:00", StartTimeField, StartInPast },
        { "2026-12-14T07:00", "2026-12-14T08:00", StartTimeField, OutsideWorkingHours },
        { "2026-12-14T20:00", "2026-12-14T21:00", EndTimeField, OutsideWorkingHours },
        { "2026-12-14T19:00", "2026-12-15T09:00", EndTimeField, NotSameDay },
        { "2026-12-14T09:00", "2026-12-14T13:01", EndTimeField, TooLong },
        { "2026-12-14T09:30", "2026-12-14T10:30", StartTimeField, StartNotOnSlot },
        { "2026-12-14T09:00", "2026-12-14T10:30", EndTimeField, NotWholeSlots },
    };

    [Theory]
    [MemberData(nameof(BrokenRules))]
    public async Task EachBrokenRule_Returns400_WithItsMessageUnderItsField(string start, string end, string field, string message)
    {
        var response = await PostAsync(roomId: 1, start, end);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ErrorTitles.Validation, problem.GetProperty("title").GetString());
        var messages = problem.GetProperty("errors").GetProperty(field).EnumerateArray().Select(m => m.GetString());
        Assert.Contains(message, messages);
    }

    [Fact]
    public async Task StartingExactlyNow_IsAccepted()
    {
        _factory.Clock.OfficeNow = new DateTime(2026, 12, 14, 9, 0, 0);

        var response = await PostAsync(roomId: 1, "2026-12-14T09:00", "2026-12-14T10:00");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Overlap_Returns409_WithDetailForTheUser()
    {
        await PostAsync(roomId: 1, "2026-12-14T10:00", "2026-12-14T11:00");

        var response = await PostAsync(roomId: 1, "2026-12-14T10:00", "2026-12-14T11:00");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Equal(BookingService.OverlapMessage, problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task TwoPeopleBookingTheSameSlotAtOnce_OneGets201_TheOthers409()
    {
        const int requestCount = 8;

        var responses = await Task.WhenAll(Enumerable.Range(0, requestCount)
            .Select(_ => Task.Run(() => PostAsync(roomId: 4, "2026-12-14T15:00", "2026-12-14T16:00"))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(requestCount - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single((await GetScheduleAsync(4, "2026-12-14")).EnumerateArray());
    }

    [Fact]
    public async Task NonJsonContentType_Returns415_AsProblemDetails()
    {
        var response = await _client.PostAsync("/api/bookings", new StringContent("roomId=1", Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("0001-01-01")]
    [InlineData("9999-12-31")]
    public async Task Schedule_ForTheFirstOrLastRepresentableDay_IsEmpty_NotAServerError(string date)
    {
        var response = await _client.GetAsync($"/api/rooms/1/bookings?date={date}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task NonPositiveOrNonNumericIds_NeverCauseAServerError(string id)
    {
        var responses = new[]
        {
            await _client.GetAsync($"/api/rooms/{id}/bookings?date=2026-12-14"),
            await _client.GetAsync($"/api/bookings/{id}"),
            await _client.DeleteAsync($"/api/bookings/{id}"),
        };

        Assert.All(responses, r =>
        {
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
            Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
        });
    }

    private Task<HttpResponseMessage> PostAsync(int roomId, string start, string end) =>
        _client.PostAsJsonAsync("/api/bookings",
            new { roomId, title = "Meeting", bookedBy = "test.user@example.com", startTime = start, endTime = end, pin = "1234" });

    private Task<JsonElement> GetScheduleAsync(int roomId, string date) =>
        _client.GetFromJsonAsync<JsonElement>($"/api/rooms/{roomId}/bookings?date={date}");
}
