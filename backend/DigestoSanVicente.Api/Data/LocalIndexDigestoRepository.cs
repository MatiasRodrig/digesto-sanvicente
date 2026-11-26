using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;

namespace DigestoSanVicente.Api.Data;

/// <summary>
/// Repositorio en memoria basado en el indexador de carpetas.
/// Se utiliza únicamente cuando Storage:Mode = "LocalIndex" (pruebas automatizadas o previsualización sin MariaDB).
/// </summary>
public sealed class LocalIndexDigestoRepository : IDigestoRepository
{
    private readonly OrdenanzaIndexerService _indexer;
    private readonly object _lock = new();
    private IndexedDataset _dataset;

    private readonly List<AutoridadDto> _autoridades;
    private readonly List<PaginaInstitucionalDto> _paginas;
    private readonly List<DocumentoInstitucionalDto> _documentosInstitucionales;
    private readonly List<BoletinOficialDto> _boletines = [];
    private readonly List<ConsolidacionDto> _consolidaciones = [];

    private int _nextAutoridadId = 5;
    private int _nextPaginaId = 6;
    private int _nextDocInstId = 5;
    private int _nextBoletinId = 1;
    private int _nextConsolidacionId = 1;
    private int _nextRamaId;
    private int _nextOrdenanzaId;
    private int _nextDocId;

    public LocalIndexDigestoRepository(OrdenanzaIndexerService indexer)
    {
        _indexer = indexer;
        _dataset = _indexer.ScanWorkspace();

        _nextRamaId = (_dataset.Ramas.MaxBy(r => r.Id)?.Id ?? 0) + 1;
        _nextOrdenanzaId = (_dataset.Ordenanzas.MaxBy(o => o.Id)?.Id ?? 0) + 1;
        _nextDocId = (_dataset.Documentos.MaxBy(d => d.Id)?.Id ?? 0) + 1;

        _autoridades =
        [
            new(1, "Presidencia HCD", null, "Honorable Concejo Deliberante", null, 1, true, true),
            new(2, "Vicepresidencia 1° HCD", null, "Honorable Concejo Deliberante", null, 2, true, true),
            new(3, "Vicepresidencia 2° HCD", null, "Honorable Concejo Deliberante", null, 3, true, true),
            new(4, "Dirección de Digesto Jurídico", null, "Digesto Jurídico Municipal", null, 4, true, true),
        ];

        _paginas =
        [
            new(1, "prologo", "Prólogo", "Palabras introductorias de las autoridades del Honorable Concejo Deliberante de San Vicente sobre la consolidación normativa municipal.", null, true, 1),
            new(2, "renumeracion", "Renumeración", "Criterios de ordenamiento y renumeración en ramas romanas y numeración arábiga histórica de las ordenanzas municipales.", null, true, 2),
            new(3, "resenia", "Reseña Histórica", "Historia del proceso de recopilación, ordenamiento y consolidación del Digesto Jurídico de San Vicente, Misiones.", null, true, 3),
            new(4, "metodologia-trabajo", "Metodología de Trabajo", "Etapas técnicas de análisis normativo, análisis documental y carga digital aplicadas en la elaboración del Digesto.", null, true, 4),
            new(5, "instructivo-informativo", "Instructivo Informativo", "Guía ciudadana sobre el circuito legislativo municipal: presentación, tratamiento en comisiones, sanción y promulgación.", null, true, 5),
        ];

        _documentosInstitucionales =
        [
            new(1, "Carta Orgánica", "Carta Orgánica Municipal de San Vicente", "Texto vigente de la Carta Orgánica del Municipio de San Vicente, Misiones.", null, true, 1),
            new(2, "Reglamento Interno HCD", "Reglamento Interno del Honorable Concejo Deliberante", "Normativa de funcionamiento interno del cuerpo legislativo municipal.", null, true, 2),
            new(3, "Glosario Jurídico", "Glosario Jurídico del Digesto", "Definiciones de términos legislativos y técnicos utilizados en el Digesto Jurídico Municipal.", null, true, 3),
            new(4, "Ordenanza de Consolidación", "Ordenanza de Consolidación del Digesto Jurídico", "Norma marco que aprueba y ordena la consolidación normativa municipal.", null, true, 4),
        ];
    }

    public string StorageMode => "LocalIndex";

    public Task<ResumenDigestoDto> GetResumenAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            var dataset = _dataset;
            var ramas = BuildRamasDto(dataset);
            var resumen = new ResumenDigestoDto(
                ramas.Count,
                dataset.Ordenanzas.Count,
                dataset.Documentos.Count,
                dataset.Ordenanzas.Count(o => o.CantidadAnexos > 0),
                StorageMode,
                ramas);
            return Task.FromResult(resumen);
        }
    }

    public Task<IReadOnlyList<RamaDto>> GetRamasAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<RamaDto>>(BuildRamasDto(_dataset));
        }
    }

    public Task<FiltrosDisponiblesDto> GetFiltrosAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            var dataset = _dataset;
            var ramas = BuildRamasDto(dataset);
            var tipos = dataset.Ordenanzas
                .Select(o => o.TipoNorma)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var anios = dataset.Ordenanzas
                .Where(o => o.Anio.HasValue)
                .Select(o => o.Anio!.Value)
                .Distinct()
                .OrderByDescending(y => y)
                .ToList();
            var aniosTodos = anios
                .Concat(dataset.Ordenanzas
                    .Where(o => !string.IsNullOrWhiteSpace(o.AniosAntecedentes))
                    .SelectMany(o => o.AniosAntecedentes!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    .Select(s => int.TryParse(s, out int y) ? y : 0)
                    .Where(y => y > 0))
                .Distinct()
                .OrderByDescending(y => y)
                .ToList();
            var formatos = dataset.Documentos
                .Select(d => d.Extension.ToUpperInvariant())
                .Distinct()
                .OrderBy(e => e)
                .ToList();

            return Task.FromResult(new FiltrosDisponiblesDto(ramas, tipos, anios, aniosTodos, formatos));
        }
    }

    public Task<PagedResultDto<OrdenanzaResumenDto>> SearchOrdenanzasAsync(BusquedaQuery query, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var dataset = _dataset;
            IEnumerable<(IndexedOrdenanza Ord, int Score)> candidates = dataset.Ordenanzas.Select(o => (o, 0));

            if (!string.IsNullOrWhiteSpace(query.Rama))
            {
                var r = query.Rama.Trim();
                candidates = candidates.Where(x => x.Ord.RamaRomano.Equals(r, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(query.Numero))
            {
                var numRaw = query.Numero.Trim();
                if (int.TryParse(numRaw, out int exactNum))
                {
                    candidates = candidates.Where(x =>
                        x.Ord.Numero == exactNum ||
                        (!string.IsNullOrWhiteSpace(x.Ord.NumeroAnterior) &&
                         x.Ord.NumeroAnterior.Contains(numRaw, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrWhiteSpace(x.Ord.NormasAntecedentes) &&
                         x.Ord.NormasAntecedentes.Contains(numRaw, StringComparison.OrdinalIgnoreCase)));
                }
                else
                {
                    var normNum = DocumentTextExtractor.NormalizeForSearch(numRaw);
                    candidates = candidates.Where(x =>
                        DocumentTextExtractor.NormalizeForSearch(x.Ord.CodigoDigesto).Contains(normNum, StringComparison.Ordinal) ||
                        DocumentTextExtractor.NormalizeForSearch(x.Ord.NumeroAnterior).Contains(normNum, StringComparison.Ordinal) ||
                        DocumentTextExtractor.NormalizeForSearch(x.Ord.NormasAntecedentes).Contains(normNum, StringComparison.Ordinal));
                }
            }

            if (!string.IsNullOrWhiteSpace(query.NumeroAnterior))
            {
                var na = DocumentTextExtractor.NormalizeForSearch(query.NumeroAnterior);
                candidates = candidates.Where(x =>
                    DocumentTextExtractor.NormalizeForSearch(x.Ord.NumeroAnterior).Contains(na, StringComparison.Ordinal) ||
                    DocumentTextExtractor.NormalizeForSearch(x.Ord.NormasAntecedentes).Contains(na, StringComparison.Ordinal));
            }

            if (query.Anio.HasValue)
            {
                var yearStr = query.Anio.Value.ToString();
                candidates = query.IncluirRefundidas
                    ? candidates.Where(x =>
                        x.Ord.Anio == query.Anio.Value ||
                        (!string.IsNullOrWhiteSpace(x.Ord.AniosAntecedentes) &&
                         x.Ord.AniosAntecedentes.Contains(yearStr, StringComparison.Ordinal)))
                    : candidates.Where(x => x.Ord.Anio == query.Anio.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Tipo))
            {
                var t = DocumentTextExtractor.NormalizeForSearch(query.Tipo);
                candidates = candidates.Where(x =>
                    DocumentTextExtractor.NormalizeForSearch(x.Ord.TipoNorma) == t);
            }

            if (query.ConAnexos == true)
            {
                candidates = candidates.Where(x => x.Ord.CantidadAnexos > 0);
            }

            if (!string.IsNullOrWhiteSpace(query.Formato))
            {
                var fmt = query.Formato.Trim().ToLowerInvariant();
                candidates = candidates.Where(x => fmt switch
                {
                    "pdf" => x.Ord.Documentos.Any(d => d.Extension.Equals("pdf", StringComparison.OrdinalIgnoreCase)),
                    "word" or "docx" or "doc" => x.Ord.Documentos.Any(d =>
                        d.Extension.Equals("docx", StringComparison.OrdinalIgnoreCase) ||
                        d.Extension.Equals("doc", StringComparison.OrdinalIgnoreCase)),
                    _ => true
                });
            }

            string[] tokens = [];
            if (!string.IsNullOrWhiteSpace(query.Q))
            {
                tokens = DocumentTextExtractor.NormalizeForSearch(query.Q)
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                if (tokens.Length > 0)
                {
                    candidates = candidates
                        .Select(x => (x.Ord, Score: ComputeRelevanceScore(x.Ord, tokens)))
                        .Where(x => x.Score > 0);
                }
            }

            var ordMap = dataset.Ramas.ToDictionary(r => r.Id, r => r.Orden);

            IOrderedEnumerable<(IndexedOrdenanza Ord, int Score)> ordered = (query.Orden?.ToLowerInvariant()) switch
            {
                "relevancia" when tokens.Length > 0 => candidates
                    .OrderByDescending(x => x.Score)
                    .ThenBy(x => ordMap[x.Ord.RamaId])
                    .ThenBy(x => x.Ord.Numero),
                "anio_desc" => candidates
                    .OrderByDescending(x => x.Ord.Anio ?? 0)
                    .ThenBy(x => ordMap[x.Ord.RamaId])
                    .ThenBy(x => x.Ord.Numero),
                "anio_asc" => candidates
                    .OrderBy(x => x.Ord.Anio ?? 9999)
                    .ThenBy(x => ordMap[x.Ord.RamaId])
                    .ThenBy(x => x.Ord.Numero),
                _ when tokens.Length > 0 => candidates
                    .OrderByDescending(x => x.Score)
                    .ThenBy(x => ordMap[x.Ord.RamaId])
                    .ThenBy(x => x.Ord.Numero),
                _ => candidates
                    .OrderBy(x => ordMap[x.Ord.RamaId])
                    .ThenBy(x => x.Ord.Numero)
            };

            var materialized = ordered.ToList();
            int pageSize = Math.Clamp(query.PageSize, 1, 50);
            int totalItems = materialized.Count;
            int totalPages = totalItems == 0 ? 1 : (int)Math.Ceiling(totalItems / (double)pageSize);
            int page = Math.Clamp(query.Page, 1, totalPages);

            var items = materialized
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x =>
                {
                    var ord = x.Ord;
                    var snippet = tokens.Length > 0 ? BuildSnippet(ord, query.Q!) : null;
                    return new OrdenanzaResumenDto(
                        ord.Id,
                        ord.RamaId,
                        ord.RamaRomano,
                        ord.RamaNombre,
                        ord.Numero,
                        ord.CodigoDigesto,
                        ord.NumeroAnterior,
                        ord.Anio,
                        ord.FechaSancion,
                        ord.AniosAntecedentes,
                        ord.NormasAntecedentes,
                        ord.TipoNorma,
                        ord.Titulo,
                        ord.TemaGeneral,
                        ord.Estado,
                        ord.CantidadAnexos,
                        ord.Documentos.Count,
                        ord.Documentos.Any(d => d.Extension == "pdf"),
                        ord.Documentos.Any(d => d.Extension is "docx" or "doc"),
                        snippet);
                })
                .ToList();

            return Task.FromResult(new PagedResultDto<OrdenanzaResumenDto>(items, totalItems, page, pageSize, totalPages));
        }
    }

    public Task<OrdenanzaDetalleDto?> GetOrdenanzaByIdAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ord = _dataset.Ordenanzas.FirstOrDefault(o => o.Id == id);
            return Task.FromResult(ord is null ? null : MapOrdenanzaDetalle(ord));
        }
    }

    public Task<DocumentoDto?> GetDocumentoByIdAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var d = _dataset.Documentos.FirstOrDefault(x => x.Id == id);
            if (d is null) return Task.FromResult<DocumentoDto?>(null);

            return Task.FromResult<DocumentoDto?>(new DocumentoDto(
                d.Id,
                d.OrdenanzaId,
                d.TipoDocumento,
                d.Etiqueta,
                d.OrdenVisual,
                d.NombreArchivo,
                d.RutaRelativa,
                d.Extension,
                d.TamanoBytes,
                d.TextoExtraido,
                d.EsPrincipal));
        }
    }

    // ==================== AUTORIDADES ====================

    public Task<IReadOnlyList<AutoridadDto>> GetAutoridadesAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            IReadOnlyList<AutoridadDto> list = _autoridades
                .Where(a => a.Activo)
                .OrderBy(a => a.Orden)
                .ThenBy(a => a.Id)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<IReadOnlyList<AutoridadDto>> GetAllAutoridadesAdminAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            IReadOnlyList<AutoridadDto> list = _autoridades
                .OrderBy(a => a.Orden)
                .ThenBy(a => a.Id)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<AutoridadDto> CreateAutoridadAsync(UpsertAutoridadRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var cargo = request.Cargo.Trim();
            if (_autoridades.Any(a => a.Cargo.Equals(cargo, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe una autoridad registrada con el cargo '{cargo}'.");
            }

            var nombre = NullIfEmpty(request.NombreCompleto);
            var item = new AutoridadDto(
                _nextAutoridadId++,
                cargo,
                nombre,
                NullIfEmpty(request.Area),
                NullIfEmpty(request.FotoUrl),
                request.Orden,
                request.Activo,
                string.IsNullOrWhiteSpace(nombre));
            _autoridades.Add(item);
            return Task.FromResult(item);
        }
    }

    public Task<AutoridadDto?> UpdateAutoridadAsync(int id, UpsertAutoridadRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _autoridades.FindIndex(a => a.Id == id);
            if (idx < 0) return Task.FromResult<AutoridadDto?>(null);

            var cargo = request.Cargo.Trim();
            if (_autoridades.Any(a => a.Id != id && a.Cargo.Equals(cargo, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe otra autoridad con el cargo '{cargo}'.");
            }

            var nombre = NullIfEmpty(request.NombreCompleto);
            var updated = new AutoridadDto(
                id,
                cargo,
                nombre,
                NullIfEmpty(request.Area),
                NullIfEmpty(request.FotoUrl),
                request.Orden,
                request.Activo,
                string.IsNullOrWhiteSpace(nombre));
            _autoridades[idx] = updated;
            return Task.FromResult<AutoridadDto?>(updated);
        }
    }

    public Task<AutoridadDto?> UpdateAutoridadFotoAsync(int id, string fotoUrl, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _autoridades.FindIndex(a => a.Id == id);
            if (idx < 0) return Task.FromResult<AutoridadDto?>(null);

            var current = _autoridades[idx];
            var updated = current with { FotoUrl = fotoUrl };
            _autoridades[idx] = updated;
            return Task.FromResult<AutoridadDto?>(updated);
        }
    }

    public Task<bool> DeleteAutoridadAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_autoridades.RemoveAll(a => a.Id == id) > 0);
        }
    }

    // ==================== PAGINAS INSTITUCIONALES ====================

    public Task<IReadOnlyList<PaginaInstitucionalDto>> GetPaginasAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            IReadOnlyList<PaginaInstitucionalDto> list = _paginas.OrderBy(p => p.Orden).ThenBy(p => p.Id).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<PaginaInstitucionalDto?> GetPaginaBySlugAsync(string slug, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_paginas.FirstOrDefault(p => p.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public Task<PaginaInstitucionalDto> CreatePaginaAsync(UpsertPaginaRequest request, string sanitizedHtml, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var slug = request.Slug.Trim().ToLowerInvariant();
            if (_paginas.Any(p => p.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe una página institucional con el slug '{slug}'.");
            }

            var html = NullIfEmpty(sanitizedHtml);
            var item = new PaginaInstitucionalDto(
                _nextPaginaId++,
                slug,
                request.Titulo.Trim(),
                NullIfEmpty(request.Resumen),
                html,
                request.Pendiente || string.IsNullOrWhiteSpace(html),
                request.Orden);
            _paginas.Add(item);
            return Task.FromResult(item);
        }
    }

    public Task<PaginaInstitucionalDto?> UpdatePaginaBySlugAsync(string slug, UpsertPaginaRequest request, string sanitizedHtml, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _paginas.FindIndex(p => p.Slug.Equals(slug.Trim(), StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return Task.FromResult<PaginaInstitucionalDto?>(null);

            var current = _paginas[idx];
            var html = NullIfEmpty(sanitizedHtml);
            var updated = new PaginaInstitucionalDto(
                current.Id,
                current.Slug,
                request.Titulo.Trim(),
                NullIfEmpty(request.Resumen),
                html,
                request.Pendiente || string.IsNullOrWhiteSpace(html),
                request.Orden);
            _paginas[idx] = updated;
            return Task.FromResult<PaginaInstitucionalDto?>(updated);
        }
    }

    public Task<bool> DeletePaginaBySlugAsync(string slug, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_paginas.RemoveAll(p => p.Slug.Equals(slug.Trim(), StringComparison.OrdinalIgnoreCase)) > 0);
        }
    }

    // ==================== DOCUMENTOS INSTITUCIONALES ====================

    public Task<IReadOnlyList<DocumentoInstitucionalDto>> GetDocumentosInstitucionalesAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            IReadOnlyList<DocumentoInstitucionalDto> list = _documentosInstitucionales
                .OrderBy(d => d.Orden)
                .ThenBy(d => d.Id)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<DocumentoInstitucionalDto> CreateDocumentoInstitucionalAsync(UpsertDocumentoInstitucionalRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var titulo = request.Titulo.Trim();
            if (_documentosInstitucionales.Any(d => d.Titulo.Equals(titulo, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe un documento institucional con el título '{titulo}'.");
            }

            var ruta = NullIfEmpty(request.RutaArchivo);
            var item = new DocumentoInstitucionalDto(
                _nextDocInstId++,
                request.Categoria.Trim(),
                titulo,
                NullIfEmpty(request.Descripcion),
                ruta,
                request.Pendiente || string.IsNullOrWhiteSpace(ruta),
                request.Orden);
            _documentosInstitucionales.Add(item);
            return Task.FromResult(item);
        }
    }

    public Task<DocumentoInstitucionalDto?> UpdateDocumentoInstitucionalAsync(int id, UpsertDocumentoInstitucionalRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _documentosInstitucionales.FindIndex(d => d.Id == id);
            if (idx < 0) return Task.FromResult<DocumentoInstitucionalDto?>(null);

            var titulo = request.Titulo.Trim();
            if (_documentosInstitucionales.Any(d => d.Id != id && d.Titulo.Equals(titulo, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe otro documento institucional con el título '{titulo}'.");
            }

            var ruta = NullIfEmpty(request.RutaArchivo);
            var updated = new DocumentoInstitucionalDto(
                id,
                request.Categoria.Trim(),
                titulo,
                NullIfEmpty(request.Descripcion),
                ruta,
                request.Pendiente || string.IsNullOrWhiteSpace(ruta),
                request.Orden);
            _documentosInstitucionales[idx] = updated;
            return Task.FromResult<DocumentoInstitucionalDto?>(updated);
        }
    }

    public Task<DocumentoInstitucionalDto?> UpdateDocumentoInstitucionalArchivoAsync(int id, string rutaArchivo, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _documentosInstitucionales.FindIndex(d => d.Id == id);
            if (idx < 0) return Task.FromResult<DocumentoInstitucionalDto?>(null);

            var updated = _documentosInstitucionales[idx] with { RutaArchivo = rutaArchivo, Pendiente = false };
            _documentosInstitucionales[idx] = updated;
            return Task.FromResult<DocumentoInstitucionalDto?>(updated);
        }
    }

    public Task<bool> DeleteDocumentoInstitucionalAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_documentosInstitucionales.RemoveAll(d => d.Id == id) > 0);
        }
    }

    // ==================== BOLETINES OFICIALES ====================

    public Task<IReadOnlyList<BoletinOficialDto>> GetBoletinesAsync(int? anio, string? numero, CancellationToken ct = default)
    {
        lock (_lock)
        {
            IEnumerable<BoletinOficialDto> q = _boletines;
            if (anio.HasValue) q = q.Where(b => b.Anio == anio.Value);
            if (!string.IsNullOrWhiteSpace(numero)) q = q.Where(b => b.Numero.Contains(numero.Trim(), StringComparison.OrdinalIgnoreCase));
            IReadOnlyList<BoletinOficialDto> list = q.OrderByDescending(b => b.Anio).ThenByDescending(b => b.Numero).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<BoletinOficialDto> CreateBoletinAsync(UpsertBoletinRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var item = new BoletinOficialDto(
                _nextBoletinId++,
                request.Anio,
                request.Numero.Trim(),
                NullIfEmpty(request.FechaPublicacion),
                request.Titulo.Trim(),
                NullIfEmpty(request.RutaArchivo));
            _boletines.Add(item);
            return Task.FromResult(item);
        }
    }

    public Task<BoletinOficialDto?> UpdateBoletinAsync(int id, UpsertBoletinRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _boletines.FindIndex(b => b.Id == id);
            if (idx < 0) return Task.FromResult<BoletinOficialDto?>(null);

            var updated = new BoletinOficialDto(
                id,
                request.Anio,
                request.Numero.Trim(),
                NullIfEmpty(request.FechaPublicacion),
                request.Titulo.Trim(),
                NullIfEmpty(request.RutaArchivo));
            _boletines[idx] = updated;
            return Task.FromResult<BoletinOficialDto?>(updated);
        }
    }

    public Task<BoletinOficialDto?> UpdateBoletinArchivoAsync(int id, string rutaArchivo, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _boletines.FindIndex(b => b.Id == id);
            if (idx < 0) return Task.FromResult<BoletinOficialDto?>(null);

            var updated = _boletines[idx] with { RutaArchivo = rutaArchivo };
            _boletines[idx] = updated;
            return Task.FromResult<BoletinOficialDto?>(updated);
        }
    }

    public Task<bool> DeleteBoletinAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_boletines.RemoveAll(b => b.Id == id) > 0);
        }
    }

    // ==================== CONSOLIDACIONES ====================

    public Task<IReadOnlyList<ConsolidacionDto>> GetConsolidacionesAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            IReadOnlyList<ConsolidacionDto> list = _consolidaciones
                .OrderByDescending(c => c.Anio)
                .ThenByDescending(c => c.Id)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<ConsolidacionDto> CreateConsolidacionAsync(UpsertConsolidacionRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ed = request.NumeroEdicion.Trim();
            if (_consolidaciones.Any(c => c.NumeroEdicion.Equals(ed, StringComparison.OrdinalIgnoreCase) && c.Anio == request.Anio))
            {
                throw new ConflictException($"Ya existe una consolidación '{ed}' para el año {request.Anio}.");
            }

            var item = new ConsolidacionDto(
                _nextConsolidacionId++,
                ed,
                request.Anio,
                request.Titulo.Trim(),
                string.IsNullOrWhiteSpace(request.Estado) ? "Vigente" : request.Estado.Trim(),
                NullIfEmpty(request.Descripcion),
                NullIfEmpty(request.RutaProyecto));
            _consolidaciones.Add(item);
            return Task.FromResult(item);
        }
    }

    public Task<ConsolidacionDto?> UpdateConsolidacionAsync(int id, UpsertConsolidacionRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _consolidaciones.FindIndex(c => c.Id == id);
            if (idx < 0) return Task.FromResult<ConsolidacionDto?>(null);

            var ed = request.NumeroEdicion.Trim();
            if (_consolidaciones.Any(c => c.Id != id && c.NumeroEdicion.Equals(ed, StringComparison.OrdinalIgnoreCase) && c.Anio == request.Anio))
            {
                throw new ConflictException($"Ya existe otra consolidación '{ed}' para el año {request.Anio}.");
            }

            var updated = new ConsolidacionDto(
                id,
                ed,
                request.Anio,
                request.Titulo.Trim(),
                string.IsNullOrWhiteSpace(request.Estado) ? "Vigente" : request.Estado.Trim(),
                NullIfEmpty(request.Descripcion),
                NullIfEmpty(request.RutaProyecto));
            _consolidaciones[idx] = updated;
            return Task.FromResult<ConsolidacionDto?>(updated);
        }
    }

    public Task<ConsolidacionDto?> UpdateConsolidacionArchivoAsync(int id, string rutaProyecto, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var idx = _consolidaciones.FindIndex(c => c.Id == id);
            if (idx < 0) return Task.FromResult<ConsolidacionDto?>(null);

            var updated = _consolidaciones[idx] with { RutaProyecto = rutaProyecto };
            _consolidaciones[idx] = updated;
            return Task.FromResult<ConsolidacionDto?>(updated);
        }
    }

    public Task<bool> DeleteConsolidacionAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_consolidaciones.RemoveAll(c => c.Id == id) > 0);
        }
    }

    // ==================== RAMAS ====================

    public Task<RamaDto?> GetRamaByIdAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var rama = _dataset.Ramas.FirstOrDefault(r => r.Id == id);
            if (rama is null) return Task.FromResult<RamaDto?>(null);

            int count = _dataset.Ordenanzas.Count(o => o.RamaId == id);
            return Task.FromResult<RamaDto?>(new RamaDto(
                rama.Id,
                rama.NumeroRomano,
                rama.Orden,
                rama.Nombre,
                rama.CarpetaOrigen,
                rama.Descripcion,
                count));
        }
    }

    public Task<RamaDto> CreateRamaAsync(UpsertRamaRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var romano = request.NumeroRomano.Trim().ToUpperInvariant();
            if (_dataset.Ramas.Any(r => r.NumeroRomano.Equals(romano, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe una rama con el número romano '{romano}'.");
            }

            var newRama = new IndexedRama
            {
                Id = _nextRamaId++,
                NumeroRomano = romano,
                Orden = request.Orden,
                Nombre = request.Nombre.Trim(),
                CarpetaOrigen = request.CarpetaOrigen.Trim(),
                Descripcion = NullIfEmpty(request.Descripcion)
            };

            var ramas = _dataset.Ramas.ToList();
            ramas.Add(newRama);
            _dataset = new IndexedDataset(ramas, _dataset.Ordenanzas.ToList(), _dataset.Documentos.ToList());

            return Task.FromResult(new RamaDto(
                newRama.Id,
                newRama.NumeroRomano,
                newRama.Orden,
                newRama.Nombre,
                newRama.CarpetaOrigen,
                newRama.Descripcion,
                0));
        }
    }

    public Task<RamaDto?> UpdateRamaAsync(int id, UpsertRamaRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var rama = _dataset.Ramas.FirstOrDefault(r => r.Id == id);
            if (rama is null) return Task.FromResult<RamaDto?>(null);

            var romano = request.NumeroRomano.Trim().ToUpperInvariant();
            if (_dataset.Ramas.Any(r => r.Id != id && r.NumeroRomano.Equals(romano, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ConflictException($"Ya existe otra rama con el número romano '{romano}'.");
            }

            rama.NumeroRomano = romano;
            rama.Orden = request.Orden;
            rama.Nombre = request.Nombre.Trim();
            rama.CarpetaOrigen = request.CarpetaOrigen.Trim();
            rama.Descripcion = NullIfEmpty(request.Descripcion);

            foreach (var ord in _dataset.Ordenanzas.Where(o => o.RamaId == id))
            {
                ord.RamaRomano = romano;
                ord.RamaNombre = rama.Nombre;
                ord.CodigoDigesto = $"ORDENANZA {romano} - N° {ord.Numero}";
            }

            int count = _dataset.Ordenanzas.Count(o => o.RamaId == id);
            return Task.FromResult<RamaDto?>(new RamaDto(
                rama.Id,
                rama.NumeroRomano,
                rama.Orden,
                rama.Nombre,
                rama.CarpetaOrigen,
                rama.Descripcion,
                count));
        }
    }

    // ==================== ORDENANZAS ====================

    public Task<int> GetNextOrdenanzaNumeroAsync(int ramaId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var max = _dataset.Ordenanzas.Where(o => o.RamaId == ramaId).Select(o => o.Numero).DefaultIfEmpty(0).Max();
            return Task.FromResult(max + 1);
        }
    }

    public Task<OrdenanzaDetalleDto> CreateOrdenanzaAsync(
        CreateOrdenanzaRequest request,
        string carpetaRelativa,
        IReadOnlyList<NewOrdenanzaDocumentoInput> documentos,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            var rama = _dataset.Ramas.FirstOrDefault(r => r.Id == request.RamaId)
                ?? throw new InvalidOperationException("La rama jurídica seleccionada no existe.");

            int numero = request.Numero ?? (_dataset.Ordenanzas.Where(o => o.RamaId == request.RamaId).Select(o => o.Numero).DefaultIfEmpty(0).Max() + 1);
            var codigoDigesto = $"ORDENANZA {rama.NumeroRomano} - N° {numero}";

            if (_dataset.Ordenanzas.Any(o => o.RamaId == request.RamaId && o.Numero == numero))
            {
                throw new ConflictException($"Ya existe la {codigoDigesto} en esta rama.");
            }

            int ordId = _nextOrdenanzaId++;
            var docEntities = documentos.Select(d => new IndexedDocumento
            {
                Id = _nextDocId++,
                OrdenanzaId = ordId,
                TipoDocumento = d.TipoDocumento,
                Etiqueta = d.Etiqueta,
                OrdenVisual = d.OrdenVisual,
                NombreArchivo = d.NombreArchivo,
                RutaRelativa = d.RutaRelativa,
                Extension = d.Extension,
                TamanoBytes = d.TamanoBytes,
                TextoExtraido = d.TextoExtraido,
                EsPrincipal = d.EsPrincipal
            }).ToList();

            var ord = new IndexedOrdenanza
            {
                Id = ordId,
                RamaId = rama.Id,
                RamaRomano = rama.NumeroRomano,
                RamaNombre = rama.Nombre,
                Numero = numero,
                CodigoDigesto = codigoDigesto,
                NumeroAnterior = NullIfEmpty(request.NumeroAnterior),
                Anio = request.Anio,
                TipoNorma = string.IsNullOrWhiteSpace(request.TipoNorma) ? "Ordenanza" : request.TipoNorma.Trim(),
                Titulo = request.Titulo.Trim(),
                TemaGeneral = NullIfEmpty(request.TemaGeneral),
                Estado = string.IsNullOrWhiteSpace(request.Estado) ? "Vigente" : request.Estado.Trim(),
                FechaSancion = NullIfEmpty(request.FechaSancion),
                Observaciones = NullIfEmpty(request.Observaciones),
                TipoBoletin = NullIfEmpty(request.TipoBoletin),
                NumeroBoletin = NullIfEmpty(request.NumeroBoletin),
                FechaPublicacion = NullIfEmpty(request.FechaPublicacion),
                PaginaBoletin = NullIfEmpty(request.PaginaBoletin),
                TipoPromulgacion = NullIfEmpty(request.TipoPromulgacion),
                DecretoPromulgatorio = NullIfEmpty(request.DecretoPromulgatorio),
                FechaPromulgacion = NullIfEmpty(request.FechaPromulgacion),
                CarpetaRelativa = carpetaRelativa,
                AniosAntecedentes = NullIfEmpty(request.AniosAntecedentes),
                NormasAntecedentes = NullIfEmpty(request.NormasAntecedentes),
                Documentos = docEntities
            };

            RecomputeLocalOrdenanzaAggregates(ord);

            var ordenanzas = _dataset.Ordenanzas.ToList();
            ordenanzas.Add(ord);
            var allDocs = _dataset.Documentos.ToList();
            allDocs.AddRange(docEntities);
            _dataset = new IndexedDataset(_dataset.Ramas.ToList(), ordenanzas, allDocs);

            return Task.FromResult(MapOrdenanzaDetalle(ord));
        }
    }

    public Task<OrdenanzaDetalleDto?> UpdateOrdenanzaAsync(int id, UpdateOrdenanzaRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ord = _dataset.Ordenanzas.FirstOrDefault(o => o.Id == id);
            if (ord is null) return Task.FromResult<OrdenanzaDetalleDto?>(null);

            var rama = _dataset.Ramas.FirstOrDefault(r => r.Id == request.RamaId)
                ?? throw new InvalidOperationException("La rama jurídica seleccionada no existe.");

            var codigoDigesto = $"ORDENANZA {rama.NumeroRomano} - N° {request.Numero}";
            if (_dataset.Ordenanzas.Any(o => o.Id != id && o.RamaId == request.RamaId && o.Numero == request.Numero))
            {
                throw new ConflictException($"Ya existe otra {codigoDigesto} en la rama {rama.NumeroRomano}.");
            }

            ord.RamaId = rama.Id;
            ord.RamaRomano = rama.NumeroRomano;
            ord.RamaNombre = rama.Nombre;
            ord.Numero = request.Numero;
            ord.CodigoDigesto = codigoDigesto;
            ord.NumeroAnterior = NullIfEmpty(request.NumeroAnterior);
            ord.Anio = request.Anio;
            ord.TipoNorma = string.IsNullOrWhiteSpace(request.TipoNorma) ? "Ordenanza" : request.TipoNorma.Trim();
            ord.Titulo = request.Titulo.Trim();
            ord.TemaGeneral = NullIfEmpty(request.TemaGeneral);
            ord.Estado = string.IsNullOrWhiteSpace(request.Estado) ? "Vigente" : request.Estado.Trim();
            ord.FechaSancion = NullIfEmpty(request.FechaSancion);
            ord.Observaciones = NullIfEmpty(request.Observaciones);
            ord.TipoBoletin = NullIfEmpty(request.TipoBoletin);
            ord.NumeroBoletin = NullIfEmpty(request.NumeroBoletin);
            ord.FechaPublicacion = NullIfEmpty(request.FechaPublicacion);
            ord.PaginaBoletin = NullIfEmpty(request.PaginaBoletin);
            ord.TipoPromulgacion = NullIfEmpty(request.TipoPromulgacion);
            ord.DecretoPromulgatorio = NullIfEmpty(request.DecretoPromulgatorio);
            ord.FechaPromulgacion = NullIfEmpty(request.FechaPromulgacion);
            ord.AniosAntecedentes = NullIfEmpty(request.AniosAntecedentes);
            ord.NormasAntecedentes = NullIfEmpty(request.NormasAntecedentes);

            return Task.FromResult<OrdenanzaDetalleDto?>(MapOrdenanzaDetalle(ord));
        }
    }

    public Task<OrdenanzaDetalleDto?> AddOrdenanzaDocumentoAsync(int ordenanzaId, NewOrdenanzaDocumentoInput doc, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ord = _dataset.Ordenanzas.FirstOrDefault(o => o.Id == ordenanzaId);
            if (ord is null) return Task.FromResult<OrdenanzaDetalleDto?>(null);

            var newDoc = new IndexedDocumento
            {
                Id = _nextDocId++,
                OrdenanzaId = ordenanzaId,
                TipoDocumento = doc.TipoDocumento,
                Etiqueta = doc.Etiqueta,
                OrdenVisual = doc.OrdenVisual,
                NombreArchivo = doc.NombreArchivo,
                RutaRelativa = doc.RutaRelativa,
                Extension = doc.Extension,
                TamanoBytes = doc.TamanoBytes,
                TextoExtraido = doc.TextoExtraido,
                EsPrincipal = doc.EsPrincipal
            };

            ord.Documentos.Add(newDoc);
            RecomputeLocalOrdenanzaAggregates(ord);

            var allDocs = _dataset.Documentos.ToList();
            allDocs.Add(newDoc);
            _dataset = new IndexedDataset(_dataset.Ramas.ToList(), _dataset.Ordenanzas.ToList(), allDocs);

            return Task.FromResult<OrdenanzaDetalleDto?>(MapOrdenanzaDetalle(ord));
        }
    }

    public Task<(bool Deleted, string? RutaRelativa)> DeleteOrdenanzaDocumentoAsync(int ordenanzaId, int docId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ord = _dataset.Ordenanzas.FirstOrDefault(o => o.Id == ordenanzaId);
            var doc = ord?.Documentos.FirstOrDefault(d => d.Id == docId);
            if (ord is null || doc is null) return Task.FromResult<(bool, string?)>((false, null));

            ord.Documentos.Remove(doc);
            RecomputeLocalOrdenanzaAggregates(ord);

            var allDocs = _dataset.Documentos.Where(d => d.Id != docId).ToList();
            _dataset = new IndexedDataset(_dataset.Ramas.ToList(), _dataset.Ordenanzas.ToList(), allDocs);

            return Task.FromResult<(bool, string?)>((true, doc.RutaRelativa));
        }
    }

    public Task<(bool Deleted, IReadOnlyList<string> RutasArchivos)> DeleteOrdenanzaAsync(int id, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ord = _dataset.Ordenanzas.FirstOrDefault(o => o.Id == id);
            if (ord is null) return Task.FromResult<(bool, IReadOnlyList<string>)>((false, []));

            var rutas = ord.Documentos.Select(d => d.RutaRelativa).ToList();
            var ordenanzas = _dataset.Ordenanzas.Where(o => o.Id != id).ToList();
            var allDocs = _dataset.Documentos.Where(d => d.OrdenanzaId != id).ToList();
            _dataset = new IndexedDataset(_dataset.Ramas.ToList(), ordenanzas, allDocs);

            return Task.FromResult<(bool, IReadOnlyList<string>)>((true, rutas));
        }
    }

    public Task<(int Ramas, int Ordenanzas, int Documentos)> ReindexAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            _dataset = _indexer.ScanWorkspace();
            _nextRamaId = (_dataset.Ramas.MaxBy(r => r.Id)?.Id ?? 0) + 1;
            _nextOrdenanzaId = (_dataset.Ordenanzas.MaxBy(o => o.Id)?.Id ?? 0) + 1;
            _nextDocId = (_dataset.Documentos.MaxBy(d => d.Id)?.Id ?? 0) + 1;
            return Task.FromResult((_dataset.Ramas.Count, _dataset.Ordenanzas.Count, _dataset.Documentos.Count));
        }
    }

    private static void RecomputeLocalOrdenanzaAggregates(IndexedOrdenanza ord)
    {
        var principal = ord.Documentos.FirstOrDefault(d => d.TipoDocumento == "TEXTO_DEFINITIVO")
            ?? ord.Documentos.FirstOrDefault(d => d.TipoDocumento == "TABLA_ANTECEDENTES")
            ?? ord.Documentos.FirstOrDefault();

        foreach (var d in ord.Documentos)
        {
            d.EsPrincipal = principal is not null && ReferenceEquals(d, principal);
        }

        var textoPrincipal = string.Join("\n\n", ord.Documentos
            .Where(d => d.TipoDocumento == "TEXTO_DEFINITIVO" && !string.IsNullOrWhiteSpace(d.TextoExtraido))
            .Select(d => d.TextoExtraido));
        var anexosTexto = string.Join("\n\n", ord.Documentos
            .Where(d => d.TipoDocumento == "ANEXO" && !string.IsNullOrWhiteSpace(d.TextoExtraido))
            .Select(d => d.TextoExtraido));
        var antecedentesTexto = string.Join("\n\n", ord.Documentos
            .Where(d => d.TipoDocumento == "TABLA_ANTECEDENTES" && !string.IsNullOrWhiteSpace(d.TextoExtraido))
            .Select(d => d.TextoExtraido));

        ord.TextoCompleto = string.Join("\n\n", new[] { textoPrincipal, anexosTexto }.Where(s => !string.IsNullOrWhiteSpace(s)));
        ord.AntecedentesTexto = antecedentesTexto;
        ord.CantidadAnexos = ord.Documentos.Count(d => d.TipoDocumento == "ANEXO");
    }

    private static OrdenanzaDetalleDto MapOrdenanzaDetalle(IndexedOrdenanza ord)
    {
        var docs = ord.Documentos
            .OrderBy(d => d.OrdenVisual)
            .Select(d => new DocumentoDto(
                d.Id,
                d.OrdenanzaId,
                d.TipoDocumento,
                d.Etiqueta,
                d.OrdenVisual,
                d.NombreArchivo,
                d.RutaRelativa,
                d.Extension,
                d.TamanoBytes,
                d.TextoExtraido,
                d.EsPrincipal))
            .ToList();

        return new OrdenanzaDetalleDto(
            ord.Id,
            ord.RamaId,
            ord.RamaRomano,
            ord.RamaNombre,
            ord.Numero,
            ord.CodigoDigesto,
            ord.NumeroAnterior,
            ord.Anio,
            ord.TipoNorma,
            ord.Titulo,
            ord.TemaGeneral,
            ord.Estado,
            ord.FechaSancion,
            ord.Observaciones,
            ord.TipoBoletin,
            ord.NumeroBoletin,
            ord.FechaPublicacion,
            ord.PaginaBoletin,
            ord.TipoPromulgacion,
            ord.DecretoPromulgatorio,
            ord.FechaPromulgacion,
            ord.CarpetaRelativa,
            ord.TextoCompleto,
            ord.AntecedentesTexto,
            ord.AniosAntecedentes,
            ord.NormasAntecedentes,
            ord.CantidadAnexos,
            docs);
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static List<RamaDto> BuildRamasDto(IndexedDataset dataset)
    {
        var counts = dataset.Ordenanzas
            .GroupBy(o => o.RamaId)
            .ToDictionary(g => g.Key, g => g.Count());

        return dataset.Ramas
            .OrderBy(r => r.Orden)
            .Select(r => new RamaDto(
                r.Id,
                r.NumeroRomano,
                r.Orden,
                r.Nombre,
                r.CarpetaOrigen,
                r.Descripcion,
                counts.GetValueOrDefault(r.Id, 0)))
            .ToList();
    }

    private static int ComputeRelevanceScore(IndexedOrdenanza ord, string[] tokens)
    {
        var codeNorm = DocumentTextExtractor.NormalizeForSearch(ord.CodigoDigesto);
        var prevNorm = DocumentTextExtractor.NormalizeForSearch(ord.NumeroAnterior);
        var normasAntNorm = DocumentTextExtractor.NormalizeForSearch(ord.NormasAntecedentes);
        var titleNorm = DocumentTextExtractor.NormalizeForSearch(ord.Titulo);
        var topicNorm = DocumentTextExtractor.NormalizeForSearch(ord.TemaGeneral);
        var obsNorm = DocumentTextExtractor.NormalizeForSearch(ord.Observaciones);
        var bodyNorm = DocumentTextExtractor.NormalizeForSearch(ord.TextoCompleto);
        var antNorm = DocumentTextExtractor.NormalizeForSearch(ord.AntecedentesTexto);

        int totalScore = 0;
        foreach (var token in tokens)
        {
            int tokenScore = 0;
            if (codeNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 120;
            if (prevNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 110;
            if (normasAntNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 90;
            if (titleNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 80;
            if (topicNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 50;
            if (obsNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 30;
            if (bodyNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 15;
            if (antNorm.Contains(token, StringComparison.Ordinal)) tokenScore += 10;

            if (tokenScore == 0)
            {
                return 0;
            }
            totalScore += tokenScore;
        }

        return totalScore;
    }

    public static string? BuildSnippet(IndexedOrdenanza ord, string rawQuery)
    {
        return BuildSnippetFromTexts(
            rawQuery,
            ord.TemaGeneral,
            ord.Observaciones,
            ord.TextoCompleto,
            ord.AntecedentesTexto);
    }

    public static string? BuildSnippetFromTexts(string? rawQuery, params string?[] sources)
    {
        if (string.IsNullOrWhiteSpace(rawQuery)) return null;

        var tokens = DocumentTextExtractor.NormalizeForSearch(rawQuery)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (tokens.Length == 0) return null;

        foreach (var src in sources)
        {
            if (string.IsNullOrWhiteSpace(src)) continue;

            var compact = src.Replace('\r', ' ').Replace('\n', ' ');
            int idx = -1;
            foreach (var token in tokens)
            {
                idx = compact.IndexOf(token, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) break;
            }

            if (idx < 0)
            {
                var norm = DocumentTextExtractor.NormalizeForSearch(compact);
                foreach (var token in tokens)
                {
                    var normIdx = norm.IndexOf(token, StringComparison.Ordinal);
                    if (normIdx >= 0)
                    {
                        idx = Math.Min(normIdx, Math.Max(0, compact.Length - 1));
                        break;
                    }
                }
            }

            if (idx >= 0)
            {
                int start = Math.Max(0, idx - 85);
                int len = Math.Min(220, compact.Length - start);
                var slice = compact.Substring(start, len).Trim();
                if (start > 0) slice = "…" + slice;
                if (start + len < compact.Length) slice += "…";
                return slice;
            }
        }

        return null;
    }
}
