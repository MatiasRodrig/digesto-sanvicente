using System.Text;
using Dapper;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using MySqlConnector;

namespace DigestoSanVicente.Api.Data;

public sealed class MariaDbDigestoRepository(
    IConfiguration configuration,
    OrdenanzaIndexerService indexer,
    ILogger<MariaDbDigestoRepository> logger) : IDigestoRepository
{
    public string StorageMode => "MariaDb";

    private MySqlConnection CreateConnection()
    {
        var connStr = configuration.GetConnectionString("MariaDb")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:MariaDb en la configuración.");
        return new MySqlConnection(connStr);
    }

    public async Task<ResumenDigestoDto> GetResumenAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var ramas = (await GetRamasInternalAsync(conn)).ToList();
        var counts = await conn.QuerySingleAsync<ResumenCountsRow>(
            """
            SELECT
                (SELECT COUNT(*) FROM ordenanzas) AS TotalOrdenanzas,
                (SELECT COUNT(*) FROM ordenanza_documentos) AS TotalDocumentos,
                (SELECT COUNT(*) FROM ordenanzas WHERE cantidad_anexos > 0) AS TotalConAnexos;
            """);

        return new ResumenDigestoDto(
            ramas.Count,
            counts.TotalOrdenanzas,
            counts.TotalDocumentos,
            counts.TotalConAnexos,
            StorageMode,
            ramas);
    }

    public async Task<IReadOnlyList<RamaDto>> GetRamasAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await GetRamasInternalAsync(conn);
    }

    private static async Task<IReadOnlyList<RamaDto>> GetRamasInternalAsync(MySqlConnection conn)
    {
        var rows = await conn.QueryAsync<RamaRow>(
            """
            SELECT
                r.id AS Id,
                r.numero_romano AS NumeroRomano,
                r.orden AS Orden,
                r.nombre AS Nombre,
                r.carpeta_origen AS CarpetaOrigen,
                r.descripcion AS Descripcion,
                COUNT(o.id) AS CantidadOrdenanzas
            FROM ramas r
            LEFT JOIN ordenanzas o ON o.rama_id = r.id
            GROUP BY r.id, r.numero_romano, r.orden, r.nombre, r.carpeta_origen, r.descripcion
            ORDER BY r.orden ASC;
            """);
        return rows.Select(r => new RamaDto(
            r.Id,
            r.NumeroRomano,
            r.Orden,
            r.Nombre,
            r.CarpetaOrigen,
            r.Descripcion,
            r.CantidadOrdenanzas)).ToList();
    }

    public async Task<FiltrosDisponiblesDto> GetFiltrosAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var ramas = await GetRamasInternalAsync(conn);
        var tipos = (await conn.QueryAsync<string>(
            "SELECT DISTINCT tipo_norma FROM ordenanzas WHERE tipo_norma IS NOT NULL AND tipo_norma <> '' ORDER BY tipo_norma ASC;")).ToList();
        var anios = (await conn.QueryAsync<int>(
            "SELECT DISTINCT anio FROM ordenanzas WHERE anio IS NOT NULL ORDER BY anio DESC;")).ToList();
        var aniosAntecedentesRaw = await conn.QueryAsync<string>(
            "SELECT anios_antecedentes FROM ordenanzas WHERE anios_antecedentes IS NOT NULL AND anios_antecedentes <> '';");
        var aniosTodos = anios
            .Concat(aniosAntecedentesRaw
                .SelectMany(s => s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Select(s => int.TryParse(s, out int y) ? y : 0)
                .Where(y => y > 0))
            .Distinct()
            .OrderByDescending(y => y)
            .ToList();
        var formatos = (await conn.QueryAsync<string>(
            "SELECT DISTINCT UPPER(extension) FROM ordenanza_documentos ORDER BY 1 ASC;")).ToList();

        return new FiltrosDisponiblesDto(ramas, tipos, anios, aniosTodos, formatos);
    }

    public async Task<PagedResultDto<OrdenanzaResumenDto>> SearchOrdenanzasAsync(BusquedaQuery query, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var where = new StringBuilder("WHERE 1=1 ");
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Rama))
        {
            where.Append("AND UPPER(r.numero_romano) = UPPER(@Rama) ");
            parameters.Add("Rama", query.Rama.Trim());
        }

        if (!string.IsNullOrWhiteSpace(query.Numero))
        {
            var numRaw = query.Numero.Trim();
            if (int.TryParse(numRaw, out int exactNum))
            {
                where.Append("AND (o.numero = @NumeroInt OR o.numero_anterior LIKE @NumeroLike OR o.normas_antecedentes LIKE @NumeroLike) ");
                parameters.Add("NumeroInt", exactNum);
                parameters.Add("NumeroLike", $"%{numRaw}%");
            }
            else
            {
                where.Append("AND (o.codigo_digesto LIKE @NumeroLike OR o.numero_anterior LIKE @NumeroLike OR o.normas_antecedentes LIKE @NumeroLike) ");
                parameters.Add("NumeroLike", $"%{numRaw}%");
            }
        }

        if (!string.IsNullOrWhiteSpace(query.NumeroAnterior))
        {
            where.Append("AND (o.numero_anterior LIKE @NumeroAnterior OR o.normas_antecedentes LIKE @NumeroAnterior) ");
            parameters.Add("NumeroAnterior", $"%{query.NumeroAnterior.Trim()}%");
        }

        if (query.Anio.HasValue)
        {
            if (query.IncluirRefundidas)
            {
                where.Append("AND (o.anio = @Anio OR o.anios_antecedentes LIKE @AnioLike) ");
                parameters.Add("Anio", query.Anio.Value);
                parameters.Add("AnioLike", $"%{query.Anio.Value}%");
            }
            else
            {
                where.Append("AND o.anio = @Anio ");
                parameters.Add("Anio", query.Anio.Value);
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Tipo))
        {
            where.Append("AND LOWER(o.tipo_norma) = LOWER(@Tipo) ");
            parameters.Add("Tipo", query.Tipo.Trim());
        }

        if (query.ConAnexos == true)
        {
            where.Append("AND o.cantidad_anexos > 0 ");
        }

        if (!string.IsNullOrWhiteSpace(query.Formato))
        {
            var fmt = query.Formato.Trim().ToLowerInvariant();
            if (fmt == "pdf")
            {
                where.Append("AND EXISTS (SELECT 1 FROM ordenanza_documentos d WHERE d.ordenanza_id = o.id AND LOWER(d.extension) = 'pdf') ");
            }
            else if (fmt is "word" or "docx" or "doc")
            {
                where.Append("AND EXISTS (SELECT 1 FROM ordenanza_documentos d WHERE d.ordenanza_id = o.id AND LOWER(d.extension) IN ('docx', 'doc')) ");
            }
        }

        var tokens = string.IsNullOrWhiteSpace(query.Q)
            ? []
            : query.Q.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var scoreExpr = new StringBuilder("0");
        for (int i = 0; i < tokens.Length; i++)
        {
            var pName = $"q{i}";
            parameters.Add(pName, $"%{tokens[i]}%");

            where.Append(
                $"""
                AND (
                    o.codigo_digesto LIKE @{pName}
                    OR o.numero_anterior LIKE @{pName}
                    OR o.normas_antecedentes LIKE @{pName}
                    OR o.titulo LIKE @{pName}
                    OR o.tema_general LIKE @{pName}
                    OR o.observaciones LIKE @{pName}
                    OR o.texto_completo LIKE @{pName}
                    OR o.antecedentes_texto LIKE @{pName}
                ) 
                """);

            scoreExpr.Append(
                $"""
                + (CASE WHEN o.codigo_digesto LIKE @{pName} THEN 120 ELSE 0 END)
                + (CASE WHEN o.numero_anterior LIKE @{pName} THEN 110 ELSE 0 END)
                + (CASE WHEN o.normas_antecedentes LIKE @{pName} THEN 90 ELSE 0 END)
                + (CASE WHEN o.titulo LIKE @{pName} THEN 80 ELSE 0 END)
                + (CASE WHEN o.tema_general LIKE @{pName} THEN 50 ELSE 0 END)
                + (CASE WHEN o.observaciones LIKE @{pName} THEN 30 ELSE 0 END)
                + (CASE WHEN o.texto_completo LIKE @{pName} THEN 15 ELSE 0 END)
                + (CASE WHEN o.antecedentes_texto LIKE @{pName} THEN 10 ELSE 0 END)
                """);
        }

        var countSql = $"SELECT COUNT(*) FROM ordenanzas o INNER JOIN ramas r ON r.id = o.rama_id {where};";
        int totalItems = await conn.ExecuteScalarAsync<int>(countSql, parameters);

        int pageSize = Math.Clamp(query.PageSize, 1, 50);
        int totalPages = totalItems == 0 ? 1 : (int)Math.Ceiling(totalItems / (double)pageSize);
        int page = Math.Clamp(query.Page, 1, totalPages);
        int offset = (page - 1) * pageSize;
        parameters.Add("Limit", pageSize);
        parameters.Add("Offset", offset);

        string orderBy = (query.Orden?.ToLowerInvariant()) switch
        {
            "anio_desc" => "ORDER BY COALESCE(o.anio, 0) DESC, r.orden ASC, o.numero ASC",
            "anio_asc" => "ORDER BY COALESCE(o.anio, 9999) ASC, r.orden ASC, o.numero ASC",
            "relevancia" when tokens.Length > 0 => "ORDER BY relevance_score DESC, r.orden ASC, o.numero ASC",
            _ when tokens.Length > 0 => "ORDER BY relevance_score DESC, r.orden ASC, o.numero ASC",
            _ => "ORDER BY r.orden ASC, o.numero ASC"
        };

        var sql =
            $"""
            SELECT
                o.id AS Id,
                o.rama_id AS RamaId,
                r.numero_romano AS RamaRomano,
                r.nombre AS RamaNombre,
                o.numero AS Numero,
                o.codigo_digesto AS CodigoDigesto,
                o.numero_anterior AS NumeroAnterior,
                o.anio AS Anio,
                o.fecha_sancion AS FechaSancion,
                o.anios_antecedentes AS AniosAntecedentes,
                o.normas_antecedentes AS NormasAntecedentes,
                o.tipo_norma AS TipoNorma,
                o.titulo AS Titulo,
                o.tema_general AS TemaGeneral,
                o.estado AS Estado,
                o.cantidad_anexos AS CantidadAnexos,
                (SELECT COUNT(*) FROM ordenanza_documentos d WHERE d.ordenanza_id = o.id) AS CantidadDocumentos,
                EXISTS (SELECT 1 FROM ordenanza_documentos d WHERE d.ordenanza_id = o.id AND LOWER(d.extension) = 'pdf') AS TienePdf,
                EXISTS (SELECT 1 FROM ordenanza_documentos d WHERE d.ordenanza_id = o.id AND LOWER(d.extension) IN ('docx', 'doc')) AS TieneWord,
                o.observaciones AS Observaciones,
                o.texto_completo AS TextoCompleto,
                o.antecedentes_texto AS AntecedentesTexto,
                ({scoreExpr}) AS relevance_score
            FROM ordenanzas o
            INNER JOIN ramas r ON r.id = o.rama_id
            {where}
            {orderBy}
            LIMIT @Limit OFFSET @Offset;
            """;

        var rows = await conn.QueryAsync<SearchRow>(sql, parameters);
        var items = rows.Select(row => new OrdenanzaResumenDto(
            row.Id,
            row.RamaId,
            row.RamaRomano,
            row.RamaNombre,
            row.Numero,
            row.CodigoDigesto,
            row.NumeroAnterior,
            row.Anio,
            row.FechaSancion,
            row.AniosAntecedentes,
            row.NormasAntecedentes,
            row.TipoNorma,
            row.Titulo,
            row.TemaGeneral,
            row.Estado,
            row.CantidadAnexos,
            row.CantidadDocumentos,
            row.TienePdf,
            row.TieneWord,
            tokens.Length > 0
                ? LocalIndexDigestoRepository.BuildSnippetFromTexts(
                    query.Q,
                    row.TemaGeneral,
                    row.Observaciones,
                    row.TextoCompleto,
                    row.AntecedentesTexto)
                : null)).ToList();

        return new PagedResultDto<OrdenanzaResumenDto>(items, totalItems, page, pageSize, totalPages);
    }

    public async Task<OrdenanzaDetalleDto?> GetOrdenanzaByIdAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var row = await conn.QuerySingleOrDefaultAsync<DetalleRow>(
            """
            SELECT
                o.id AS Id,
                o.rama_id AS RamaId,
                r.numero_romano AS RamaRomano,
                r.nombre AS RamaNombre,
                o.numero AS Numero,
                o.codigo_digesto AS CodigoDigesto,
                o.numero_anterior AS NumeroAnterior,
                o.anio AS Anio,
                o.tipo_norma AS TipoNorma,
                o.titulo AS Titulo,
                o.tema_general AS TemaGeneral,
                o.estado AS Estado,
                o.fecha_sancion AS FechaSancion,
                o.observaciones AS Observaciones,
                o.tipo_boletin AS TipoBoletin,
                o.numero_boletin AS NumeroBoletin,
                o.fecha_publicacion AS FechaPublicacion,
                o.pagina_boletin AS PaginaBoletin,
                o.tipo_promulgacion AS TipoPromulgacion,
                o.decreto_promulgatorio AS DecretoPromulgatorio,
                o.fecha_promulgacion AS FechaPromulgacion,
                o.carpeta_relativa AS CarpetaRelativa,
                o.texto_completo AS TextoCompleto,
                o.antecedentes_texto AS AntecedentesTexto,
                o.anios_antecedentes AS AniosAntecedentes,
                o.normas_antecedentes AS NormasAntecedentes,
                o.cantidad_anexos AS CantidadAnexos
            FROM ordenanzas o
            INNER JOIN ramas r ON r.id = o.rama_id
            WHERE o.id = @Id;
            """,
            new { Id = id });

        if (row is null) return null;

        var docs = (await conn.QueryAsync<DocumentoRow>(
            """
            SELECT
                id AS Id,
                ordenanza_id AS OrdenanzaId,
                tipo_documento AS TipoDocumento,
                etiqueta AS Etiqueta,
                orden_visual AS OrdenVisual,
                nombre_archivo AS NombreArchivo,
                ruta_relativa AS RutaRelativa,
                extension AS Extension,
                tamano_bytes AS TamanoBytes,
                texto_extraido AS TextoExtraido,
                es_principal AS EsPrincipal
            FROM ordenanza_documentos
            WHERE ordenanza_id = @Id
            ORDER BY orden_visual ASC, nombre_archivo ASC;
            """,
            new { Id = id })).Select(MapDocumento).ToList();

        return new OrdenanzaDetalleDto(
            row.Id,
            row.RamaId,
            row.RamaRomano,
            row.RamaNombre,
            row.Numero,
            row.CodigoDigesto,
            row.NumeroAnterior,
            row.Anio,
            row.TipoNorma,
            row.Titulo,
            row.TemaGeneral,
            row.Estado,
            row.FechaSancion,
            row.Observaciones,
            row.TipoBoletin,
            row.NumeroBoletin,
            row.FechaPublicacion,
            row.PaginaBoletin,
            row.TipoPromulgacion,
            row.DecretoPromulgatorio,
            row.FechaPromulgacion,
            row.CarpetaRelativa,
            row.TextoCompleto,
            row.AntecedentesTexto,
            row.AniosAntecedentes,
            row.NormasAntecedentes,
            row.CantidadAnexos,
            docs);
    }

    public async Task<DocumentoDto?> GetDocumentoByIdAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var row = await conn.QuerySingleOrDefaultAsync<DocumentoRow>(
            """
            SELECT
                id AS Id,
                ordenanza_id AS OrdenanzaId,
                tipo_documento AS TipoDocumento,
                etiqueta AS Etiqueta,
                orden_visual AS OrdenVisual,
                nombre_archivo AS NombreArchivo,
                ruta_relativa AS RutaRelativa,
                extension AS Extension,
                tamano_bytes AS TamanoBytes,
                texto_extraido AS TextoExtraido,
                es_principal AS EsPrincipal
            FROM ordenanza_documentos
            WHERE id = @Id;
            """,
            new { Id = id });

        return row is null ? null : MapDocumento(row);
    }

    public async Task<IReadOnlyList<AutoridadDto>> GetAutoridadesAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var rows = await conn.QueryAsync<AutoridadRow>(
            """
            SELECT
                id AS Id,
                cargo AS Cargo,
                nombre_completo AS NombreCompleto,
                area AS Area,
                foto_url AS FotoUrl,
                orden AS Orden,
                activo AS Activo,
                (nombre_completo IS NULL OR TRIM(nombre_completo) = '') AS Pendiente
            FROM autoridades
            WHERE activo = 1
            ORDER BY orden ASC;
            """);
        return rows.Select(r => new AutoridadDto(
            r.Id,
            r.Cargo,
            r.NombreCompleto,
            r.Area,
            r.FotoUrl,
            r.Orden,
            r.Activo,
            r.Pendiente)).ToList();
    }

    public async Task<IReadOnlyList<PaginaInstitucionalDto>> GetPaginasAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var rows = await conn.QueryAsync<PaginaRow>(
            """
            SELECT
                id AS Id,
                slug AS Slug,
                titulo AS Titulo,
                resumen AS Resumen,
                contenido_html AS ContenidoHtml,
                pendiente AS Pendiente,
                orden AS Orden
            FROM paginas_institucionales
            ORDER BY orden ASC;
            """);
        return rows.Select(MapPagina).ToList();
    }

    public async Task<PaginaInstitucionalDto?> GetPaginaBySlugAsync(string slug, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var row = await conn.QuerySingleOrDefaultAsync<PaginaRow>(
            """
            SELECT
                id AS Id,
                slug AS Slug,
                titulo AS Titulo,
                resumen AS Resumen,
                contenido_html AS ContenidoHtml,
                pendiente AS Pendiente,
                orden AS Orden
            FROM paginas_institucionales
            WHERE slug = @Slug;
            """,
            new { Slug = slug });

        return row is null ? null : MapPagina(row);
    }

    public async Task<IReadOnlyList<DocumentoInstitucionalDto>> GetDocumentosInstitucionalesAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var rows = await conn.QueryAsync<DocumentoInstitucionalRow>(
            """
            SELECT
                id AS Id,
                categoria AS Categoria,
                titulo AS Titulo,
                descripcion AS Descripcion,
                ruta_archivo AS RutaArchivo,
                pendiente AS Pendiente,
                orden AS Orden
            FROM documentos_institucionales
            ORDER BY orden ASC;
            """);
        return rows.Select(r => new DocumentoInstitucionalDto(
            r.Id,
            r.Categoria,
            r.Titulo,
            r.Descripcion,
            r.RutaArchivo,
            r.Pendiente,
            r.Orden)).ToList();
    }

    public async Task<IReadOnlyList<BoletinOficialDto>> GetBoletinesAsync(int? anio, string? numero, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var where = new StringBuilder("WHERE 1=1 ");
        var p = new DynamicParameters();
        if (anio.HasValue)
        {
            where.Append("AND anio = @Anio ");
            p.Add("Anio", anio.Value);
        }
        if (!string.IsNullOrWhiteSpace(numero))
        {
            where.Append("AND numero LIKE @Numero ");
            p.Add("Numero", $"%{numero.Trim()}%");
        }

        var rows = await conn.QueryAsync<BoletinOficialDto>(
            $"""
            SELECT
                id AS Id,
                anio AS Anio,
                numero AS Numero,
                fecha_publicacion AS FechaPublicacion,
                titulo AS Titulo,
                ruta_archivo AS RutaArchivo
            FROM boletines_oficiales
            {where}
            ORDER BY anio DESC, numero DESC;
            """,
            p);
        return rows.ToList();
    }

    public async Task<IReadOnlyList<ConsolidacionDto>> GetConsolidacionesAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var rows = await conn.QueryAsync<ConsolidacionDto>(
            """
            SELECT
                id AS Id,
                numero_edicion AS NumeroEdicion,
                anio AS Anio,
                titulo AS Titulo,
                estado AS Estado,
                descripcion AS Descripcion,
                ruta_proyecto AS RutaProyecto
            FROM consolidaciones
            ORDER BY anio DESC, id DESC;
            """);
        return rows.ToList();
    }

    // ==================== ADMIN: AUTORIDADES ====================

    public async Task<IReadOnlyList<AutoridadDto>> GetAllAutoridadesAdminAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var rows = await conn.QueryAsync<AutoridadRow>(
            """
            SELECT
                id AS Id,
                cargo AS Cargo,
                nombre_completo AS NombreCompleto,
                area AS Area,
                foto_url AS FotoUrl,
                orden AS Orden,
                activo AS Activo,
                (nombre_completo IS NULL OR TRIM(nombre_completo) = '') AS Pendiente
            FROM autoridades
            ORDER BY orden ASC, id ASC;
            """);
        return rows.Select(MapAutoridad).ToList();
    }

    public async Task<AutoridadDto> CreateAutoridadAsync(UpsertAutoridadRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        try
        {
            var id = await conn.ExecuteScalarAsync<int>(
                """
                INSERT INTO autoridades (cargo, nombre_completo, area, foto_url, orden, activo)
                VALUES (@Cargo, @NombreCompleto, @Area, @FotoUrl, @Orden, @Activo);
                SELECT LAST_INSERT_ID();
                """,
                new
                {
                    Cargo = request.Cargo.Trim(),
                    NombreCompleto = NullIfEmpty(request.NombreCompleto),
                    Area = NullIfEmpty(request.Area),
                    FotoUrl = NullIfEmpty(request.FotoUrl),
                    request.Orden,
                    Activo = request.Activo ? 1 : 0
                });

            return (await GetAutoridadByIdAsync(conn, id))!;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe una autoridad registrada con el cargo '{request.Cargo.Trim()}'.");
        }
    }

    public async Task<AutoridadDto?> UpdateAutoridadAsync(int id, UpsertAutoridadRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        try
        {
            int affected = await conn.ExecuteAsync(
                """
                UPDATE autoridades
                SET cargo = @Cargo,
                    nombre_completo = @NombreCompleto,
                    area = @Area,
                    foto_url = @FotoUrl,
                    orden = @Orden,
                    activo = @Activo
                WHERE id = @Id;
                """,
                new
                {
                    Id = id,
                    Cargo = request.Cargo.Trim(),
                    NombreCompleto = NullIfEmpty(request.NombreCompleto),
                    Area = NullIfEmpty(request.Area),
                    FotoUrl = NullIfEmpty(request.FotoUrl),
                    request.Orden,
                    Activo = request.Activo ? 1 : 0
                });

            return affected == 0 ? null : await GetAutoridadByIdAsync(conn, id);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe otra autoridad con el cargo '{request.Cargo.Trim()}'.");
        }
    }

    public async Task<AutoridadDto?> UpdateAutoridadFotoAsync(int id, string fotoUrl, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            "UPDATE autoridades SET foto_url = @FotoUrl WHERE id = @Id;",
            new { Id = id, FotoUrl = fotoUrl });

        return affected == 0 ? null : await GetAutoridadByIdAsync(conn, id);
    }

    public async Task<bool> DeleteAutoridadAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        int affected = await conn.ExecuteAsync("DELETE FROM autoridades WHERE id = @Id;", new { Id = id });
        return affected > 0;
    }

    private static async Task<AutoridadDto?> GetAutoridadByIdAsync(MySqlConnection conn, int id)
    {
        var row = await conn.QuerySingleOrDefaultAsync<AutoridadRow>(
            """
            SELECT
                id AS Id,
                cargo AS Cargo,
                nombre_completo AS NombreCompleto,
                area AS Area,
                foto_url AS FotoUrl,
                orden AS Orden,
                activo AS Activo,
                (nombre_completo IS NULL OR TRIM(nombre_completo) = '') AS Pendiente
            FROM autoridades
            WHERE id = @Id;
            """,
            new { Id = id });
        return row is null ? null : MapAutoridad(row);
    }

    // ==================== ADMIN: PAGINAS INSTITUCIONALES ====================

    public async Task<PaginaInstitucionalDto> CreatePaginaAsync(UpsertPaginaRequest request, string sanitizedHtml, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var slug = request.Slug.Trim().ToLowerInvariant();
        try
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO paginas_institucionales (slug, titulo, resumen, contenido_html, pendiente, orden)
                VALUES (@Slug, @Titulo, @Resumen, @ContenidoHtml, @Pendiente, @Orden);
                """,
                new
                {
                    Slug = slug,
                    Titulo = request.Titulo.Trim(),
                    Resumen = NullIfEmpty(request.Resumen),
                    ContenidoHtml = NullIfEmpty(sanitizedHtml),
                    Pendiente = (request.Pendiente || string.IsNullOrWhiteSpace(sanitizedHtml)) ? 1 : 0,
                    request.Orden
                });

            return (await GetPaginaBySlugAsync(slug, ct))!;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe una página institucional con el slug '{slug}'.");
        }
    }

    public async Task<PaginaInstitucionalDto?> UpdatePaginaBySlugAsync(string slug, UpsertPaginaRequest request, string sanitizedHtml, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            """
            UPDATE paginas_institucionales
            SET titulo = @Titulo,
                resumen = @Resumen,
                contenido_html = @ContenidoHtml,
                pendiente = @Pendiente,
                orden = @Orden
            WHERE slug = @Slug;
            """,
            new
            {
                Slug = slug.Trim().ToLowerInvariant(),
                Titulo = request.Titulo.Trim(),
                Resumen = NullIfEmpty(request.Resumen),
                ContenidoHtml = NullIfEmpty(sanitizedHtml),
                Pendiente = (request.Pendiente || string.IsNullOrWhiteSpace(sanitizedHtml)) ? 1 : 0,
                request.Orden
            });

        return affected == 0 ? null : await GetPaginaBySlugAsync(slug.Trim().ToLowerInvariant(), ct);
    }

    public async Task<bool> DeletePaginaBySlugAsync(string slug, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        int affected = await conn.ExecuteAsync(
            "DELETE FROM paginas_institucionales WHERE slug = @Slug;",
            new { Slug = slug.Trim().ToLowerInvariant() });
        return affected > 0;
    }

    // ==================== ADMIN: DOCUMENTOS INSTITUCIONALES ====================

    public async Task<DocumentoInstitucionalDto> CreateDocumentoInstitucionalAsync(UpsertDocumentoInstitucionalRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        try
        {
            var id = await conn.ExecuteScalarAsync<int>(
                """
                INSERT INTO documentos_institucionales (categoria, titulo, descripcion, ruta_archivo, pendiente, orden)
                VALUES (@Categoria, @Titulo, @Descripcion, @RutaArchivo, @Pendiente, @Orden);
                SELECT LAST_INSERT_ID();
                """,
                new
                {
                    Categoria = request.Categoria.Trim(),
                    Titulo = request.Titulo.Trim(),
                    Descripcion = NullIfEmpty(request.Descripcion),
                    RutaArchivo = NullIfEmpty(request.RutaArchivo),
                    Pendiente = (request.Pendiente || string.IsNullOrWhiteSpace(request.RutaArchivo)) ? 1 : 0,
                    request.Orden
                });

            return (await GetDocumentoInstitucionalByIdAsync(conn, id))!;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe un documento institucional con el título '{request.Titulo.Trim()}'.");
        }
    }

    public async Task<DocumentoInstitucionalDto?> UpdateDocumentoInstitucionalAsync(int id, UpsertDocumentoInstitucionalRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        try
        {
            int affected = await conn.ExecuteAsync(
                """
                UPDATE documentos_institucionales
                SET categoria = @Categoria,
                    titulo = @Titulo,
                    descripcion = @Descripcion,
                    ruta_archivo = @RutaArchivo,
                    pendiente = @Pendiente,
                    orden = @Orden
                WHERE id = @Id;
                """,
                new
                {
                    Id = id,
                    Categoria = request.Categoria.Trim(),
                    Titulo = request.Titulo.Trim(),
                    Descripcion = NullIfEmpty(request.Descripcion),
                    RutaArchivo = NullIfEmpty(request.RutaArchivo),
                    Pendiente = (request.Pendiente || string.IsNullOrWhiteSpace(request.RutaArchivo)) ? 1 : 0,
                    request.Orden
                });

            return affected == 0 ? null : await GetDocumentoInstitucionalByIdAsync(conn, id);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe otro documento institucional con el título '{request.Titulo.Trim()}'.");
        }
    }

    public async Task<DocumentoInstitucionalDto?> UpdateDocumentoInstitucionalArchivoAsync(int id, string rutaArchivo, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            "UPDATE documentos_institucionales SET ruta_archivo = @RutaArchivo, pendiente = 0 WHERE id = @Id;",
            new { Id = id, RutaArchivo = rutaArchivo });

        return affected == 0 ? null : await GetDocumentoInstitucionalByIdAsync(conn, id);
    }

    public async Task<bool> DeleteDocumentoInstitucionalAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        int affected = await conn.ExecuteAsync("DELETE FROM documentos_institucionales WHERE id = @Id;", new { Id = id });
        return affected > 0;
    }

    private static async Task<DocumentoInstitucionalDto?> GetDocumentoInstitucionalByIdAsync(MySqlConnection conn, int id)
    {
        var row = await conn.QuerySingleOrDefaultAsync<DocumentoInstitucionalRow>(
            """
            SELECT
                id AS Id,
                categoria AS Categoria,
                titulo AS Titulo,
                descripcion AS Descripcion,
                ruta_archivo AS RutaArchivo,
                pendiente AS Pendiente,
                orden AS Orden
            FROM documentos_institucionales
            WHERE id = @Id;
            """,
            new { Id = id });

        return row is null
            ? null
            : new DocumentoInstitucionalDto(row.Id, row.Categoria, row.Titulo, row.Descripcion, row.RutaArchivo, row.Pendiente, row.Orden);
    }

    // ==================== ADMIN: BOLETINES OFICIALES ====================

    public async Task<BoletinOficialDto> CreateBoletinAsync(UpsertBoletinRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var id = await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO boletines_oficiales (anio, numero, fecha_publicacion, titulo, ruta_archivo)
            VALUES (@Anio, @Numero, @FechaPublicacion, @Titulo, @RutaArchivo);
            SELECT LAST_INSERT_ID();
            """,
            new
            {
                request.Anio,
                Numero = request.Numero.Trim(),
                FechaPublicacion = NullIfEmpty(request.FechaPublicacion),
                Titulo = request.Titulo.Trim(),
                RutaArchivo = NullIfEmpty(request.RutaArchivo)
            });

        return (await GetBoletinByIdAsync(conn, id))!;
    }

    public async Task<BoletinOficialDto?> UpdateBoletinAsync(int id, UpsertBoletinRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            """
            UPDATE boletines_oficiales
            SET anio = @Anio,
                numero = @Numero,
                fecha_publicacion = @FechaPublicacion,
                titulo = @Titulo,
                ruta_archivo = @RutaArchivo
            WHERE id = @Id;
            """,
            new
            {
                Id = id,
                request.Anio,
                Numero = request.Numero.Trim(),
                FechaPublicacion = NullIfEmpty(request.FechaPublicacion),
                Titulo = request.Titulo.Trim(),
                RutaArchivo = NullIfEmpty(request.RutaArchivo)
            });

        return affected == 0 ? null : await GetBoletinByIdAsync(conn, id);
    }

    public async Task<BoletinOficialDto?> UpdateBoletinArchivoAsync(int id, string rutaArchivo, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            "UPDATE boletines_oficiales SET ruta_archivo = @RutaArchivo WHERE id = @Id;",
            new { Id = id, RutaArchivo = rutaArchivo });

        return affected == 0 ? null : await GetBoletinByIdAsync(conn, id);
    }

    public async Task<bool> DeleteBoletinAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        int affected = await conn.ExecuteAsync("DELETE FROM boletines_oficiales WHERE id = @Id;", new { Id = id });
        return affected > 0;
    }

    private static async Task<BoletinOficialDto?> GetBoletinByIdAsync(MySqlConnection conn, int id) =>
        await conn.QuerySingleOrDefaultAsync<BoletinOficialDto>(
            """
            SELECT
                id AS Id,
                anio AS Anio,
                numero AS Numero,
                fecha_publicacion AS FechaPublicacion,
                titulo AS Titulo,
                ruta_archivo AS RutaArchivo
            FROM boletines_oficiales
            WHERE id = @Id;
            """,
            new { Id = id });

    // ==================== ADMIN: CONSOLIDACIONES ====================

    public async Task<ConsolidacionDto> CreateConsolidacionAsync(UpsertConsolidacionRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        try
        {
            var id = await conn.ExecuteScalarAsync<int>(
                """
                INSERT INTO consolidaciones (numero_edicion, anio, titulo, estado, descripcion, ruta_proyecto)
                VALUES (@NumeroEdicion, @Anio, @Titulo, @Estado, @Descripcion, @RutaProyecto);
                SELECT LAST_INSERT_ID();
                """,
                new
                {
                    NumeroEdicion = request.NumeroEdicion.Trim(),
                    request.Anio,
                    Titulo = request.Titulo.Trim(),
                    Estado = string.IsNullOrWhiteSpace(request.Estado) ? "Vigente" : request.Estado.Trim(),
                    Descripcion = NullIfEmpty(request.Descripcion),
                    RutaProyecto = NullIfEmpty(request.RutaProyecto)
                });

            return (await GetConsolidacionByIdAsync(conn, id))!;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe una consolidación '{request.NumeroEdicion.Trim()}' para el año {request.Anio}.");
        }
    }

    public async Task<ConsolidacionDto?> UpdateConsolidacionAsync(int id, UpsertConsolidacionRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        try
        {
            int affected = await conn.ExecuteAsync(
                """
                UPDATE consolidaciones
                SET numero_edicion = @NumeroEdicion,
                    anio = @Anio,
                    titulo = @Titulo,
                    estado = @Estado,
                    descripcion = @Descripcion,
                    ruta_proyecto = @RutaProyecto
                WHERE id = @Id;
                """,
                new
                {
                    Id = id,
                    NumeroEdicion = request.NumeroEdicion.Trim(),
                    request.Anio,
                    Titulo = request.Titulo.Trim(),
                    Estado = string.IsNullOrWhiteSpace(request.Estado) ? "Vigente" : request.Estado.Trim(),
                    Descripcion = NullIfEmpty(request.Descripcion),
                    RutaProyecto = NullIfEmpty(request.RutaProyecto)
                });

            return affected == 0 ? null : await GetConsolidacionByIdAsync(conn, id);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe otra consolidación '{request.NumeroEdicion.Trim()}' para el año {request.Anio}.");
        }
    }

    public async Task<ConsolidacionDto?> UpdateConsolidacionArchivoAsync(int id, string rutaProyecto, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        int affected = await conn.ExecuteAsync(
            "UPDATE consolidaciones SET ruta_proyecto = @RutaProyecto WHERE id = @Id;",
            new { Id = id, RutaProyecto = rutaProyecto });

        return affected == 0 ? null : await GetConsolidacionByIdAsync(conn, id);
    }

    public async Task<bool> DeleteConsolidacionAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        int affected = await conn.ExecuteAsync("DELETE FROM consolidaciones WHERE id = @Id;", new { Id = id });
        return affected > 0;
    }

    private static async Task<ConsolidacionDto?> GetConsolidacionByIdAsync(MySqlConnection conn, int id) =>
        await conn.QuerySingleOrDefaultAsync<ConsolidacionDto>(
            """
            SELECT
                id AS Id,
                numero_edicion AS NumeroEdicion,
                anio AS Anio,
                titulo AS Titulo,
                estado AS Estado,
                descripcion AS Descripcion,
                ruta_proyecto AS RutaProyecto
            FROM consolidaciones
            WHERE id = @Id;
            """,
            new { Id = id });

    // ==================== ADMIN: RAMAS ====================

    public async Task<RamaDto?> GetRamaByIdAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<RamaRow>(
            """
            SELECT
                r.id AS Id,
                r.numero_romano AS NumeroRomano,
                r.orden AS Orden,
                r.nombre AS Nombre,
                r.carpeta_origen AS CarpetaOrigen,
                r.descripcion AS Descripcion,
                COUNT(o.id) AS CantidadOrdenanzas
            FROM ramas r
            LEFT JOIN ordenanzas o ON o.rama_id = r.id
            WHERE r.id = @Id
            GROUP BY r.id, r.numero_romano, r.orden, r.nombre, r.carpeta_origen, r.descripcion;
            """,
            new { Id = id });

        return row is null
            ? null
            : new RamaDto(row.Id, row.NumeroRomano, row.Orden, row.Nombre, row.CarpetaOrigen, row.Descripcion, row.CantidadOrdenanzas);
    }

    public async Task<RamaDto> CreateRamaAsync(UpsertRamaRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var romano = request.NumeroRomano.Trim().ToUpperInvariant();
        try
        {
            var id = await conn.ExecuteScalarAsync<int>(
                """
                INSERT INTO ramas (numero_romano, orden, nombre, carpeta_origen, descripcion)
                VALUES (@NumeroRomano, @Orden, @Nombre, @CarpetaOrigen, @Descripcion);
                SELECT LAST_INSERT_ID();
                """,
                new
                {
                    NumeroRomano = romano,
                    request.Orden,
                    Nombre = request.Nombre.Trim(),
                    CarpetaOrigen = request.CarpetaOrigen.Trim(),
                    Descripcion = NullIfEmpty(request.Descripcion)
                });

            return (await GetRamaByIdAsync(id, ct))!;
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe una rama con el número romano '{romano}'.");
        }
    }

    public async Task<RamaDto?> UpdateRamaAsync(int id, UpsertRamaRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var romano = request.NumeroRomano.Trim().ToUpperInvariant();
        try
        {
            int affected = await conn.ExecuteAsync(
                """
                UPDATE ramas
                SET numero_romano = @NumeroRomano,
                    orden = @Orden,
                    nombre = @Nombre,
                    carpeta_origen = @CarpetaOrigen,
                    descripcion = @Descripcion
                WHERE id = @Id;
                """,
                new
                {
                    Id = id,
                    NumeroRomano = romano,
                    request.Orden,
                    Nombre = request.Nombre.Trim(),
                    CarpetaOrigen = request.CarpetaOrigen.Trim(),
                    Descripcion = NullIfEmpty(request.Descripcion)
                });

            return affected == 0 ? null : await GetRamaByIdAsync(id, ct);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe otra rama con el número romano '{romano}'.");
        }
    }

    // ==================== ADMIN: ORDENANZAS ====================

    public async Task<int> GetNextOrdenanzaNumeroAsync(int ramaId, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        int maxNum = await conn.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(numero), 0) FROM ordenanzas WHERE rama_id = @RamaId;",
            new { RamaId = ramaId });
        return maxNum + 1;
    }

    public async Task<OrdenanzaDetalleDto> CreateOrdenanzaAsync(
        CreateOrdenanzaRequest request,
        string carpetaRelativa,
        IReadOnlyList<NewOrdenanzaDocumentoInput> documentos,
        CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var rama = await conn.QuerySingleOrDefaultAsync<RamaRow>(
            "SELECT id AS Id, numero_romano AS NumeroRomano, orden AS Orden, nombre AS Nombre, carpeta_origen AS CarpetaOrigen, descripcion AS Descripcion FROM ramas WHERE id = @Id;",
            new { Id = request.RamaId },
            tx) ?? throw new InvalidOperationException("La rama jurídica seleccionada no existe.");

        int numero = request.Numero ?? (await conn.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(numero), 0) + 1 FROM ordenanzas WHERE rama_id = @RamaId;",
            new { request.RamaId },
            tx));

        var codigoDigesto = $"ORDENANZA {rama.NumeroRomano} - N° {numero}";
        var (textoCompleto, antecedentesTexto, cantidadAnexos) = ComputeDocumentAggregates(documentos);

        int newId;
        try
        {
            newId = await conn.ExecuteScalarAsync<int>(
                """
                INSERT INTO ordenanzas (
                    rama_id, numero, codigo_digesto, numero_anterior, anio, tipo_norma,
                    titulo, tema_general, estado, fecha_sancion, observaciones,
                    tipo_boletin, numero_boletin, fecha_publicacion, pagina_boletin,
                    tipo_promulgacion, decreto_promulgatorio, fecha_promulgacion,
                    carpeta_relativa, texto_completo, antecedentes_texto,
                    anios_antecedentes, normas_antecedentes, cantidad_anexos
                ) VALUES (
                    @RamaId, @Numero, @CodigoDigesto, @NumeroAnterior, @Anio, @TipoNorma,
                    @Titulo, @TemaGeneral, @Estado, @FechaSancion, @Observaciones,
                    @TipoBoletin, @NumeroBoletin, @FechaPublicacion, @PaginaBoletin,
                    @TipoPromulgacion, @DecretoPromulgatorio, @FechaPromulgacion,
                    @CarpetaRelativa, @TextoCompleto, @AntecedentesTexto,
                    @AniosAntecedentes, @NormasAntecedentes, @CantidadAnexos
                );
                SELECT LAST_INSERT_ID();
                """,
                new
                {
                    request.RamaId,
                    Numero = numero,
                    CodigoDigesto = codigoDigesto,
                    NumeroAnterior = NullIfEmpty(request.NumeroAnterior),
                    request.Anio,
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
                    TextoCompleto = NullIfEmpty(textoCompleto),
                    AntecedentesTexto = NullIfEmpty(antecedentesTexto),
                    AniosAntecedentes = NullIfEmpty(request.AniosAntecedentes),
                    NormasAntecedentes = NullIfEmpty(request.NormasAntecedentes),
                    CantidadAnexos = cantidadAnexos
                },
                tx);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe la {codigoDigesto} en esta rama.");
        }

        foreach (var doc in documentos)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO ordenanza_documentos (
                    ordenanza_id, tipo_documento, etiqueta, orden_visual,
                    nombre_archivo, ruta_relativa, extension, tamano_bytes,
                    texto_extraido, es_principal
                ) VALUES (
                    @OrdenanzaId, @TipoDocumento, @Etiqueta, @OrdenVisual,
                    @NombreArchivo, @RutaRelativa, @Extension, @TamanoBytes,
                    @TextoExtraido, @EsPrincipal
                );
                """,
                new
                {
                    OrdenanzaId = newId,
                    doc.TipoDocumento,
                    doc.Etiqueta,
                    doc.OrdenVisual,
                    doc.NombreArchivo,
                    doc.RutaRelativa,
                    doc.Extension,
                    doc.TamanoBytes,
                    doc.TextoExtraido,
                    EsPrincipal = doc.EsPrincipal ? 1 : 0
                },
                tx);
        }

        await tx.CommitAsync(ct);
        return (await GetOrdenanzaByIdAsync(newId, ct))!;
    }

    public async Task<OrdenanzaDetalleDto?> UpdateOrdenanzaAsync(int id, UpdateOrdenanzaRequest request, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        var rama = await conn.QuerySingleOrDefaultAsync<RamaRow>(
            "SELECT id AS Id, numero_romano AS NumeroRomano, orden AS Orden, nombre AS Nombre, carpeta_origen AS CarpetaOrigen, descripcion AS Descripcion FROM ramas WHERE id = @Id;",
            new { Id = request.RamaId })
            ?? throw new InvalidOperationException("La rama jurídica seleccionada no existe.");

        var codigoDigesto = $"ORDENANZA {rama.NumeroRomano} - N° {request.Numero}";

        try
        {
            int affected = await conn.ExecuteAsync(
                """
                UPDATE ordenanzas
                SET rama_id = @RamaId,
                    numero = @Numero,
                    codigo_digesto = @CodigoDigesto,
                    numero_anterior = @NumeroAnterior,
                    anio = @Anio,
                    tipo_norma = @TipoNorma,
                    titulo = @Titulo,
                    tema_general = @TemaGeneral,
                    estado = @Estado,
                    fecha_sancion = @FechaSancion,
                    observaciones = @Observaciones,
                    tipo_boletin = @TipoBoletin,
                    numero_boletin = @NumeroBoletin,
                    fecha_publicacion = @FechaPublicacion,
                    pagina_boletin = @PaginaBoletin,
                    tipo_promulgacion = @TipoPromulgacion,
                    decreto_promulgatorio = @DecretoPromulgatorio,
                    fecha_promulgacion = @FechaPromulgacion,
                    anios_antecedentes = @AniosAntecedentes,
                    normas_antecedentes = @NormasAntecedentes
                WHERE id = @Id;
                """,
                new
                {
                    Id = id,
                    request.RamaId,
                    request.Numero,
                    CodigoDigesto = codigoDigesto,
                    NumeroAnterior = NullIfEmpty(request.NumeroAnterior),
                    request.Anio,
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
                    AniosAntecedentes = NullIfEmpty(request.AniosAntecedentes),
                    NormasAntecedentes = NullIfEmpty(request.NormasAntecedentes)
                });

            return affected == 0 ? null : await GetOrdenanzaByIdAsync(id, ct);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            throw new ConflictException($"Ya existe otra {codigoDigesto} en la rama {rama.NumeroRomano}.");
        }
    }

    public async Task<OrdenanzaDetalleDto?> AddOrdenanzaDocumentoAsync(int ordenanzaId, NewOrdenanzaDocumentoInput doc, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        int exists = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM ordenanzas WHERE id = @Id;",
            new { Id = ordenanzaId },
            tx);
        if (exists == 0) return null;

        await conn.ExecuteAsync(
            """
            INSERT INTO ordenanza_documentos (
                ordenanza_id, tipo_documento, etiqueta, orden_visual,
                nombre_archivo, ruta_relativa, extension, tamano_bytes,
                texto_extraido, es_principal
            ) VALUES (
                @OrdenanzaId, @TipoDocumento, @Etiqueta, @OrdenVisual,
                @NombreArchivo, @RutaRelativa, @Extension, @TamanoBytes,
                @TextoExtraido, @EsPrincipal
            );
            """,
            new
            {
                OrdenanzaId = ordenanzaId,
                doc.TipoDocumento,
                doc.Etiqueta,
                doc.OrdenVisual,
                doc.NombreArchivo,
                doc.RutaRelativa,
                doc.Extension,
                doc.TamanoBytes,
                doc.TextoExtraido,
                EsPrincipal = doc.EsPrincipal ? 1 : 0
            },
            tx);

        await RecomputeOrdenanzaDocumentsAggregateAsync(conn, tx, ordenanzaId);
        await tx.CommitAsync(ct);
        return await GetOrdenanzaByIdAsync(ordenanzaId, ct);
    }

    public async Task<(bool Deleted, string? RutaRelativa)> DeleteOrdenanzaDocumentoAsync(int ordenanzaId, int docId, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var ruta = await conn.QuerySingleOrDefaultAsync<string>(
            "SELECT ruta_relativa FROM ordenanza_documentos WHERE id = @DocId AND ordenanza_id = @OrdenanzaId;",
            new { DocId = docId, OrdenanzaId = ordenanzaId },
            tx);

        if (ruta is null) return (false, null);

        await conn.ExecuteAsync(
            "DELETE FROM ordenanza_documentos WHERE id = @DocId AND ordenanza_id = @OrdenanzaId;",
            new { DocId = docId, OrdenanzaId = ordenanzaId },
            tx);

        await RecomputeOrdenanzaDocumentsAggregateAsync(conn, tx, ordenanzaId);
        await tx.CommitAsync(ct);
        return (true, ruta);
    }

    public async Task<(bool Deleted, IReadOnlyList<string> RutasArchivos)> DeleteOrdenanzaAsync(int id, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var rutas = (await conn.QueryAsync<string>(
            "SELECT ruta_relativa FROM ordenanza_documentos WHERE ordenanza_id = @Id;",
            new { Id = id },
            tx)).ToList();

        int affected = await conn.ExecuteAsync("DELETE FROM ordenanzas WHERE id = @Id;", new { Id = id }, tx);
        await tx.CommitAsync(ct);
        return (affected > 0, rutas);
    }

    private static async Task RecomputeOrdenanzaDocumentsAggregateAsync(MySqlConnection conn, MySqlTransaction tx, int ordenanzaId)
    {
        var docs = (await conn.QueryAsync<DocumentoRow>(
            """
            SELECT
                id AS Id,
                ordenanza_id AS OrdenanzaId,
                tipo_documento AS TipoDocumento,
                etiqueta AS Etiqueta,
                orden_visual AS OrdenVisual,
                nombre_archivo AS NombreArchivo,
                ruta_relativa AS RutaRelativa,
                extension AS Extension,
                tamano_bytes AS TamanoBytes,
                texto_extraido AS TextoExtraido,
                es_principal AS EsPrincipal
            FROM ordenanza_documentos
            WHERE ordenanza_id = @OrdenanzaId
            ORDER BY orden_visual ASC, id ASC;
            """,
            new { OrdenanzaId = ordenanzaId },
            tx)).ToList();

        var principal = docs.FirstOrDefault(d => d.TipoDocumento == "TEXTO_DEFINITIVO")
            ?? docs.FirstOrDefault(d => d.TipoDocumento == "TABLA_ANTECEDENTES")
            ?? docs.FirstOrDefault();

        await conn.ExecuteAsync(
            "UPDATE ordenanza_documentos SET es_principal = CASE WHEN id = @PrincipalId THEN 1 ELSE 0 END WHERE ordenanza_id = @OrdenanzaId;",
            new { PrincipalId = principal?.Id ?? -1, OrdenanzaId = ordenanzaId },
            tx);

        var inputs = docs.Select(d => new NewOrdenanzaDocumentoInput(
            d.TipoDocumento,
            d.Etiqueta,
            d.OrdenVisual,
            d.NombreArchivo,
            d.RutaRelativa,
            d.Extension,
            d.TamanoBytes,
            d.TextoExtraido,
            principal?.Id == d.Id)).ToList();

        var (textoCompleto, antecedentesTexto, cantidadAnexos) = ComputeDocumentAggregates(inputs);

        await conn.ExecuteAsync(
            """
            UPDATE ordenanzas
            SET texto_completo = @TextoCompleto,
                antecedentes_texto = @AntecedentesTexto,
                cantidad_anexos = @CantidadAnexos
            WHERE id = @OrdenanzaId;
            """,
            new
            {
                OrdenanzaId = ordenanzaId,
                TextoCompleto = NullIfEmpty(textoCompleto),
                AntecedentesTexto = NullIfEmpty(antecedentesTexto),
                CantidadAnexos = cantidadAnexos
            },
            tx);
    }

    private static (string TextoCompleto, string AntecedentesTexto, int CantidadAnexos) ComputeDocumentAggregates(
        IReadOnlyList<NewOrdenanzaDocumentoInput> docs)
    {
        var textoPrincipal = string.Join("\n\n", docs
            .Where(d => d.TipoDocumento == "TEXTO_DEFINITIVO" && !string.IsNullOrWhiteSpace(d.TextoExtraido))
            .Select(d => d.TextoExtraido));
        var anexosTexto = string.Join("\n\n", docs
            .Where(d => d.TipoDocumento == "ANEXO" && !string.IsNullOrWhiteSpace(d.TextoExtraido))
            .Select(d => d.TextoExtraido));
        var antecedentesTexto = string.Join("\n\n", docs
            .Where(d => d.TipoDocumento == "TABLA_ANTECEDENTES" && !string.IsNullOrWhiteSpace(d.TextoExtraido))
            .Select(d => d.TextoExtraido));
        var textoCompleto = string.Join("\n\n", new[] { textoPrincipal, anexosTexto }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var cantidadAnexos = docs.Count(d => d.TipoDocumento == "ANEXO");
        return (textoCompleto, antecedentesTexto, cantidadAnexos);
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AutoridadDto MapAutoridad(AutoridadRow r) => new(
        r.Id,
        r.Cargo,
        r.NombreCompleto,
        r.Area,
        r.FotoUrl,
        r.Orden,
        r.Activo,
        r.Pendiente);

    public async Task<(int Ramas, int Ordenanzas, int Documentos)> ReindexAsync(CancellationToken ct = default)
    {
        var dataset = indexer.ScanWorkspace();

        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var ramaDbIds = new Dictionary<int, int>();

        foreach (var rama in dataset.Ramas)
        {
            await conn.ExecuteAsync(
                """
                INSERT INTO ramas (numero_romano, orden, nombre, carpeta_origen, descripcion)
                VALUES (@NumeroRomano, @Orden, @Nombre, @CarpetaOrigen, @Descripcion)
                ON DUPLICATE KEY UPDATE
                    orden = VALUES(orden),
                    nombre = VALUES(nombre),
                    carpeta_origen = VALUES(carpeta_origen),
                    descripcion = VALUES(descripcion);
                """,
                rama,
                tx);

            int dbRamaId = await conn.ExecuteScalarAsync<int>(
                "SELECT id FROM ramas WHERE numero_romano = @NumeroRomano;",
                new { rama.NumeroRomano },
                tx);
            ramaDbIds[rama.Id] = dbRamaId;
        }

        foreach (var ord in dataset.Ordenanzas)
        {
            int dbRamaId = ramaDbIds[ord.RamaId];
            await conn.ExecuteAsync(
                """
                INSERT INTO ordenanzas (
                    rama_id, numero, codigo_digesto, numero_anterior, anio, tipo_norma,
                    titulo, tema_general, estado, fecha_sancion, observaciones, carpeta_relativa,
                    texto_completo, antecedentes_texto, anios_antecedentes, normas_antecedentes, cantidad_anexos
                ) VALUES (
                    @DbRamaId, @Numero, @CodigoDigesto, @NumeroAnterior, @Anio, @TipoNorma,
                    @Titulo, @TemaGeneral, @Estado, @FechaSancion, @Observaciones, @CarpetaRelativa,
                    @TextoCompleto, @AntecedentesTexto, @AniosAntecedentes, @NormasAntecedentes, @CantidadAnexos
                )
                ON DUPLICATE KEY UPDATE
                    codigo_digesto = VALUES(codigo_digesto),
                    numero_anterior = VALUES(numero_anterior),
                    anio = VALUES(anio),
                    tipo_norma = VALUES(tipo_norma),
                    titulo = VALUES(titulo),
                    tema_general = VALUES(tema_general),
                    fecha_sancion = COALESCE(NULLIF(VALUES(fecha_sancion), ''), fecha_sancion),
                    observaciones = COALESCE(NULLIF(VALUES(observaciones), ''), observaciones),
                    carpeta_relativa = VALUES(carpeta_relativa),
                    texto_completo = VALUES(texto_completo),
                    antecedentes_texto = VALUES(antecedentes_texto),
                    anios_antecedentes = VALUES(anios_antecedentes),
                    normas_antecedentes = VALUES(normas_antecedentes),
                    cantidad_anexos = VALUES(cantidad_anexos);
                """,
                new
                {
                    DbRamaId = dbRamaId,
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
                    ord.CarpetaRelativa,
                    ord.TextoCompleto,
                    ord.AntecedentesTexto,
                    ord.AniosAntecedentes,
                    ord.NormasAntecedentes,
                    ord.CantidadAnexos
                },
                tx);

            int dbOrdId = await conn.ExecuteScalarAsync<int>(
                "SELECT id FROM ordenanzas WHERE rama_id = @DbRamaId AND numero = @Numero;",
                new { DbRamaId = dbRamaId, ord.Numero },
                tx);

            await conn.ExecuteAsync(
                "DELETE FROM ordenanza_documentos WHERE ordenanza_id = @OrdenanzaId;",
                new { OrdenanzaId = dbOrdId },
                tx);

            foreach (var doc in ord.Documentos)
            {
                await conn.ExecuteAsync(
                    """
                    INSERT INTO ordenanza_documentos (
                        ordenanza_id, tipo_documento, etiqueta, orden_visual,
                        nombre_archivo, ruta_relativa, extension, tamano_bytes,
                        texto_extraido, es_principal
                    ) VALUES (
                        @OrdenanzaId, @TipoDocumento, @Etiqueta, @OrdenVisual,
                        @NombreArchivo, @RutaRelativa, @Extension, @TamanoBytes,
                        @TextoExtraido, @EsPrincipal
                    );
                    """,
                    new
                    {
                        OrdenanzaId = dbOrdId,
                        doc.TipoDocumento,
                        doc.Etiqueta,
                        doc.OrdenVisual,
                        doc.NombreArchivo,
                        doc.RutaRelativa,
                        doc.Extension,
                        doc.TamanoBytes,
                        doc.TextoExtraido,
                        doc.EsPrincipal
                    },
                    tx);
            }
        }

        await tx.CommitAsync(ct);
        logger.LogInformation("Reindexación en MariaDB completada: {Ramas} ramas, {Ordenanzas} ordenanzas, {Documentos} documentos.",
            dataset.Ramas.Count, dataset.Ordenanzas.Count, dataset.Documentos.Count);

        return (dataset.Ramas.Count, dataset.Ordenanzas.Count, dataset.Documentos.Count);
    }

    private sealed class SearchRow
    {
        public int Id { get; set; }
        public int RamaId { get; set; }
        public string RamaRomano { get; set; } = "";
        public string RamaNombre { get; set; } = "";
        public int Numero { get; set; }
        public string CodigoDigesto { get; set; } = "";
        public string? NumeroAnterior { get; set; }
        public int? Anio { get; set; }
        public string? FechaSancion { get; set; }
        public string? AniosAntecedentes { get; set; }
        public string? NormasAntecedentes { get; set; }
        public string TipoNorma { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string? TemaGeneral { get; set; }
        public string Estado { get; set; } = "";
        public int CantidadAnexos { get; set; }
        public int CantidadDocumentos { get; set; }
        public bool TienePdf { get; set; }
        public bool TieneWord { get; set; }
        public string? Observaciones { get; set; }
        public string? TextoCompleto { get; set; }
        public string? AntecedentesTexto { get; set; }
    }

    private sealed class DetalleRow
    {
        public int Id { get; set; }
        public int RamaId { get; set; }
        public string RamaRomano { get; set; } = "";
        public string RamaNombre { get; set; } = "";
        public int Numero { get; set; }
        public string CodigoDigesto { get; set; } = "";
        public string? NumeroAnterior { get; set; }
        public int? Anio { get; set; }
        public string TipoNorma { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string? TemaGeneral { get; set; }
        public string Estado { get; set; } = "";
        public string? FechaSancion { get; set; }
        public string? Observaciones { get; set; }
        public string? TipoBoletin { get; set; }
        public string? NumeroBoletin { get; set; }
        public string? FechaPublicacion { get; set; }
        public string? PaginaBoletin { get; set; }
        public string? TipoPromulgacion { get; set; }
        public string? DecretoPromulgatorio { get; set; }
        public string? FechaPromulgacion { get; set; }
        public string CarpetaRelativa { get; set; } = "";
        public string? TextoCompleto { get; set; }
        public string? AntecedentesTexto { get; set; }
        public string? AniosAntecedentes { get; set; }
        public string? NormasAntecedentes { get; set; }
        public int CantidadAnexos { get; set; }
    }

    private static DocumentoDto MapDocumento(DocumentoRow r) => new(
        r.Id,
        r.OrdenanzaId,
        r.TipoDocumento,
        r.Etiqueta,
        r.OrdenVisual,
        r.NombreArchivo,
        r.RutaRelativa,
        r.Extension,
        r.TamanoBytes,
        r.TextoExtraido,
        r.EsPrincipal);

    private static PaginaInstitucionalDto MapPagina(PaginaRow r) => new(
        r.Id,
        r.Slug,
        r.Titulo,
        r.Resumen,
        r.ContenidoHtml,
        r.Pendiente,
        r.Orden);

    private sealed class ResumenCountsRow
    {
        public int TotalOrdenanzas { get; set; }
        public int TotalDocumentos { get; set; }
        public int TotalConAnexos { get; set; }
    }

    private sealed class RamaRow
    {
        public int Id { get; set; }
        public string NumeroRomano { get; set; } = "";
        public int Orden { get; set; }
        public string Nombre { get; set; } = "";
        public string CarpetaOrigen { get; set; } = "";
        public string? Descripcion { get; set; }
        public int CantidadOrdenanzas { get; set; }
    }

    private sealed class DocumentoRow
    {
        public int Id { get; set; }
        public int OrdenanzaId { get; set; }
        public string TipoDocumento { get; set; } = "";
        public string Etiqueta { get; set; } = "";
        public int OrdenVisual { get; set; }
        public string NombreArchivo { get; set; } = "";
        public string RutaRelativa { get; set; } = "";
        public string Extension { get; set; } = "";
        public long TamanoBytes { get; set; }
        public string? TextoExtraido { get; set; }
        public bool EsPrincipal { get; set; }
    }

    private sealed class AutoridadRow
    {
        public int Id { get; set; }
        public string Cargo { get; set; } = "";
        public string? NombreCompleto { get; set; }
        public string? Area { get; set; }
        public string? FotoUrl { get; set; }
        public int Orden { get; set; }
        public bool Activo { get; set; }
        public bool Pendiente { get; set; }
    }

    private sealed class PaginaRow
    {
        public int Id { get; set; }
        public string Slug { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string? Resumen { get; set; }
        public string? ContenidoHtml { get; set; }
        public bool Pendiente { get; set; }
        public int Orden { get; set; }
    }

    private sealed class DocumentoInstitucionalRow
    {
        public int Id { get; set; }
        public string Categoria { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string? Descripcion { get; set; }
        public string? RutaArchivo { get; set; }
        public bool Pendiente { get; set; }
        public int Orden { get; set; }
    }
}
