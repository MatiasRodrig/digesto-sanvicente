using System.Security.Cryptography;
using DigestoSanVicente.Api.Models;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Api.Services;

public sealed class PasswordHasherService(IOptions<AuthOptions> authOptions)
{
    private const string LegacyPrefix = "v1";

    private readonly Lazy<string> _dummyBcryptHash = new(() =>
        BCrypt.Net.BCrypt.EnhancedHashPassword(
            "DummyPassword-Digesto-TimingGuard-2026!",
            Math.Clamp(authOptions.Value.BcryptWorkFactor, 4, 15)));

    public int ConfiguredWorkFactor => Math.Clamp(authOptions.Value.BcryptWorkFactor, 4, 15);

    public string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("La contraseña no puede estar vacía.", nameof(password));
        }

        // EnhancedHashPassword aplica SHA-384 + BCrypt con salt aleatorio de 128 bits por contraseña
        return BCrypt.Net.BCrypt.EnhancedHashPassword(password, ConfiguredWorkFactor);
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        if (storedHash.StartsWith("$2", StringComparison.Ordinal))
        {
            try
            {
                return BCrypt.Net.BCrypt.EnhancedVerify(password, storedHash);
            }
            catch
            {
                return false;
            }
        }

        if (storedHash.StartsWith($"{LegacyPrefix}$", StringComparison.Ordinal))
        {
            return VerifyLegacyPbkdf2(password, storedHash);
        }

        return false;
    }

    public bool NeedsRehash(string storedHash)
    {
        if (string.IsNullOrWhiteSpace(storedHash))
        {
            return true;
        }

        if (storedHash.StartsWith($"{LegacyPrefix}$", StringComparison.Ordinal))
        {
            return true;
        }

        if (!storedHash.StartsWith("$2", StringComparison.Ordinal))
        {
            return true;
        }

        try
        {
            return BCrypt.Net.BCrypt.PasswordNeedsRehash(storedHash, ConfiguredWorkFactor);
        }
        catch
        {
            return true;
        }
    }

    public void VerifyDummy(string password)
    {
        try
        {
            _ = BCrypt.Net.BCrypt.EnhancedVerify(password ?? string.Empty, _dummyBcryptHash.Value);
        }
        catch
        {
            // Ignorado: solo iguala el tiempo de respuesta para evitar enumeración de usuarios
        }
    }

    public (bool IsValid, string? ErrorMessage) ValidatePasswordStrength(string? password, string? username = null)
    {
        if (string.IsNullOrEmpty(password))
        {
            return (false, "La contraseña no puede estar vacía.");
        }

        if (password.Length < 10)
        {
            return (false, "La contraseña debe tener al menos 10 caracteres.");
        }

        if (password.Length > 128)
        {
            return (false, "La contraseña no puede superar los 128 caracteres.");
        }

        if (!password.Any(char.IsUpper))
        {
            return (false, "La contraseña debe incluir al menos una letra mayúscula.");
        }

        if (!password.Any(char.IsLower))
        {
            return (false, "La contraseña debe incluir al menos una letra minúscula.");
        }

        if (!password.Any(char.IsDigit))
        {
            return (false, "La contraseña debe incluir al menos un número.");
        }

        if (!password.Any(c => !char.IsLetterOrDigit(c)))
        {
            return (false, "La contraseña debe incluir al menos un carácter especial (ej. ! @ # $ % _ -).");
        }

        if (!string.IsNullOrWhiteSpace(username) &&
            username.Trim().Length >= 3 &&
            password.Contains(username.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return (false, "La contraseña no puede contener tu nombre de usuario.");
        }

        return (true, null);
    }

    private static bool VerifyLegacyPbkdf2(string password, string storedHash)
    {
        var parts = storedHash.Split('$');
        if (parts.Length != 4 || parts[0] != LegacyPrefix)
        {
            return false;
        }

        if (!int.TryParse(parts[1], out int iterations) || iterations < 10_000)
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expectedHash = Convert.FromBase64String(parts[3]);
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }
}
