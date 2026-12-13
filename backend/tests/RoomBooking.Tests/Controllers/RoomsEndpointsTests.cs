using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RoomBooking.Api.Dtos;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Controllers;

public class RoomsEndpointsTests : IDisposable
{
    private readonly RoomBookingApiFactory _factory = new();
    private readonly HttpClient _client;

    public RoomsEndpointsTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task GetRooms_Returns200_WithTheSeededRooms()
    {
        var rooms = await _client.GetFromJsonAsync<List<RoomResponse>>("/api/rooms");

        Assert.NotNull(rooms);
        Assert.Equal(5, rooms.Count);
        Assert.Equal(new RoomResponse(1, "Nile", 8, 1), rooms[0]);
    }

    [Fact]
    public async Task GetSchedule_Returns200_WithThatDaysBookingsOrdered()
    {
        await CreateBookingAsync(roomId: 1, "2026-12-14T15:00", "2026-12-14T16:00");
        await CreateBookingAsync(roomId: 1, "2026-12-14T09:00", "2026-12-14T10:00");
        await CreateBookingAsync(roomId: 1, "2026-12-15T09:00", "2026-12-15T10:00");
        await CreateBookingAsync(roomId: 2, "2026-12-14T09:00", "2026-12-14T10:00");

        var response = await _client.GetAsync("/api/rooms/1/bookings?date=2026-12-14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var startTimes = json.EnumerateArray().Select(b => b.GetProperty("startTime").GetString()).ToArray();
        Assert.Equal(["2026-12-14T09:00:00", "2026-12-14T15:00:00"], startTimes);
    }

    [Fact]
    public async Task GetSchedule_WithoutDate_Returns400()
    {
        var response = await _client.GetAsync("/api/rooms/1/bookings");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["The 'date' query parameter is required. Use the format yyyy-MM-dd."], errors["date"]);
    }

    [Fact]
    public async Task GetSchedule_WithEmptyDate_Returns400()
    {
        var response = await _client.GetAsync("/api/rooms/1/bookings?date=");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["The 'date' query parameter is required. Use the format yyyy-MM-dd."], errors["date"]);
    }

    [Theory]
    [InlineData("tomorrow")]
    [InlineData("2026-13-01")]
    [InlineData("2026-02-30")]
    public async Task GetSchedule_WithMalformedDate_Returns400(string date)
    {
        var response = await _client.GetAsync($"/api/rooms/1/bookings?date={date}");

        var errors = await ReadValidationErrorsAsync(response);
        var message = Assert.Single(errors["date"]);
        Assert.Contains($"'{date}' is not valid", message);
    }

    [Fact]
    public async Task GetSchedule_ForUnknownRoom_Returns404()
    {
        var response = await _client.GetAsync("/api/rooms/99/bookings?date=2026-12-14");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Room 99 was not found.", problem.GetProperty("detail").GetString());
    }

    // ---- GET /api/rooms/available ----------------------------------------------------------------

    [Fact]
    public async Task GetAvailable_Returns200_FreeRoomsThatFit_BestFitFirst()
    {
        await CreateBookingAsync(roomId: 4, "2026-12-14T09:00", "2026-12-14T10:00");

        var rooms = await _client.GetFromJsonAsync<List<RoomResponse>>(
            "/api/rooms/available?date=2026-12-14&startTime=09:00&endTime=10:00&attendees=5");

        Assert.NotNull(rooms);
        Assert.Equal([1, 2, 5], rooms.Select(r => r.Id));
        Assert.Equal(new RoomResponse(1, "Nile", 8, 1), rooms[0]);
    }

    [Fact]
    public async Task GetAvailable_NothingFits_Returns200WithEmptyList()
    {
        var rooms = await _client.GetFromJsonAsync<List<RoomResponse>>(
            "/api/rooms/available?date=2026-12-14&startTime=09:00&endTime=10:00&attendees=50");

        Assert.NotNull(rooms);
        Assert.Empty(rooms);
    }

    [Fact]
    public async Task GetAvailable_WithoutParameters_Returns400_ForEachOne()
    {
        var response = await _client.GetAsync("/api/rooms/available");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["date", "startTime", "endTime", "attendees"], errors.Keys.Order(new OrderOf("date", "startTime", "endTime", "attendees")));
        Assert.Equal(["Number of attendees must be between 1 and 1000."], errors["attendees"]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1001")]
    public async Task GetAvailable_AttendeesOutOfRange_Returns400(string attendees)
    {
        var response = await _client.GetAsync($"/api/rooms/available?date=2026-12-14&startTime=09:00&endTime=10:00&attendees={attendees}");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["Number of attendees must be between 1 and 1000."], errors["attendees"]);
    }

    [Fact]
    public async Task GetAvailable_MalformedTime_Returns400()
    {
        var response = await _client.GetAsync("/api/rooms/available?date=2026-12-14&startTime=25:00&endTime=10:00&attendees=2");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Contains("'25:00' is not valid", Assert.Single(errors["startTime"]));
    }

    [Fact]
    public async Task GetAvailable_SlotBreakingTheRules_Returns400_WithTheBookingMessages()
    {
        var response = await _client.GetAsync("/api/rooms/available?date=2026-12-14&startTime=19:30&endTime=21:00&attendees=2");

        var errors = await ReadValidationErrorsAsync(response);
        Assert.Equal(["Start time must be on the hour, e.g. 09:00."], errors["startTime"]);
        Assert.Equal(["Booking must last whole hours, e.g. 09:00 to 11:00.", "Bookings must be between 08:00 and 20:00."], errors["endTime"]);
    }

    private sealed class OrderOf(params string[] order) : IComparer<string>
    {
        public int Compare(string? x, string? y) => Array.IndexOf(order, x).CompareTo(Array.IndexOf(order, y));
    }

    private async Task CreateBookingAsync(int roomId, string start, string end)
    {
        var response = await _client.PostAsJsonAsync("/api/bookings",
            new { roomId, title = "Meeting", bookedBy = "test.user@example.com", startTime = start, endTime = end, pin = "1234" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<Dictionary<string, string[]>> ReadValidationErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return problem.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }
}
