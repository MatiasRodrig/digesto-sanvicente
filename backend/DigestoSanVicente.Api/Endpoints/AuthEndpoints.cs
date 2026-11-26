using System.Security.Claims;
using DigestoSanVicente.Api.Data;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");

        auth.MapPost("/login", async (
            LoginRequest request,
            HttpContext httpContext,
            IAuthRepository authRepo,
            PasswordHasherService hasher,
            JwtTokenService jwt,
            IOptions<AuthOptions> authOptions,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest(new { error = "Ingresá usuario y contraseña." });
            }

            var ip = GetClientIp(httpContext);
            var opts = authOptions.Value;
            var user = await authRepo.GetByUsernameAsync(request.Username, ct);

            if (user is null)
            {
                hasher.VerifyDummy(request.Password);
                await authRepo.LogAuditAsync(null, request.Username.Trim(), "LOGIN_FALLIDO", "usuarios", null, $"Intento fallido con usuario inexistente (IP: {ip})", ct);
                return Results.Json(new { error = "Usuario o contraseña incorrectos." }, statusCode: StatusCodes.Status401Unauthorized);
            }

            if (!user.Activo)
            {
                hasher.VerifyDummy(request.Password);
                await authRepo.LogAuditAsync(user.Id, user.Username, "LOGIN_FALLIDO", "usuarios", user.Id.ToString(), $"Intento sobre cuenta desactivada (IP: {ip})", ct);
                return Results.Json(new { error = "Tu cuenta está desactivada. Contactá a un administrador." }, statusCode: StatusCodes.Status403Forbidden);
            }

            if (user.BloqueadoHasta.HasValue && user.BloqueadoHasta.Value > DateTime.UtcNow)
            {
                var remainingMin = Math.Max(1, (int)Math.Ceiling((user.BloqueadoHasta.Value - DateTime.UtcNow).TotalMinutes));
                await authRepo.LogAuditAsync(user.Id, user.Username, "LOGIN_BLOQUEADO", "usuarios", user.Id.ToString(), $"Intento mientras la cuenta está bloqueada (IP: {ip})", ct);
                return Results.Json(
                    new
                    {
                        error = $"Cuenta bloqueada temporalmente por seguridad. Intentá nuevamente en {remainingMin} minuto(s) o solicitá el desbloqueo a un Administrador.",
                        lockedUntil = user.BloqueadoHasta.Value
                    },
                    statusCode: StatusCodes.Status423Locked);
            }

            if (!hasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                var (attempts, lockedUntil) = await authRepo.RecordFailedLoginAsync(
                    user.Id,
                    opts.MaxFailedLoginAttempts,
                    TimeSpan.FromMinutes(Math.Max(1, opts.LockoutMinutes)),
                    ct);

                if (lockedUntil.HasValue)
                {
                    await authRepo.LogAuditAsync(
                        user.Id,
                        user.Username,
                        "LOGIN_BLOQUEADO",
                        "usuarios",
                        user.Id.ToString(),
                        $"Cuenta bloqueada tras {attempts} intentos fallidos (IP: {ip})",
                        ct);
                    return Results.Json(
                        new
                        {
                            error = $"Se superó el máximo de {opts.MaxFailedLoginAttempts} intentos fallidos. La cuenta fue bloqueada por {Math.Max(1, opts.LockoutMinutes)} minutos.",
                            lockedUntil = lockedUntil.Value
                        },
                        statusCode: StatusCodes.Status423Locked);
                }

                await authRepo.LogAuditAsync(
                    user.Id,
                    user.Username,
                    "LOGIN_FALLIDO",
                    "usuarios",
                    user.Id.ToString(),
                    $"Contraseña incorrecta (intento {attempts}/{opts.MaxFailedLoginAttempts}, IP: {ip})",
                    ct);

                return Results.Json(new { error = "Usuario o contraseña incorrectos." }, statusCode: StatusCodes.Status401Unauthorized);
            }

            string? upgradedHash = hasher.NeedsRehash(user.PasswordHash)
                ? hasher.HashPassword(request.Password)
                : null;

            await authRepo.RecordLoginSuccessAsync(user.Id, upgradedHash, ct);
            await authRepo.LogAuditAsync(
                user.Id,
                user.Username,
                "LOGIN",
                "usuarios",
                user.Id.ToString(),
                upgradedHash is not null
                    ? $"Inicio de sesión ({user.Rol}, IP: {ip}, hash migrado a BCrypt)"
                    : $"Inicio de sesión ({user.Rol}, IP: {ip})",
                ct);

            var updated = await authRepo.GetByIdAsync(user.Id, ct) ?? user;
            var (token, expiresAt) = jwt.GenerateToken(updated);

            return Results.Ok(new LoginResponse(token, expiresAt, ToUserDto(updated)));
        })
        .AllowAnonymous()
        .RequireRateLimiting("login");

        auth.MapPost("/logout", async (
            HttpContext httpContext,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var userId = GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var ip = GetClientIp(httpContext);
            await authRepo.RevokeSessionsAsync(userId.Value, ct);
            await authRepo.LogAuditAsync(userId.Value, GetUsername(principal), "LOGOUT", "usuarios", userId.Value.ToString(), $"Cierre de sesión (IP: {ip})", ct);

            return Results.Ok(new { message = "Sesión cerrada correctamente." });
        }).RequireAuthorization("Authenticated");

        auth.MapGet("/me", async (
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var userId = GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var user = await authRepo.GetByIdAsync(userId.Value, ct);
            if (user is null || !user.Activo) return Results.Unauthorized();

            return Results.Ok(ToUserDto(user));
        }).RequireAuthorization("Authenticated");

        auth.MapPost("/change-password", async (
            ChangePasswordRequest request,
            HttpContext httpContext,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            PasswordHasherService hasher,
            JwtTokenService jwt,
            CancellationToken ct) =>
        {
            var userId = GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(request.CurrentPassword) || string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return Results.BadRequest(new { error = "Completá la contraseña actual y la nueva contraseña." });
            }

            if (request.CurrentPassword == request.NewPassword)
            {
                return Results.BadRequest(new { error = "La nueva contraseña debe ser diferente a la contraseña actual." });
            }

            var user = await authRepo.GetByIdAsync(userId.Value, ct);
            if (user is null || !user.Activo) return Results.Unauthorized();

            if (!hasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                return Results.BadRequest(new { error = "La contraseña actual es incorrecta." });
            }

            var (isValid, validationError) = hasher.ValidatePasswordStrength(request.NewPassword, user.Username);
            if (!isValid)
            {
                return Results.BadRequest(new { error = validationError });
            }

            var newHash = hasher.HashPassword(request.NewPassword);
            await authRepo.UpdatePasswordAsync(user.Id, newHash, false, ct);

            var ip = GetClientIp(httpContext);
            await authRepo.LogAuditAsync(user.Id, user.Username, "CHANGE_PASSWORD", "usuarios", user.Id.ToString(), $"Cambio de contraseña propio (IP: {ip})", ct);

            var updated = await authRepo.GetByIdAsync(user.Id, ct) ?? user;
            var (token, expiresAt) = jwt.GenerateToken(updated);

            return Results.Ok(new ChangePasswordResponse(
                "Contraseña actualizada correctamente con cifrado BCrypt.",
                token,
                expiresAt,
                ToUserDto(updated)));
        }).RequireAuthorization("Authenticated");
    }

    public static int? GetUserId(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out int id) ? id : null;
    }

    public static string GetUsername(ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.Name) ?? "desconocido";

    public static string GetClientIp(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";

    private static UserInfoDto ToUserDto(UserRecord u) => new(
        u.Id,
        u.Username,
        u.NombreCompleto,
        u.Email,
        u.Rol,
        u.Activo,
        u.DebeCambiarPassword,
        u.IntentosFallidos,
        u.BloqueadoHasta,
        u.UltimoAcceso,
        u.CreatedAt);
}
