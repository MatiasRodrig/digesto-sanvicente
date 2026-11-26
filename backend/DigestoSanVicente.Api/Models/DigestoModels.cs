namespace DigestoSanVicente.Api.Models;

public sealed class DigestoOptions
{
    public string RootPath { get; set; } = "../..";
    public string? UploadsPath { get; set; }
    public bool AutoInitializeDatabase { get; set; } = true;
    public bool AutoIndexOnStartup { get; set; } = true;
}

public sealed class StorageOptions
{
    public string Mode { get; set; } = "MariaDb";
}

public sealed record RamaDto(
    int Id,
    string NumeroRomano,
    int Orden,
    string Nombre,
    string CarpetaOrigen,
    string? Descripcion,
    int CantidadOrdenanzas
);

public sealed record OrdenanzaResumenDto(
    int Id,
    int RamaId,
    string RamaRomano,
    string RamaNombre,
    int Numero,
    string CodigoDigesto,
    string? NumeroAnterior,
    int? Anio,
    string? FechaSancion,
    string? AniosAntecedentes,
    string? NormasAntecedentes,
    string TipoNorma,
    string Titulo,
    string? TemaGeneral,
    string Estado,
    int CantidadAnexos,
    int CantidadDocumentos,
    bool TienePdf,
    bool TieneWord,
    string? ExtractoCoincidencia
);

public sealed record DocumentoDto(
    int Id,
    int OrdenanzaId,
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

public sealed record OrdenanzaDetalleDto(
    int Id,
    int RamaId,
    string RamaRomano,
    string RamaNombre,
    int Numero,
    string CodigoDigesto,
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
    string CarpetaRelativa,
    string? TextoCompleto,
    string? AntecedentesTexto,
    string? AniosAntecedentes,
    string? NormasAntecedentes,
    int CantidadAnexos,
    IReadOnlyList<DocumentoDto> Documentos
);

public sealed record BusquedaQuery(
    string? Q,
    string? Rama,
    string? Numero,
    string? NumeroAnterior,
    int? Anio,
    bool IncluirRefundidas,
    string? Tipo,
    bool? ConAnexos,
    string? Formato,
    string? Orden,
    int Page = 1,
    int PageSize = 12
);

public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int TotalItems,
    int Page,
    int PageSize,
    int TotalPages
);

public sealed record FiltrosDisponiblesDto(
    IReadOnlyList<RamaDto> Ramas,
    IReadOnlyList<string> TiposNorma,
    IReadOnlyList<int> Anios,
    IReadOnlyList<int> AniosTodos,
    IReadOnlyList<string> Formatos
);

public sealed record ResumenDigestoDto(
    int TotalRamas,
    int TotalOrdenanzas,
    int TotalDocumentos,
    int TotalConAnexos,
    string ModoAlmacenamiento,
    IReadOnlyList<RamaDto> Ramas
);

public sealed record AutoridadDto(
    int Id,
    string Cargo,
    string? NombreCompleto,
    string? Area,
    string? FotoUrl,
    int Orden,
    bool Activo,
    bool Pendiente
);

public sealed record PaginaInstitucionalDto(
    int Id,
    string Slug,
    string Titulo,
    string? Resumen,
    string? ContenidoHtml,
    bool Pendiente,
    int Orden
);

public sealed record DocumentoInstitucionalDto(
    int Id,
    string Categoria,
    string Titulo,
    string? Descripcion,
    string? RutaArchivo,
    bool Pendiente,
    int Orden
);

public sealed record BoletinOficialDto(
    int Id,
    int Anio,
    string Numero,
    string? FechaPublicacion,
    string Titulo,
    string? RutaArchivo
);

public sealed record ConsolidacionDto(
    int Id,
    string NumeroEdicion,
    int Anio,
    string Titulo,
    string Estado,
    string? Descripcion,
    string? RutaProyecto
);

// Internal indexing models
public sealed class IndexedRama
{
    public int Id { get; set; }
    public required string NumeroRomano { get; set; }
    public int Orden { get; set; }
    public required string Nombre { get; set; }
    public required string CarpetaOrigen { get; set; }
    public string? Descripcion { get; set; }
}

public sealed class IndexedDocumento
{
    public int Id { get; set; }
    public int OrdenanzaId { get; set; }
    public required string TipoDocumento { get; set; }
    public required string Etiqueta { get; set; }
    public int OrdenVisual { get; set; }
    public required string NombreArchivo { get; set; }
    public required string RutaRelativa { get; set; }
    public required string Extension { get; set; }
    public long TamanoBytes { get; set; }
    public string? TextoExtraido { get; set; }
    public bool EsPrincipal { get; set; }
}

public sealed class IndexedOrdenanza
{
    public int Id { get; set; }
    public int RamaId { get; set; }
    public required string RamaRomano { get; set; }
    public required string RamaNombre { get; set; }
    public int Numero { get; set; }
    public required string CodigoDigesto { get; set; }
    public string? NumeroAnterior { get; set; }
    public int? Anio { get; set; }
    public string TipoNorma { get; set; } = "Ordenanza";
    public required string Titulo { get; set; }
    public string? TemaGeneral { get; set; }
    public string Estado { get; set; } = "Vigente";
    public string? FechaSancion { get; set; }
    public string? Observaciones { get; set; }
    public string? TipoBoletin { get; set; }
    public string? NumeroBoletin { get; set; }
    public string? FechaPublicacion { get; set; }
    public string? PaginaBoletin { get; set; }
    public string? TipoPromulgacion { get; set; }
    public string? DecretoPromulgatorio { get; set; }
    public string? FechaPromulgacion { get; set; }
    public required string CarpetaRelativa { get; set; }
    public string? TextoCompleto { get; set; }
    public string? AntecedentesTexto { get; set; }
    public string? AniosAntecedentes { get; set; }
    public string? NormasAntecedentes { get; set; }
    public int CantidadAnexos { get; set; }
    public List<IndexedDocumento> Documentos { get; set; } = [];
}

public sealed record IndexedDataset(
    IReadOnlyList<IndexedRama> Ramas,
    IReadOnlyList<IndexedOrdenanza> Ordenanzas,
    IReadOnlyList<IndexedDocumento> Documentos
);
