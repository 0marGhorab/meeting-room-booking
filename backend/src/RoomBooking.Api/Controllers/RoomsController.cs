using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using RoomBooking.Api.Dtos;
using RoomBooking.Api.Services;

namespace RoomBooking.Api.Controllers;

[ApiController]
[Route("api/rooms")]
[Produces("application/json")]
public sealed class RoomsController(IRoomService roomService, IBookingService bookingService) : ControllerBase
{
    /// <summary>Lists all meeting rooms.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RoomResponse>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<RoomResponse>> GetAll(CancellationToken cancellationToken) =>
        roomService.GetAllAsync(cancellationToken);

    /// <summary>Lists a room's bookings on a given office day, ordered by start time.</summary>
    /// <param name="id">The room id.</param>
    /// <param name="date">The office day, as <c>yyyy-MM-dd</c>. Required.</param>
    /// <param name="cancellationToken">Aborted when the client disconnects.</param>
    [HttpGet("{id:int}/bookings")]
    [ProducesResponseType<IReadOnlyList<BookingResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IReadOnlyList<BookingResponse>> GetBookings(
        int id,
        [FromQuery, Required(ErrorMessage = DateRequiredMessage)] DateOnly? date,
        CancellationToken cancellationToken) =>
        // [ApiController] has already returned 400 if date was missing or malformed.
        bookingService.GetForRoomAndDayAsync(id, date!.Value, cancellationToken);

    /// <summary>
    /// Finds rooms that are free for a slot and big enough for a group, best fit first (the smallest
    /// room that fits). The first room is the suggestion; an empty list means nothing fits.
    /// </summary>
    /// <param name="date">The office day, as <c>yyyy-MM-dd</c>.</param>
    /// <param name="startTime">Start, Cairo office time, as <c>HH:mm</c>.</param>
    /// <param name="endTime">End, Cairo office time, as <c>HH:mm</c>.</param>
    /// <param name="attendees">Number of people, 1 to 1000.</param>
    /// <param name="cancellationToken">Aborted when the client disconnects.</param>
    [HttpGet("available")]
    [ProducesResponseType<IReadOnlyList<RoomResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public Task<IReadOnlyList<RoomResponse>> GetAvailable(
        [FromQuery, Required(ErrorMessage = DateRequiredMessage)] DateOnly? date,
        [FromQuery, Required(ErrorMessage = StartTimeRequiredMessage)] TimeOnly? startTime,
        [FromQuery, Required(ErrorMessage = EndTimeRequiredMessage)] TimeOnly? endTime,
        [FromQuery, Required(ErrorMessage = AttendeesMessage), Range(1, MaxAttendees, ErrorMessage = AttendeesMessage)] int? attendees,
        CancellationToken cancellationToken) =>
        // [ApiController] has already returned 400 for a missing or malformed parameter.
        roomService.FindAvailableAsync(date!.Value, startTime!.Value, endTime!.Value, attendees!.Value, cancellationToken);

    // [Required] (validation) and not [BindRequired] (binding): with [BindRequired] a malformed date is
    // reported twice, as "not valid" and as "required".
    private const string DateRequiredMessage = "The 'date' query parameter is required. Use the format yyyy-MM-dd.";
    private const string StartTimeRequiredMessage = "Start time is required. Use the format HH:mm.";
    private const string EndTimeRequiredMessage = "End time is required. Use the format HH:mm.";
    private const int MaxAttendees = 1000;
    private const string AttendeesMessage = "Number of attendees must be between 1 and 1000.";
}
