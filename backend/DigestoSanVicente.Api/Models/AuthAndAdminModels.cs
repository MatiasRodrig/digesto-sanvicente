namespace DigestoSanVicente.Api.Models;

public sealed class AuthOptions
{
    public string JwtSecret { get; set; } = "DigestoSanVicente-HCD-2026-DevSecretKey-CambiarEnProduccion!";
    public string Issuer { get; set; } = "DigestoSanVicente.Api";
    public string Audience { get; set; } = "DigestoSanVicente.Web";
    public int TokenExpirationHours { get; set; } = 8;
    public int BcryptWorkFactor { get; set; } = 12;
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    public int LoginRateLimitPermits { get; set; } = 10;
    public int LoginRateLimitWindowMinutes { get; set; } = 5;
    public string DefaultAdminUsername { get; set; } = "admin";
    public string DefaultAdminPassword { get; set; } = "AdminDigesto2026!";
    public string DefaultAdminName { get; set; } = "Administrador Digesto HCD";
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Editor = "Editor";
    public const string Consulta = "Consulta";

    public static readonly string[] All = [Admin, Editor, Consulta];

    public static bool IsValid(string? rol) =>
        !string.IsNullOrWhiteSpace(rol) &&
        All.Any(r => r.Equals(rol.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string Normalize(string rol) =>
        All.First(r => r.Equals(rol.Trim(), StringComparison.OrdinalIgnoreCase));
}

public sealed class UserRecord
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string NombreCompleto { get; set; } = "";
    public string? Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public string Rol { get; set; } = Roles.Editor;
    public bool Activo { get; set; } = true;
    public bool DebeCambiarPassword { get; set; }
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHasta { get; set; }
    public int TokenVersion { get; set; } = 1;
    public DateTime? UltimoAcceso { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed record UserInfoDto(
    int Id,
    string Username,
    string NombreCompleto,
    string? Email,
    string Rol,
    bool Activo,
    bool DebeCambiarPassword,
    int IntentosFallidos,
    DateTime? BloqueadoHasta,
    DateTime? UltimoAcceso,
    DateTime CreatedAt
);

public sealed record LoginRequest(string Username, string Password);

public sealed record LoginResponse(
    string Token,
    DateTime ExpiresAt,
    UserInfoDto User
);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ChangePasswordResponse(
    string Message,
    string Token,
    DateTime ExpiresAt,
    UserInfoDto User
);

public sealed record CreateUserRequest(
    string Username,
    string NombreCompleto,
    string? Email,
    string Password,
    string Rol,
    bool Activo = true,
    bool DebeCambiarPassword = true
);

public sealed record UpdateUserRequest(
    string NombreCompleto,
    string? Email,
    string Rol,
    bool Activo
);

public sealed record ResetPasswordRequest(
    string NewPassword,
    bool DebeCambiarPassword = true
);

public sealed record AuditoriaDto(
    long Id,
    int? UsuarioId,
    string Username,
    string Accion,
    string Entidad,
    string? EntidadId,
    string? Detalle,
    DateTime CreatedAt
);

public sealed record AdminDashboardDto(
    int TotalRamas,
    int TotalOrdenanzas,
    int TotalDocumentos,
    int AutoridadesPendientes,
    int PaginasPendientes,
    int DocumentosInstitucionalesPendientes,
    int TotalBoletines,
    int TotalConsolidaciones,
    int TotalUsuariosActivos,
    string ModoAlmacenamiento
);

public sealed record UpsertAutoridadRequest(
    string Cargo,
    string? NombreCompleto,
    string? Area,
    string? FotoUrl,
    int Orden,
    bool Activo = true
);

public sealed record UpsertPaginaRequest(
    string Slug,
    string Titulo,
    string? Resumen,
    string? ContenidoHtml,
    bool Pendiente,
    int Orden
);

public sealed record UpsertDocumentoInstitucionalRequest(
    string Categoria,
    string Titulo,
    string? Descripcion,
    string? RutaArchivo,
    bool Pendiente,
    int Orden
);

public sealed record UpsertBoletinRequest(
    int Anio,
    string Numero,
    string? FechaPublicacion,
    string Titulo,
    string? RutaArchivo
);

public sealed record UpsertConsolidacionRequest(
    string NumeroEdicion,
    int Anio,
    string Titulo,
    string Estado,
    string? Descripcion,
    string? RutaProyecto
);

public sealed record UpsertRamaRequest(
    string NumeroRomano,
    int Orden,
    string Nombre,
    string CarpetaOrigen,
    string? Descripcion
);

public sealed record NewOrdenanzaDocumentoInput(
    string TipoDocumento,
    string Etiqueta,
    int OrdenVisual,
    string NombreArchivo,
    string RutaRelativa,
    string Extension,
    long TamanoBytes,
    string? TextoExtraido,
    bool EsPrincipal
);

public sealed record CreateOrdenanzaRequest(
    int RamaId,
    int? Numero,
    string? NumeroAnterior,
    int? Anio,
    string? TipoNorma,
    string Titulo,
    string? TemaGeneral,
    string? Estado,
    string? FechaSancion,
    string? Observaciones,
    string? TipoBoletin,
    string? NumeroBoletin,
    string? FechaPublicacion,
    string? PaginaBoletin,
    string? TipoPromulgacion,
    string? DecretoPromulgatorio,
    string? FechaPromulgacion,
    string? AniosAntecedentes,
    string? NormasAntecedentes
);

public sealed record UpdateOrdenanzaRequest(
    int RamaId,
    int Numero,
    string? NumeroAnterior,
    int? Anio,
    string TipoNorma,
    string Titulo,
    string? TemaGeneral,
    string Estado,
    string? FechaSancion,
    string? Observaciones,
    string? TipoBoletin,
    string? NumeroBoletin,
    string? FechaPublicacion,
    string? PaginaBoletin,
    string? TipoPromulgacion,
    string? DecretoPromulgatorio,
    string? FechaPromulgacion,
    string? AniosAntecedentes,
    string? NormasAntecedentes
);
