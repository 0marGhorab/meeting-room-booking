namespace RoomBooking.Api.Infrastructure.Cors;

/// <summary>
/// CORS for the Angular app. Allowed origins come from configuration (<c>Cors:AllowedOrigins</c>), so each
/// environment lists its own frontend URL; any other origin is refused. Never <c>AllowAnyOrigin</c>.
/// </summary>
public static class FrontendCors
{
    public const string PolicyName = "Frontend";
    public const string AllowedOriginsKey = "Cors:AllowedOrigins";

    public static IServiceCollection AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection(AllowedOriginsKey).Get<string[]>() ?? [];

        return services.AddCors(options => options.AddPolicy(PolicyName, policy => policy
            .WithOrigins(allowedOrigins)
            .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Delete)
            // X-Booking-Pin carries the PIN when cancelling a booking.
            .WithHeaders("Content-Type", "X-Booking-Pin")
            // Lets the frontend read the URL of a newly created booking.
            .WithExposedHeaders("Location")));
    }
}
