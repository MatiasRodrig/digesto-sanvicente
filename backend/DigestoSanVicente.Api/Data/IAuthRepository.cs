using DigestoSanVicente.Api.Models;

namespace DigestoSanVicente.Api.Data;

public interface IAuthRepository
{
    Task EnsureDefaultAdminAsync(CancellationToken ct = default);

    Task<UserRecord?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<UserRecord?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<UserInfoDto>> GetAllUsersAsync(CancellationToken ct = default);
    Task<int> CountActiveAdminsAsync(CancellationToken ct = default);
    Task<int> CountActiveUsersAsync(CancellationToken ct = default);

    Task<UserInfoDto> CreateUserAsync(CreateUserRequest request, string passwordHash, CancellationToken ct = default);
    Task<UserInfoDto?> UpdateUserAsync(int id, UpdateUserRequest request, CancellationToken ct = default);
    Task<bool> UpdatePasswordAsync(int id, string passwordHash, bool debeCambiarPassword, CancellationToken ct = default);
    Task<bool> DeleteUserAsync(int id, CancellationToken ct = default);

    Task<(int FailedAttempts, DateTime? LockedUntil)> RecordFailedLoginAsync(
        int id,
        int maxAttempts,
        TimeSpan lockoutDuration,
        CancellationToken ct = default);
    Task RecordLoginSuccessAsync(int id, string? upgradedPasswordHash = null, CancellationToken ct = default);
    Task<bool> UnlockUserAsync(int id, CancellationToken ct = default);
    Task<bool> RevokeSessionsAsync(int id, CancellationToken ct = default);

    Task LogAuditAsync(int? usuarioId, string username, string accion, string entidad, string? entidadId, string? detalle, CancellationToken ct = default);
    Task<IReadOnlyList<AuditoriaDto>> GetAuditLogAsync(int limit = 100, CancellationToken ct = default);
}
