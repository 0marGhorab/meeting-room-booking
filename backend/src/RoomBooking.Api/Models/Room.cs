namespace RoomBooking.Api.Models;

public class Room
{
    public const int NameMaxLength = 100;

    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int Floor { get; set; }
}
