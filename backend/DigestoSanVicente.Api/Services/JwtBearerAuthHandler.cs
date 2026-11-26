using System.Security.Claims;
using System.Text.Encodings.Web;
using DigestoSanVicente.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Api.Services;

public sealed class JwtBearerAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    JwtTokenService jwtService,
    IAuthRepository authRepository)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Bearer";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
        {
            return AuthenticateResult.NoResult();
        }

        var header = headerValues.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var token = header["Bearer ".Length..].Trim();
        var validated = jwtService.ValidateToken(token);
        if (!validated.IsValid)
        {
            return AuthenticateResult.Fail("Token inválido o expirado.");
        }

        // Verificar estado vivo del usuario, versión de sesión y ausencia de bloqueo
        var user = await authRepository.GetByIdAsync(validated.UserId, Context.RequestAborted);
        if (user is null || !user.Activo)
        {
            return AuthenticateResult.Fail("Usuario inactivo o inexistente.");
        }

        if (user.TokenVersion != validated.TokenVersion)
        {
            return AuthenticateResult.Fail("La sesión fue cerrada o revocada. Iniciá sesión nuevamente.");
        }

        if (user.BloqueadoHasta.HasValue && user.BloqueadoHasta.Value > DateTime.UtcNow)
        {
            return AuthenticateResult.Fail("La cuenta se encuentra bloqueada temporalmente.");
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Rol),
            new Claim("full_name", user.NombreCompleto),
            new Claim("must_change_password", user.DebeCambiarPassword ? "true" : "false")
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return AuthenticateResult.Success(ticket);
    }
}
