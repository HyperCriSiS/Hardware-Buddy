// SPDX-License-Identifier: MPL-2.0

using System.Security.Cryptography;
using System.Text;

namespace LibreHardwareMonitor.Avalonia.Monitoring.Services;

/// <summary>
/// Stores the web server password only as a salted PBKDF2 hash, so the settings file never holds it in plain text.
/// </summary>
public static class WebServerPassword
{
    private const int Iterations = 100_000;

    /// <summary>
    /// Hashes a password with a new random salt.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <returns>The salt and hash as "salt:hash" in Base64.</returns>
    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(Derive(password, salt));
    }

    /// <summary>
    /// Checks a password against a stored hash.
    /// </summary>
    /// <param name="password">The password a client sent.</param>
    /// <param name="hash">The stored "salt:hash".</param>
    /// <returns>True if they match.</returns>
    public static bool Verify(string password, string hash)
    {
        string[] parts = hash?.Split(':') ?? [];
        if (parts.Length != 2)
            return false;

        try
        {
            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] expected = Convert.FromBase64String(parts[1]);
            return CryptographicOperations.FixedTimeEquals(Derive(password, salt), expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] Derive(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password ?? string.Empty), salt, Iterations, HashAlgorithmName.SHA256, 32);
    }
}
