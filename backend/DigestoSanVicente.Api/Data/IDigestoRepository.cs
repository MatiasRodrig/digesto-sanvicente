using DigestoSanVicente.Api.Models;

namespace DigestoSanVicente.Api.Data;

public interface IDigestoRepository
{
    string StorageMode { get; }

    Task<ResumenDigestoDto> GetResumenAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RamaDto>> GetRamasAsync(CancellationToken ct = default);
    Task<FiltrosDisponiblesDto> GetFiltrosAsync(CancellationToken ct = default);
    Task<PagedResultDto<OrdenanzaResumenDto>> SearchOrdenanzasAsync(BusquedaQuery query, CancellationToken ct = default);
    Task<OrdenanzaDetalleDto?> GetOrdenanzaByIdAsync(int id, CancellationToken ct = default);
    Task<DocumentoDto?> GetDocumentoByIdAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<AutoridadDto>> GetAutoridadesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AutoridadDto>> GetAllAutoridadesAdminAsync(CancellationToken ct = default);
    Task<AutoridadDto> CreateAutoridadAsync(UpsertAutoridadRequest request, CancellationToken ct = default);
    Task<AutoridadDto?> UpdateAutoridadAsync(int id, UpsertAutoridadRequest request, CancellationToken ct = default);
    Task<AutoridadDto?> UpdateAutoridadFotoAsync(int id, string fotoUrl, CancellationToken ct = default);
    Task<bool> DeleteAutoridadAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<PaginaInstitucionalDto>> GetPaginasAsync(CancellationToken ct = default);
    Task<PaginaInstitucionalDto?> GetPaginaBySlugAsync(string slug, CancellationToken ct = default);
    Task<PaginaInstitucionalDto> CreatePaginaAsync(UpsertPaginaRequest request, string sanitizedHtml, CancellationToken ct = default);
    Task<PaginaInstitucionalDto?> UpdatePaginaBySlugAsync(string slug, UpsertPaginaRequest request, string sanitizedHtml, CancellationToken ct = default);
    Task<bool> DeletePaginaBySlugAsync(string slug, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentoInstitucionalDto>> GetDocumentosInstitucionalesAsync(CancellationToken ct = default);
    Task<DocumentoInstitucionalDto> CreateDocumentoInstitucionalAsync(UpsertDocumentoInstitucionalRequest request, CancellationToken ct = default);
    Task<DocumentoInstitucionalDto?> UpdateDocumentoInstitucionalAsync(int id, UpsertDocumentoInstitucionalRequest request, CancellationToken ct = default);
    Task<DocumentoInstitucionalDto?> UpdateDocumentoInstitucionalArchivoAsync(int id, string rutaArchivo, CancellationToken ct = default);
    Task<bool> DeleteDocumentoInstitucionalAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<BoletinOficialDto>> GetBoletinesAsync(int? anio, string? numero, CancellationToken ct = default);
    Task<BoletinOficialDto> CreateBoletinAsync(UpsertBoletinRequest request, CancellationToken ct = default);
    Task<BoletinOficialDto?> UpdateBoletinAsync(int id, UpsertBoletinRequest request, CancellationToken ct = default);
    Task<BoletinOficialDto?> UpdateBoletinArchivoAsync(int id, string rutaArchivo, CancellationToken ct = default);
    Task<bool> DeleteBoletinAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<ConsolidacionDto>> GetConsolidacionesAsync(CancellationToken ct = default);
    Task<ConsolidacionDto> CreateConsolidacionAsync(UpsertConsolidacionRequest request, CancellationToken ct = default);
    Task<ConsolidacionDto?> UpdateConsolidacionAsync(int id, UpsertConsolidacionRequest request, CancellationToken ct = default);
    Task<ConsolidacionDto?> UpdateConsolidacionArchivoAsync(int id, string rutaProyecto, CancellationToken ct = default);
    Task<bool> DeleteConsolidacionAsync(int id, CancellationToken ct = default);

    Task<RamaDto?> GetRamaByIdAsync(int id, CancellationToken ct = default);
    Task<RamaDto> CreateRamaAsync(UpsertRamaRequest request, CancellationToken ct = default);
    Task<RamaDto?> UpdateRamaAsync(int id, UpsertRamaRequest request, CancellationToken ct = default);

    Task<int> GetNextOrdenanzaNumeroAsync(int ramaId, CancellationToken ct = default);
    Task<OrdenanzaDetalleDto> CreateOrdenanzaAsync(
        CreateOrdenanzaRequest request,
        string carpetaRelativa,
        IReadOnlyList<NewOrdenanzaDocumentoInput> documentos,
        CancellationToken ct = default);
    Task<OrdenanzaDetalleDto?> UpdateOrdenanzaAsync(int id, UpdateOrdenanzaRequest request, CancellationToken ct = default);
    Task<OrdenanzaDetalleDto?> AddOrdenanzaDocumentoAsync(int ordenanzaId, NewOrdenanzaDocumentoInput doc, CancellationToken ct = default);
    Task<(bool Deleted, string? RutaRelativa)> DeleteOrdenanzaDocumentoAsync(int ordenanzaId, int docId, CancellationToken ct = default);
    Task<(bool Deleted, IReadOnlyList<string> RutasArchivos)> DeleteOrdenanzaAsync(int id, CancellationToken ct = default);

    Task<(int Ramas, int Ordenanzas, int Documentos)> ReindexAsync(CancellationToken ct = default);
}
