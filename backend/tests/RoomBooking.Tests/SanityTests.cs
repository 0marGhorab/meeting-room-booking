namespace RoomBooking.Tests;

public class SanityTests
{
    [Fact]
    public void TestProject_ReferencesApiAssembly()
    {
        var apiAssemblyName = typeof(Program).Assembly.GetName().Name;

        Assert.Equal("RoomBooking.Api", apiAssemblyName);
    }
}
