using RoomBooking.Api.Services;

namespace RoomBooking.Tests.Services;

public class BookingPinTests
{
    [Fact]
    public void Hash_IsSaltedAndVerifiable_AndNeverContainsThePin()
    {
        var first = BookingPin.Hash("0427");
        var second = BookingPin.Hash("0427");

        Assert.NotEqual(first, second); // a random salt per booking
        Assert.StartsWith("v1.", first);
        Assert.DoesNotContain("0427", first);
        Assert.True(BookingPin.Verify("0427", first));
        Assert.True(BookingPin.Verify("0427", second));
        Assert.False(BookingPin.Verify("0428", first));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("v2.1.AAAA.AAAA")]
    public void Verify_WithMissingOrUnknownHash_NeverMatches(string? storedHash)
    {
        Assert.False(BookingPin.Verify("1234", storedHash));
    }

    [Theory]
    [InlineData("0000", true)]
    [InlineData("1234", true)]
    [InlineData("123", false)]
    [InlineData("12345", false)]
    [InlineData("12 4", false)]
    [InlineData("١٢٣٤", false)]
    [InlineData(null, false)]
    public void IsValidFormat_AcceptsExactlyFourAsciiDigits(string? pin, bool valid)
    {
        Assert.Equal(valid, BookingPin.IsValidFormat(pin));
    }
}
