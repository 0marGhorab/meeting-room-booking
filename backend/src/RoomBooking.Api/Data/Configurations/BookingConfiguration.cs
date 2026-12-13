using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoomBooking.Api.Models;

namespace RoomBooking.Api.Data.Configurations;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.HasKey(b => b.Id);

        builder.Property(b => b.Title)
            .IsRequired()
            .HasMaxLength(Booking.TitleMaxLength);

        builder.Property(b => b.BookedBy)
            .IsRequired()
            .HasMaxLength(Booking.BookedByMaxLength);

        builder.Property(b => b.StartTime).IsRequired();
        builder.Property(b => b.EndTime).IsRequired();
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.PinHash).HasMaxLength(200);

        // Restrict: a room with bookings cannot be deleted, so booking history is never lost silently.
        builder.HasOne<Room>()
            .WithMany()
            .HasForeignKey(b => b.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        // Serves both the overlap check and the "bookings for a room on a day" query.
        builder.HasIndex(b => new { b.RoomId, b.StartTime, b.EndTime });
    }
}
