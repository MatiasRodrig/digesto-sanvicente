using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DigestoSanVicente.Api.Models;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Api.Services;

public sealed record TokenValidationResult(
    bool IsValid,
    int UserId,
    string Username,
    string FullName,
    string Role,
    int TokenVersion
);

public sealed class JwtTokenService(IOptions<AuthOptions> authOptions)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static string ValidateSecret(AuthOptions opts)
    {
        if (string.IsNullOrWhiteSpace(opts.JwtSecret) || opts.JwtSecret.Length < 32)
        {
            throw new InvalidOperationException("Auth:JwtSecret debe tener al menos 32 caracteres.");
        }
        return opts.JwtSecret;
    }

    public (string Token, DateTime ExpiresAt) GenerateToken(UserRecord user)
    {
        var opts = authOptions.Value;
        var secret = ValidateSecret(opts);
        var now = DateTime.UtcNow;
        var expiresAt = now.AddHours(Math.Clamp(opts.TokenExpirationHours, 1, 168));

        var header = new Dictionary<string, object>
        {
            ["alg"] = "HS256",
            ["typ"] = "JWT"
        };

        var payload = new Dictionary<string, object>
        {
            ["jti"] = Guid.NewGuid().ToString("N"),
            ["sub"] = user.Id.ToString(),
            ["unique_name"] = user.Username,
            ["name"] = user.NombreCompleto,
            ["role"] = user.Rol,
            ["tv"] = user.TokenVersion,
            ["iss"] = opts.Issuer,
            ["aud"] = opts.Audience,
            ["iat"] = new DateTimeOffset(now).ToUnixTimeSeconds(),
            ["exp"] = new DateTimeOffset(expiresAt).ToUnixTimeSeconds()
        };

        var headerEncoded = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(header, JsonOptions));
        var payloadEncoded = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions));
        var signingInput = $"{headerEncoded}.{payloadEncoded}";
        var signature = ComputeSignature(signingInput, secret);

        return ($"{signingInput}.{signature}", expiresAt);
    }

    public TokenValidationResult ValidateToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return Invalid();
        }

        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return Invalid();
        }

        var opts = authOptions.Value;
        var secret = ValidateSecret(opts);
        var signingInput = $"{parts[0]}.{parts[1]}";
        var expectedSig = ComputeSignatureBytes(signingInput, secret);
        byte[] actualSig;

        try
        {
            actualSig = Base64UrlDecode(parts[2]);
        }
        catch
        {
            return Invalid();
        }

        if (actualSig.Length != expectedSig.Length || !CryptographicOperations.FixedTimeEquals(actualSig, expectedSig))
        {
            return Invalid();
        }

        try
        {
            var headerBytes = Base64UrlDecode(parts[0]);
            using var headerDoc = JsonDocument.Parse(headerBytes);
            if (!headerDoc.RootElement.TryGetProperty("alg", out var algEl) ||
                !string.Equals(algEl.GetString(), "HS256", StringComparison.Ordinal))
            {
                return Invalid();
            }

            var payloadBytes = Base64UrlDecode(parts[1]);
            using var payloadDoc = JsonDocument.Parse(payloadBytes);
            var root = payloadDoc.RootElement;

            if (!root.TryGetProperty("iss", out var issEl) || issEl.GetString() != opts.Issuer)
            {
                return Invalid();
            }

            if (!root.TryGetProperty("aud", out var audEl) || audEl.GetString() != opts.Audience)
            {
                return Invalid();
            }

            if (!root.TryGetProperty("exp", out var expEl) || !expEl.TryGetInt64(out long expUnix))
            {
                return Invalid();
            }

            var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (expUnix <= nowUnix)
            {
                return Invalid();
            }

            if (!root.TryGetProperty("sub", out var subEl) || !int.TryParse(subEl.GetString(), out int userId))
            {
                return Invalid();
            }

            if (!root.TryGetProperty("tv", out var tvEl) || !tvEl.TryGetInt32(out int tokenVersion) || tokenVersion <= 0)
            {
                return Invalid();
            }

            var username = root.TryGetProperty("unique_name", out var unEl) ? unEl.GetString() ?? "" : "";
            var fullName = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? "" : "";
            var role = root.TryGetProperty("role", out var roleEl) ? roleEl.GetString() ?? "" : "";

            if (string.IsNullOrWhiteSpace(username) || !Roles.IsValid(role))
            {
                return Invalid();
            }

            return new TokenValidationResult(true, userId, username, fullName, Roles.Normalize(role), tokenVersion);
        }
        catch
        {
            return Invalid();
        }
    }

    private static TokenValidationResult Invalid() => new(false, 0, "", "", "", 0);

    private static string ComputeSignature(string signingInput, string secret) =>
        Base64UrlEncode(ComputeSignatureBytes(signingInput, secret));

    private static byte[] ComputeSignatureBytes(string signingInput, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var inputBytes = Encoding.UTF8.GetBytes(signingInput);
        using var hmac = new HMACSHA256(keyBytes);
        return hmac.ComputeHash(inputBytes);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }
}
