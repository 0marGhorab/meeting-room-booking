using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using RoomBooking.Api.Data;
using RoomBooking.Api.Infrastructure.Cors;
using RoomBooking.Api.Infrastructure.Errors;
using RoomBooking.Api.Infrastructure.Locking;
using RoomBooking.Api.Infrastructure.Time;
using RoomBooking.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---- Office time ------------------------------------------------------------------------------
// Resolved once at startup; an unknown zone stops the app with a clear message.
var officeTimeZone = OfficeTime.FindTimeZone(builder.Configuration["Office:TimeZoneId"]);
builder.Services.AddSingleton<IClock>(new OfficeClock(TimeProvider.System, officeTimeZone));

// ---- Data -------------------------------------------------------------------------------------
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("RoomBooking")));

// ---- Booking logic ----------------------------------------------------------------------------
// Singletons hold no request state and never depend on the scoped DbContext.
builder.Services.AddSingleton<IRoomLockProvider, RoomLockProvider>();
builder.Services.AddSingleton<BookingValidator>();
builder.Services.AddSingleton<PinAttemptLimiter>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IRoomService, RoomService>();

// ---- HTTP: errors, JSON, CORS, Swagger ----------------------------------------------------------
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ProblemDetailsCustomization.AddTraceId);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new OfficeDateTimeJsonConverter(officeTimeZone)))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = InvalidModelStateResponse.Create);

builder.Services.AddFrontendCors(builder.Configuration);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Room Booking API",
        Version = "v1",
        Description = "Book office meeting rooms without double bookings. All times are office time (Africa/Cairo).",
    });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml"));
});

// ---- Pipeline ---------------------------------------------------------------------------------
var app = builder.Build();

app.UseExceptionHandler();
// Gives empty error responses (415, 404 for an unknown URL, 405) the same ProblemDetails body as every other error.
app.UseStatusCodePages();
app.UseCors(FrontendCors.PolicyName);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

await app.InitializeDatabaseAsync();

app.Run();

// Exposes the implicit Program class so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
