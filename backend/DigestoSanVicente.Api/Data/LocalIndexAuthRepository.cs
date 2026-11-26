using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Api.Data;

public sealed class LocalIndexAuthRepository(
    IOptions<AuthOptions> authOptions,
    PasswordHasherService hasher) : IAuthRepository
{
    private readonly object _lock = new();
    private readonly List<UserRecord> _users = [];
    private readonly List<AuditoriaDto> _auditLogs = [];
    private int _nextUserId = 1;
    private long _nextAuditId = 1;

    public Task EnsureDefaultAdminAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_users.Count > 0) return Task.CompletedTask;

            var opts = authOptions.Value;
            _users.Add(new UserRecord
            {
                Id = _nextUserId++,
                Username = opts.DefaultAdminUsername.Trim().ToLowerInvariant(),
                NombreCompleto = opts.DefaultAdminName,
                Email = null,
                PasswordHash = hasher.HashPassword(opts.DefaultAdminPassword),
                Rol = Roles.Admin,
                Activo = true,
                DebeCambiarPassword = true,
                IntentosFallidos = 0,
                BloqueadoHasta = null,
                TokenVersion = 1,
                CreatedAt = DateTime.UtcNow
            });
        }
        return Task.CompletedTask;
    }

    public Task<UserRecord?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var u = _users.FirstOrDefault(x => x.Username.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(u is null ? null : Clone(u));
        }
    }

    public Task<UserRecord?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var u = _users.FirstOrDefault(x => x.Id == id);
            return Task.FromResult(u is null ? null : Clone(u));
        }
    }

    public Task<IReadOnlyList<UserInfoDto>> GetAllUsersAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            IReadOnlyList<UserInfoDto> list = _users
                .OrderBy(u => u.Rol == Roles.Admin ? 0 : u.Rol == Roles.Editor ? 1 : 2)
                .ThenBy(u => u.Username, StringComparer.OrdinalIgnoreCase)
                .Select(ToDto)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> CountActiveAdminsAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_users.Count(u => u.Rol == Roles.Admin && u.Activo));
        }
    }

    public Task<int> CountActiveUsersAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_users.Count(u => u.Activo));
        }
    }

    public Task<UserInfoDto> CreateUserAsync(CreateUserRequest request, string passwordHash, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var username = request.Username.Trim().ToLowerInvariant();
            if (_users.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe un usuario con el nombre '{username}'.");
            }

            var user = new UserRecord
            {
                Id = _nextUserId++,
                Username = username,
                NombreCompleto = request.NombreCompleto.Trim(),
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                PasswordHash = passwordHash,
                Rol = Roles.Normalize(request.Rol),
                Activo = request.Activo,
                DebeCambiarPassword = request.DebeCambiarPassword,
                IntentosFallidos = 0,
                BloqueadoHasta = null,
                TokenVersion = 1,
                CreatedAt = DateTime.UtcNow
            };
            _users.Add(user);
            return Task.FromResult(ToDto(user));
        }
    }

    public Task<UserInfoDto?> UpdateUserAsync(int id, UpdateUserRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var user = _users.FirstOrDefault(u => u.Id == id);
            if (user is null) return Task.FromResult<UserInfoDto?>(null);

            var normalizedRole = Roles.Normalize(request.Rol);
            if (!request.Activo || !string.Equals(user.Rol, normalizedRole, StringComparison.Ordinal))
            {
                user.TokenVersion++;
            }

            user.NombreCompleto = request.NombreCompleto.Trim();
            user.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
            user.Rol = normalizedRole;
            user.Activo = request.Activo;
            return Task.FromResult<UserInfoDto?>(ToDto(user));
        }
    }

    public Task<bool> UpdatePasswordAsync(int id, string passwordHash, bool debeCambiarPassword, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var user = _users.FirstOrDefault(u => u.Id == id);
            if (user is null) return Task.FromResult(false);

            user.PasswordHash = passwordHash;
            user.DebeCambiarPassword = debeCambiarPassword;
            user.IntentosFallidos = 0;
            user.BloqueadoHasta = null;
            user.TokenVersion++;
            return Task.FromResult(true);
        }
    }

    public Task<bool> DeleteUserAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var removed = _users.RemoveAll(u => u.Id == id);
            return Task.FromResult(removed > 0);
        }
    }

    public Task<(int FailedAttempts, DateTime? LockedUntil)> RecordFailedLoginAsync(
        int id,
        int maxAttempts,
        TimeSpan lockoutDuration,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            var user = _users.FirstOrDefault(u => u.Id == id);
            if (user is null) return Task.FromResult<(int, DateTime?)>((0, null));

            user.IntentosFallidos++;
            DateTime? lockedUntil = null;
            if (user.IntentosFallidos >= Math.Max(1, maxAttempts))
            {
                lockedUntil = DateTime.UtcNow.Add(lockoutDuration);
                user.BloqueadoHasta = lockedUntil;
            }
            return Task.FromResult((user.IntentosFallidos, lockedUntil));
        }
    }

    public Task RecordLoginSuccessAsync(int id, string? upgradedPasswordHash = null, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var user = _users.FirstOrDefault(u => u.Id == id);
            if (user is not null)
            {
                user.UltimoAcceso = DateTime.UtcNow;
                user.IntentosFallidos = 0;
                user.BloqueadoHasta = null;
                if (!string.IsNullOrWhiteSpace(upgradedPasswordHash))
                {
                    user.PasswordHash = upgradedPasswordHash;
                }
            }
            return Task.CompletedTask;
        }
    }

    public Task<bool> UnlockUserAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var user = _users.FirstOrDefault(u => u.Id == id);
            if (user is null) return Task.FromResult(false);

            user.IntentosFallidos = 0;
            user.BloqueadoHasta = null;
            return Task.FromResult(true);
        }
    }

    public Task<bool> RevokeSessionsAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var user = _users.FirstOrDefault(u => u.Id == id);
            if (user is null) return Task.FromResult(false);

            user.TokenVersion++;
            return Task.FromResult(true);
        }
    }

    public Task LogAuditAsync(
        int? usuarioId,
        string username,
        string accion,
        string entidad,
        string? entidadId,
        string? detalle,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            _auditLogs.Add(new AuditoriaDto(
                _nextAuditId++,
                usuarioId,
                username,
                accion,
                entidad,
                entidadId,
                detalle,
                DateTime.UtcNow));
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditoriaDto>> GetAuditLogAsync(int limit = 100, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var clamped = Math.Clamp(limit, 1, 500);
            IReadOnlyList<AuditoriaDto> list = _auditLogs
                .OrderByDescending(a => a.Id)
                .Take(clamped)
                .ToList();
            return Task.FromResult(list);
        }
    }

    private static UserRecord Clone(UserRecord u) => new()
    {
        Id = u.Id,
        Username = u.Username,
        NombreCompleto = u.NombreCompleto,
        Email = u.Email,
        PasswordHash = u.PasswordHash,
        Rol = u.Rol,
        Activo = u.Activo,
        DebeCambiarPassword = u.DebeCambiarPassword,
        IntentosFallidos = u.IntentosFallidos,
        BloqueadoHasta = u.BloqueadoHasta,
        TokenVersion = u.TokenVersion,
        UltimoAcceso = u.UltimoAcceso,
        CreatedAt = u.CreatedAt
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
}
