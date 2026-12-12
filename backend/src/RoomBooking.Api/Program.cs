using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;
using RoomBooking.Api.Infrastructure.Errors;
using RoomBooking.Api.Infrastructure.Locking;
using RoomBooking.Api.Infrastructure.Time;
using RoomBooking.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var officeTimeZone = OfficeTime.FindTimeZone(builder.Configuration["Office:TimeZoneId"]);
builder.Services.AddSingleton<IClock>(new OfficeClock(TimeProvider.System, officeTimeZone));

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("RoomBooking")));

// Singletons hold no request state and never depend on the scoped DbContext.
builder.Services.AddSingleton<IRoomLockProvider, RoomLockProvider>();
builder.Services.AddSingleton<BookingValidator>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IRoomService, RoomService>();

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ProblemDetailsCustomization.AddTraceId);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new OfficeDateTimeJsonConverter(officeTimeZone)))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = InvalidModelStateResponse.Create);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseExceptionHandler();

await app.InitializeDatabaseAsync();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();

// Exposes the implicit Program class so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
