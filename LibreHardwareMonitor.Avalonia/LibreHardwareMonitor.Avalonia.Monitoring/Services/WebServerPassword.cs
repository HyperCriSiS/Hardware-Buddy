// SPDX-License-Identifier: MPL-2.0

using System.Security.Cryptography;
using System.Text;

namespace LibreHardwareMonitor.Avalonia.Monitoring.Services;

/// <summary>
/// Stores the web server password only as a salted PBKDF2 hash, so the settings file never holds it in plain text.
/// </summary>
public static class WebServerPassword
{
    private const int Iterations = 600_000;

    /// <summary>
    /// Hashes a password with a new random salt.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <returns>The iterations, salt and hash as "iterations:salt:hash", salt and hash in Base64.</returns>
    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        return Iterations.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + Convert.ToBase64String(salt) + ":" +
               Convert.ToBase64String(Derive(password, salt, Iterations));
    }

    /// <summary>
    /// Checks a password against a stored hash.
    /// </summary>
    /// <param name="password">The password a client sent.</param>
    /// <param name="hash">The stored "iterations:salt:hash".</param>
    /// <returns>True if they match.</returns>
    public static bool Verify(string password, string hash)
    {
        string[] parts = hash?.Split(':') ?? [];
        if (parts.Length != 3 || !int.TryParse(parts[0], out int iterations) || iterations is < 1 or > 10_000_000)
            return false;

        try
        {
            byte[] salt = Convert.FromBase64String(parts[1]);
            byte[] expected = Convert.FromBase64String(parts[2]);
            return CryptographicOperations.FixedTimeEquals(Derive(password, salt, iterations), expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] Derive(string password, byte[] salt, int iterations)
    {
        return Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password ?? string.Empty), salt, iterations, HashAlgorithmName.SHA256, 32);
    }
}
