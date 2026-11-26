using Dapper;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace DigestoSanVicente.Api.Data;

public sealed class MariaDbAuthRepository(
    IConfiguration configuration,
    IOptions<AuthOptions> authOptions,
    PasswordHasherService hasher,
    ILogger<MariaDbAuthRepository> logger) : IAuthRepository
{
    private MySqlConnection CreateConnection()
    {
        var connStr = configuration.GetConnectionString("MariaDb")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:MariaDb en la configuración.");
        return new MySqlConnection(connStr);
    }

    private const string SelectUserColumns =
        """
        id AS Id,
        username AS Username,
        nombre_completo AS NombreCompleto,
        email AS Email,
        password_hash AS PasswordHash,
        rol AS Rol,
        activo AS Activo,
        debe_cambiar_password AS DebeCambiarPassword,
        intentos_fallidos AS IntentosFallidos,
        CASE
            WHEN bloqueado_hasta IS NOT NULL AND bloqueado_hasta > NOW()
                THEN TIMESTAMPDIFF(SECOND, NOW(), bloqueado_hasta)
            ELSE 0
        END AS LockRemainingSeconds,
        token_version AS TokenVersion,
        ultimo_acceso AS UltimoAcceso,
        created_at AS CreatedAt
        """;

    public async Task EnsureDefaultAdminAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int userCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM usuarios;");
        if (userCount > 0)
        {
            return;
        }

        var opts = authOptions.Value;
        var hash = hasher.HashPassword(opts.DefaultAdminPassword);

        await conn.ExecuteAsync(
            """
            INSERT INTO usuarios (username, nombre_completo, email, password_hash, rol, activo, debe_cambiar_password, intentos_fallidos, token_version)
            VALUES (@Username, @NombreCompleto, NULL, @PasswordHash, @Rol, 1, 1, 0, 1);
            """,
            new
            {
                Username = opts.DefaultAdminUsername.Trim().ToLowerInvariant(),
                NombreCompleto = opts.DefaultAdminName,
                PasswordHash = hash,
                Rol = Roles.Admin
            });

        logger.LogWarning(
            "Se creó el usuario administrador inicial '{Username}'. Cambiá la contraseña predeterminada tras el primer ingreso.",
            opts.DefaultAdminUsername);
    }

    public async Task<UserRecord?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var row = await conn.QuerySingleOrDefaultAsync<UserRow>(
            $"""
            SELECT {SelectUserColumns}
            FROM usuarios
            WHERE LOWER(username) = LOWER(@Username)
            LIMIT 1;
            """,
            new { Username = username.Trim() });

        return row is null ? null : MapRecord(row);
    }

    public async Task<UserRecord?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var row = await conn.QuerySingleOrDefaultAsync<UserRow>(
            $"""
            SELECT {SelectUserColumns}
            FROM usuarios
            WHERE id = @Id
            LIMIT 1;
            """,
            new { Id = id });

        return row is null ? null : MapRecord(row);
    }

    public async Task<IReadOnlyList<UserInfoDto>> GetAllUsersAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var rows = await conn.QueryAsync<UserRow>(
            $"""
            SELECT {SelectUserColumns}
            FROM usuarios
            ORDER BY FIELD(rol, 'Admin', 'Editor', 'Consulta'), username ASC;
            """);

        return rows.Select(r => ToDto(MapRecord(r))).ToList();
    }

    public async Task<int> CountActiveAdminsAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM usuarios WHERE rol = 'Admin' AND activo = 1;");
    }

    public async Task<int> CountActiveUsersAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM usuarios WHERE activo = 1;");
    }

    public async Task<UserInfoDto> CreateUserAsync(CreateUserRequest request, string passwordHash, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var normalizedUsername = request.Username.Trim().ToLowerInvariant();
        var normalizedRole = Roles.Normalize(request.Rol);

        try
        {
            var id = await conn.ExecuteScalarAsync<int>(
                """
                INSERT INTO usuarios (username, nombre_completo, email, password_hash, rol, activo, debe_cambiar_password, intentos_fallidos, token_version)
                VALUES (@Username, @NombreCompleto, @Email, @PasswordHash, @Rol, @Activo, @DebeCambiarPassword, 0, 1);
                SELECT LAST_INSERT_ID();
                """,
                new
                {
                    Username = normalizedUsername,
                    NombreCompleto = request.NombreCompleto.Trim(),
                    Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                    PasswordHash = passwordHash,
                    Rol = normalizedRole,
                    Activo = request.Activo ? 1 : 0,
                    DebeCambiarPassword = request.DebeCambiarPassword ? 1 : 0
                });

            var created = await GetByIdAsync(id, ct);
            return ToDto(created!);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe un usuario con el nombre '{normalizedUsername}'.");
        }
    }

    public async Task<UserInfoDto?> UpdateUserAsync(int id, UpdateUserRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var existing = await GetByIdAsync(id, ct);
        if (existing is null) return null;

        var normalizedRole = Roles.Normalize(request.Rol);
        bool invalidateSessions = !request.Activo || !string.Equals(existing.Rol, normalizedRole, StringComparison.Ordinal);

        await conn.ExecuteAsync(
            """
            UPDATE usuarios
            SET nombre_completo = @NombreCompleto,
                email = @Email,
                rol = @Rol,
                activo = @Activo,
                token_version = CASE WHEN @InvalidateSessions = 1 THEN token_version + 1 ELSE token_version END
            WHERE id = @Id;
            """,
            new
            {
                Id = id,
                NombreCompleto = request.NombreCompleto.Trim(),
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                Rol = normalizedRole,
                Activo = request.Activo ? 1 : 0,
                InvalidateSessions = invalidateSessions ? 1 : 0
            });

        var updated = await GetByIdAsync(id, ct);
        return updated is null ? null : ToDto(updated);
    }

    public async Task<bool> UpdatePasswordAsync(int id, string passwordHash, bool debeCambiarPassword, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            """
            UPDATE usuarios
            SET password_hash = @PasswordHash,
                debe_cambiar_password = @DebeCambiarPassword,
                intentos_fallidos = 0,
                bloqueado_hasta = NULL,
                token_version = token_version + 1
            WHERE id = @Id;
            """,
            new
            {
                Id = id,
                PasswordHash = passwordHash,
                DebeCambiarPassword = debeCambiarPassword ? 1 : 0
            });

        return affected > 0;
    }

    public async Task<bool> DeleteUserAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        int affected = await conn.ExecuteAsync("DELETE FROM usuarios WHERE id = @Id;", new { Id = id });
        return affected > 0;
    }

    public async Task<(int FailedAttempts, DateTime? LockedUntil)> RecordFailedLoginAsync(
        int id,
        int maxAttempts,
        TimeSpan lockoutDuration,
        CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var current = await GetByIdAsync(id, ct);
        if (current is null) return (0, null);

        int nextAttempts = current.IntentosFallidos + 1;
        bool shouldLock = nextAttempts >= Math.Max(1, maxAttempts);
        int lockoutSeconds = shouldLock ? Math.Max(60, (int)Math.Ceiling(lockoutDuration.TotalSeconds)) : 0;

        await conn.ExecuteAsync(
            """
            UPDATE usuarios
            SET intentos_fallidos = @NextAttempts,
                bloqueado_hasta = CASE
                    WHEN @LockoutSeconds > 0 THEN DATE_ADD(NOW(), INTERVAL @LockoutSeconds SECOND)
                    ELSE bloqueado_hasta
                END
            WHERE id = @Id;
            """,
            new { Id = id, NextAttempts = nextAttempts, LockoutSeconds = lockoutSeconds });

        DateTime? lockedUntil = shouldLock ? DateTime.UtcNow.AddSeconds(lockoutSeconds) : null;
        return (nextAttempts, lockedUntil);
    }

    public async Task RecordLoginSuccessAsync(int id, string? upgradedPasswordHash = null, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        await conn.ExecuteAsync(
            """
            UPDATE usuarios
            SET ultimo_acceso = CURRENT_TIMESTAMP,
                intentos_fallidos = 0,
                bloqueado_hasta = NULL,
                password_hash = COALESCE(@UpgradedPasswordHash, password_hash)
            WHERE id = @Id;
            """,
            new { Id = id, UpgradedPasswordHash = upgradedPasswordHash });
    }

    public async Task<bool> UnlockUserAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            """
            UPDATE usuarios
            SET intentos_fallidos = 0,
                bloqueado_hasta = NULL
            WHERE id = @Id;
            """,
            new { Id = id });

        return affected > 0;
    }

    public async Task<bool> RevokeSessionsAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            "UPDATE usuarios SET token_version = token_version + 1 WHERE id = @Id;",
            new { Id = id });

        return affected > 0;
    }

    public async Task LogAuditAsync(
        int? usuarioId,
        string username,
        string accion,
        string entidad,
        string? entidadId,
        string? detalle,
        CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync(
            """
            INSERT INTO auditoria_admin (usuario_id, username, accion, entidad, entidad_id, detalle)
            VALUES (@UsuarioId, @Username, @Accion, @Entidad, @EntidadId, @Detalle);
            """,
            new
            {
                UsuarioId = usuarioId,
                Username = username,
                Accion = accion,
                Entidad = entidad,
                EntidadId = entidadId,
                Detalle = detalle
            });
    }

    public async Task<IReadOnlyList<AuditoriaDto>> GetAuditLogAsync(int limit = 100, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var clamped = Math.Clamp(limit, 1, 500);
        var rows = await conn.QueryAsync<AuditoriaDto>(
            """
            SELECT
                id AS Id,
                usuario_id AS UsuarioId,
                username AS Username,
                accion AS Accion,
                entidad AS Entidad,
                entidad_id AS EntidadId,
                detalle AS Detalle,
                created_at AS CreatedAt
            FROM auditoria_admin
            ORDER BY id DESC
            LIMIT @Limit;
            """,
            new { Limit = clamped });

        return rows.ToList();
    }

    private static UserRecord MapRecord(UserRow r) => new()
    {
        Id = r.Id,
        Username = r.Username,
        NombreCompleto = r.NombreCompleto,
        Email = r.Email,
        PasswordHash = r.PasswordHash,
        Rol = r.Rol,
        Activo = r.Activo,
        DebeCambiarPassword = r.DebeCambiarPassword,
        IntentosFallidos = r.IntentosFallidos,
        BloqueadoHasta = r.LockRemainingSeconds > 0 ? DateTime.UtcNow.AddSeconds(r.LockRemainingSeconds) : null,
        TokenVersion = r.TokenVersion > 0 ? r.TokenVersion : 1,
        UltimoAcceso = r.UltimoAcceso,
        CreatedAt = r.CreatedAt
    };

    private static UserInfoDto ToDto(UserRecord u) => new(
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

    private sealed class UserRow
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string NombreCompleto { get; set; } = "";
        public string? Email { get; set; }
        public string PasswordHash { get; set; } = "";
        public string Rol { get; set; } = Roles.Editor;
        public bool Activo { get; set; }
        public bool DebeCambiarPassword { get; set; }
        public int IntentosFallidos { get; set; }
        public long LockRemainingSeconds { get; set; }
        public int TokenVersion { get; set; } = 1;
        public DateTime? UltimoAcceso { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
