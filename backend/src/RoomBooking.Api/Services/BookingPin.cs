using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace RoomBooking.Api.Services;

/// <summary>
/// The 4-digit PIN that protects a booking from being cancelled by anyone else. Only a salted
/// PBKDF2 hash is stored; the PIN itself is never saved or returned.
/// </summary>
public static partial class BookingPin
{
    public const int Length = 4;

    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;
    private const string Version = "v1";

    [GeneratedRegex("^[0-9]{4}$")] // [0-9], not \d: \d also matches other scripts' digits, e.g. "١٢٣٤"
    private static partial Regex Format();

    /// <summary>Exactly 4 ASCII digits, e.g. "0427".</summary>
    public static bool IsValidFormat(string? pin) => pin is not null && Format().IsMatch(pin);

    /// <summary>"v1.{iterations}.{salt}.{hash}" with a random salt per booking.</summary>
    public static string Hash(string pin)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(pin, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Version}.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    /// <summary>Compares in constant time. A missing or unreadable stored hash never matches.</summary>
    public static bool Verify(string pin, string? storedHash)
    {
        var parts = storedHash?.Split('.');
        if (parts is not [Version, var iterationsText, var saltText, var hashText] || !int.TryParse(iterationsText, out var iterations))
        {
            return false;
        }

        var expected = Convert.FromBase64String(hashText);
        var actual = Rfc2898DeriveBytes.Pbkdf2(pin, Convert.FromBase64String(saltText), iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
