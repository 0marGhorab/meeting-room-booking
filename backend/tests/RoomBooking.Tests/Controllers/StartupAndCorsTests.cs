using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Controllers;

public class StartupAndCorsTests : IDisposable
{
    private const string FrontendOrigin = "http://localhost:4200"; // from appsettings.json
    private const string OtherOrigin = "http://evil.example.com";
    private const string AllowOriginHeader = "Access-Control-Allow-Origin";

    private readonly RoomBookingApiFactory _factory = new();
    private readonly HttpClient _client;

    public StartupAndCorsTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    // ---- Startup ----------------------------------------------------------------------------------

    [Fact]
    public async Task OnStartup_DatabaseIsCreatedAndRoomsAreSeeded()
    {
        var rooms = await _client.GetFromJsonAsync<JsonElement>("/api/rooms");

        Assert.Equal(5, rooms.GetArrayLength());
    }

    [Fact]
    public async Task Swagger_IsServedInDevelopment_WithEveryEndpoint()
    {
        var swagger = await _client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");

        var paths = swagger.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(["/api/bookings/{id}", "/api/bookings", "/api/rooms", "/api/rooms/{id}/bookings", "/api/rooms/available"], paths);
        Assert.Equal("Room Booking API", swagger.GetProperty("info").GetProperty("title").GetString());
    }

    // ---- CORS -------------------------------------------------------------------------------------

    [Fact]
    public async Task AllowedOrigin_GetsTheCorsHeader()
    {
        var response = await SendWithOriginAsync(HttpMethod.Get, "/api/rooms", FrontendOrigin);

        Assert.Equal(FrontendOrigin, Assert.Single(response.Headers.GetValues(AllowOriginHeader)));
    }

    [Fact]
    public async Task OtherOrigin_DoesNotGetTheCorsHeader()
    {
        var response = await SendWithOriginAsync(HttpMethod.Get, "/api/rooms", OtherOrigin);

        Assert.False(response.Headers.Contains(AllowOriginHeader));
    }

    [Fact]
    public async Task Preflight_ForDeleteWithPinHeader_FromAllowedOrigin_IsAllowed()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/bookings/1");
        request.Headers.Add("Origin", FrontendOrigin);
        request.Headers.Add("Access-Control-Request-Method", "DELETE");
        request.Headers.Add("Access-Control-Request-Headers", "x-booking-pin");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains("x-booking-pin", response.Headers.GetValues("Access-Control-Allow-Headers").Single(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Preflight_ForJsonPost_FromAllowedOrigin_IsAllowed()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/bookings");
        request.Headers.Add("Origin", FrontendOrigin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(FrontendOrigin, Assert.Single(response.Headers.GetValues(AllowOriginHeader)));
        Assert.Contains("POST", response.Headers.GetValues("Access-Control-Allow-Methods").Single());
    }

    [Fact]
    public async Task Preflight_FromOtherOrigin_IsRefused()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/bookings");
        request.Headers.Add("Origin", OtherOrigin);
        request.Headers.Add("Access-Control-Request-Method", "DELETE");

        var response = await _client.SendAsync(request);

        Assert.False(response.Headers.Contains(AllowOriginHeader));
    }

    [Fact]
    public async Task ErrorResponses_AlsoGetTheCorsHeader_SoTheFrontendCanReadTheMessage()
    {
        // Thrown as NotFoundException and written by the global exception handler.
        var response = await SendWithOriginAsync(HttpMethod.Get, "/api/rooms/99/bookings?date=2026-12-14", FrontendOrigin);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(FrontendOrigin, Assert.Single(response.Headers.GetValues(AllowOriginHeader)));
    }

    [Fact]
    public async Task CreatedResponse_ExposesTheLocationHeader()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(new
            {
                roomId = 1, title = "Demo", bookedBy = "test.user@example.com",
                startTime = "2026-12-14T10:00", endTime = "2026-12-14T11:00", pin = "1234",
            }),
        };
        request.Headers.Add("Origin", FrontendOrigin);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains("Location", response.Headers.GetValues("Access-Control-Expose-Headers").Single());
    }

    private Task<HttpResponseMessage> SendWithOriginAsync(HttpMethod method, string url, string origin)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("Origin", origin);
        return _client.SendAsync(request);
    }
}
