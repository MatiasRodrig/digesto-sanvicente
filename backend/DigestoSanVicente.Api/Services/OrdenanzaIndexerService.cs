using System.Text.RegularExpressions;
using DigestoSanVicente.Api.Models;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Api.Services;

public sealed partial class OrdenanzaIndexerService(
    IOptions<DigestoOptions> options,
    DocumentTextExtractor extractor,
    ILogger<OrdenanzaIndexerService> logger)
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".doc"
    };

    public string ResolveRootPath()
    {
        var configured = options.Value.RootPath;
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (Path.IsPathRooted(configured))
            {
                candidates.Add(configured);
            }
            else
            {
                candidates.Add(Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), configured)));
                candidates.Add(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configured)));
            }
        }

        // Walk up from current directory and base directory looking for "I. ADMINISTRATIVO"
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            for (int depth = 0; depth < 6 && dir is not null; depth++)
            {
                candidates.Add(dir.FullName);
                dir = dir.Parent;
            }
        }

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "I. ADMINISTRATIVO")))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return Path.GetFullPath(candidates.FirstOrDefault() ?? Directory.GetCurrentDirectory());
    }

    public IndexedDataset ScanWorkspace()
    {
        var rootPath = ResolveRootPath();
        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException($"No se encontró la carpeta raíz del Digesto: {rootPath}");
        }

        var ramas = new List<IndexedRama>();
        var ordenanzas = new List<IndexedOrdenanza>();
        var documentos = new List<IndexedDocumento>();

        int nextRamaId = 1;
        int nextOrdenanzaId = 1;
        int nextDocId = 1;

        var ramaDirs = Directory.GetDirectories(rootPath)
            .Select(d => new DirectoryInfo(d))
            .Select(di => (Info: di, Match: RamaFolderRegex().Match(di.Name)))
            .Where(x => x.Match.Success)
            .OrderBy(x => RomanToInt(x.Match.Groups[1].Value))
            .ToList();

        foreach (var (ramaDir, match) in ramaDirs)
        {
            var romano = match.Groups[1].Value.ToUpperInvariant();
            var orden = RomanToInt(romano);
            var nombreCarpeta = ramaDir.Name;

            var rama = new IndexedRama
            {
                Id = nextRamaId++,
                NumeroRomano = romano,
                Orden = orden,
                Nombre = nombreCarpeta,
                CarpetaOrigen = nombreCarpeta,
                Descripcion = $"Normativa municipal consolidada correspondiente a {nombreCarpeta}."
            };
            ramas.Add(rama);

            // Handle extra nesting like I. ADMINISTRATIVO\I. ADMINISTRATIVO\ORDENANZA I - N° 1
            var scanDir = ramaDir;
            var childDirs = scanDir.GetDirectories();
            if (childDirs.Length == 1 && childDirs[0].Name.Equals(ramaDir.Name, StringComparison.OrdinalIgnoreCase))
            {
                scanDir = childDirs[0];
            }

            var ordDirs = scanDir.GetDirectories()
                .Select(di => (Info: di, Numero: ParseOrdenanzaNumber(di.Name)))
                .Where(x => x.Numero > 0)
                .OrderBy(x => x.Numero)
                .ToList();

            foreach (var (ordDir, numero) in ordDirs)
            {
                var ord = BuildOrdenanza(
                    nextOrdenanzaId++,
                    rama,
                    numero,
                    ordDir,
                    rootPath,
                    ref nextDocId);

                ordenanzas.Add(ord);
                documentos.AddRange(ord.Documentos);
            }
        }

        logger.LogInformation(
            "Indexación completada desde {RootPath}: {Ramas} ramas, {Ordenanzas} ordenanzas, {Documentos} documentos.",
            rootPath, ramas.Count, ordenanzas.Count, documentos.Count);

        return new IndexedDataset(ramas, ordenanzas, documentos);
    }

    private IndexedOrdenanza BuildOrdenanza(
        int ordenanzaId,
        IndexedRama rama,
        int numero,
        DirectoryInfo ordDir,
        string rootPath,
        ref int nextDocId)
    {
        var allFiles = ordDir.GetFiles("*", SearchOption.AllDirectories)
            .Where(f => !IsJunkFile(f))
            .ToList();

        var classified = allFiles
            .Select(f => ClassifyFile(f, rootPath))
            .ToList();

        // Deduplicate PDF vs DOCX/DOC twins mapped to the exact same slot (prefer PDF, then DOCX, then DOC)
        var dedupedDocs = classified
            .GroupBy(c => (c.TipoDocumento, c.EtiquetaKey), (key, group) =>
                group.OrderBy(g => ExtensionPriority(g.Extension))
                     .ThenBy(g => g.NombreArchivo.Length)
                     .First())
            .OrderBy(d => d.OrdenVisual)
            .ThenBy(d => d.NombreArchivo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var docEntities = new List<IndexedDocumento>(dedupedDocs.Count);
        foreach (var item in dedupedDocs)
        {
            var extracted = extractor.ExtractCleanText(item.FullPath);
            docEntities.Add(new IndexedDocumento
            {
                Id = nextDocId++,
                OrdenanzaId = ordenanzaId,
                TipoDocumento = item.TipoDocumento,
                Etiqueta = item.Etiqueta,
                OrdenVisual = item.OrdenVisual,
                NombreArchivo = item.NombreArchivo,
                RutaRelativa = item.RutaRelativa,
                Extension = item.Extension,
                TamanoBytes = item.TamanoBytes,
                TextoExtraido = extracted,
                EsPrincipal = false
            });
        }

        var principal = docEntities.FirstOrDefault(d => d.TipoDocumento == "TEXTO_DEFINITIVO")
            ?? docEntities.FirstOrDefault(d => d.TipoDocumento == "TABLA_ANTECEDENTES")
            ?? docEntities.FirstOrDefault();

        if (principal is not null)
        {
            principal.EsPrincipal = true;
        }

        var textoDefDoc = docEntities.FirstOrDefault(d => d.TipoDocumento == "TEXTO_DEFINITIVO");
        var tablaAntDoc = docEntities.FirstOrDefault(d => d.TipoDocumento == "TABLA_ANTECEDENTES");
        var anexosDocs = docEntities.Where(d => d.TipoDocumento == "ANEXO").ToList();

        var textoPrincipal = textoDefDoc?.TextoExtraido ?? string.Empty;
        var antecedentesTexto = tablaAntDoc?.TextoExtraido ?? string.Empty;
        var anexosTexto = string.Join("\n\n", anexosDocs.Select(a => a.TextoExtraido).Where(t => !string.IsNullOrWhiteSpace(t)));

        var textoCompleto = string.Join(
            "\n\n",
            new[] { textoPrincipal, anexosTexto }.Where(t => !string.IsNullOrWhiteSpace(t)));

        var codigoDigesto = $"ORDENANZA {rama.NumeroRomano} - N° {numero}";
        var numeroAnterior = ExtractNumeroAnterior(textoPrincipal, antecedentesTexto, ordDir.Name, docEntities);
        var anio = ExtractYear(numeroAnterior, ordDir.Name, docEntities, textoPrincipal);
        var fechaSancion = ExtractFechaSancion(docEntities);
        var (aniosAntecedentes, normasAntecedentes) = ExtractAntecedentesYearsAndNorms(numeroAnterior, anio, antecedentesTexto);
        var (titulo, temaGeneral) = ExtractTitleAndTopic(ordDir.Name, textoPrincipal, antecedentesTexto, docEntities, codigoDigesto);
        var tipoNorma = ClassifyTipoNorma(titulo, temaGeneral, rama.NumeroRomano);
        var observaciones = ExtractObservaciones(antecedentesTexto);

        var carpetaRelativa = Path.GetRelativePath(rootPath, ordDir.FullName).Replace('\\', '/');

        return new IndexedOrdenanza
        {
            Id = ordenanzaId,
            RamaId = rama.Id,
            RamaRomano = rama.NumeroRomano,
            RamaNombre = rama.Nombre,
            Numero = numero,
            CodigoDigesto = codigoDigesto,
            NumeroAnterior = numeroAnterior,
            Anio = anio,
            TipoNorma = tipoNorma,
            Titulo = titulo,
            TemaGeneral = temaGeneral,
            Estado = "Vigente",
            FechaSancion = fechaSancion,
            Observaciones = observaciones,
            CarpetaRelativa = carpetaRelativa,
            TextoCompleto = textoCompleto,
            AntecedentesTexto = antecedentesTexto,
            AniosAntecedentes = aniosAntecedentes,
            NormasAntecedentes = normasAntecedentes,
            CantidadAnexos = anexosDocs.Count,
            Documentos = docEntities
        };
    }

    public static bool IsJunkFile(FileInfo file)
    {
        var name = file.Name;
        var ext = file.Extension;

        if (!SupportedExtensions.Contains(ext))
        {
            return true;
        }
        if (name.StartsWith("~$", StringComparison.Ordinal) || name.StartsWith("~WRL", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (name.Contains("ESTE NO", StringComparison.OrdinalIgnoreCase) || name.Contains("ESTO NO", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Skip "- copia" duplicate when non-copia sibling exists
        var baseName = Path.GetFileNameWithoutExtension(name);
        if (CopiaSuffixRegex().IsMatch(baseName))
        {
            var originalName = CopiaSuffixRegex().Replace(baseName, string.Empty).Trim() + ext;
            if (file.Directory is not null && File.Exists(Path.Combine(file.Directory.FullName, originalName)))
            {
                return true;
            }
        }

        return false;
    }

    private sealed record ClassifiedFile(
        string FullPath,
        string NombreArchivo,
        string RutaRelativa,
        string Extension,
        long TamanoBytes,
        string TipoDocumento,
        string Etiqueta,
        string EtiquetaKey,
        int OrdenVisual
    );

    private static ClassifiedFile ClassifyFile(FileInfo file, string rootPath)
    {
        var upper = Path.GetFileNameWithoutExtension(file.Name).ToUpperInvariant();
        var ext = file.Extension.ToLowerInvariant().TrimStart('.');
        var rel = Path.GetRelativePath(rootPath, file.FullName).Replace('\\', '/');

        string tipo;
        string etiqueta;
        string etiquetaKey;
        int ordenVisual;

        if (upper.Contains("TABLA") && upper.Contains("ANEXO"))
        {
            tipo = "TABLA_ANEXOS";
            etiqueta = "Tabla de Anexos";
            etiquetaKey = "TABLA_ANEXOS";
            ordenVisual = 20;
        }
        else if (upper.Contains("TABLA"))
        {
            tipo = "TABLA_ANTECEDENTES";
            etiqueta = "Tabla de Antecedentes";
            etiquetaKey = "TABLA_ANTECEDENTES";
            ordenVisual = 10;
        }
        else if (upper.Contains("ANEXO"))
        {
            tipo = "ANEXO";
            var isAnterior = upper.Contains("ANTERIOR");
            var romanMatch = AnexoRomanRegex().Match(upper);

            if (upper.Contains("UNICO") || upper.Contains("ÚNICO") || !romanMatch.Success)
            {
                etiqueta = isAnterior ? "Anexo Único (Versión Anterior)" : "Anexo Único";
                etiquetaKey = isAnterior ? "ANEXO_UNICO_ANTERIOR" : "ANEXO_UNICO";
                ordenVisual = isAnterior ? 31 : 30;
            }
            else
            {
                var roman = romanMatch.Groups[1].Value;
                var num = RomanToInt(roman);
                etiqueta = $"Anexo {roman}";
                etiquetaKey = $"ANEXO_{num}";
                ordenVisual = 30 + num;
            }
        }
        else
        {
            tipo = "TEXTO_DEFINITIVO";
            etiqueta = "Texto Definitivo";
            etiquetaKey = "TEXTO_DEFINITIVO";
            ordenVisual = 0;
        }

        return new ClassifiedFile(
            file.FullName,
            file.Name,
            rel,
            ext,
            file.Length,
            tipo,
            etiqueta,
            etiquetaKey,
            ordenVisual);
    }

    private static int ExtensionPriority(string ext) => ext.ToLowerInvariant() switch
    {
        "pdf" => 0,
        "docx" => 1,
        "doc" => 2,
        _ => 9
    };

    public static int ParseOrdenanzaNumber(string folderName)
    {
        var m = OrdenanzaNumberRegex().Match(folderName);
        if (m.Success && int.TryParse(m.Groups[1].Value, out int num))
        {
            return num;
        }

        var fallback = TrailingNumberRegex().Match(folderName);
        return fallback.Success && int.TryParse(fallback.Groups[1].Value, out int n2) ? n2 : 0;
    }

    public static string? ExtractNumeroAnterior(
        string textoPrincipal,
        string antecedentesTexto,
        string folderName,
        IReadOnlyList<IndexedDocumento> docs)
    {
        foreach (var source in new[] { textoPrincipal, antecedentesTexto })
        {
            if (string.IsNullOrWhiteSpace(source)) continue;
            var m = AntesOrdenanzaTextRegex().Match(source);
            if (m.Success)
            {
                var num = m.Groups[1].Value.Trim();
                var year = m.Groups[2].Value.Trim();
                return $"{num}/{year}";
            }
        }

        var folderMatch = AntesFolderRegex().Match(folderName);
        if (folderMatch.Success)
        {
            return $"{folderMatch.Groups[1].Value}/{folderMatch.Groups[2].Value}";
        }

        foreach (var doc in docs)
        {
            var fm = OrdDashYearFileRegex().Match(doc.NombreArchivo);
            if (fm.Success)
            {
                return $"{fm.Groups[1].Value}/{fm.Groups[2].Value}";
            }

            var f2 = OrdSimpleFileRegex().Match(doc.NombreArchivo);
            if (f2.Success)
            {
                var ym = Year4Regex().Match(doc.NombreArchivo);
                return ym.Success ? $"{f2.Groups[1].Value}/{ym.Value}" : f2.Groups[1].Value;
            }
        }

        return null;
    }

    public static int? ExtractYear(
        string? numeroAnterior,
        string folderName,
        IReadOnlyList<IndexedDocumento> docs,
        string textoPrincipal)
    {
        if (!string.IsNullOrWhiteSpace(numeroAnterior))
        {
            var slashIdx = numeroAnterior.IndexOf('/');
            if (slashIdx > 0 && int.TryParse(numeroAnterior[(slashIdx + 1)..], out int y))
            {
                var normalized = NormalizeYear(y);
                if (normalized is >= 1960 and <= 2026) return normalized;
            }
        }

        foreach (var doc in docs)
        {
            var ym = Year4Regex().Match(doc.NombreArchivo);
            if (ym.Success && int.TryParse(ym.Value, out int y4) && y4 is >= 1960 and <= 2026)
            {
                return y4;
            }
        }

        var folderYm = Year4Regex().Match(folderName);
        if (folderYm.Success && int.TryParse(folderYm.Value, out int fy) && fy is >= 1960 and <= 2026)
        {
            return fy;
        }

        if (!string.IsNullOrWhiteSpace(textoPrincipal))
        {
            var tm = AntesOrdenanzaTextRegex().Match(textoPrincipal);
            if (tm.Success && int.TryParse(tm.Groups[2].Value, out int ty))
            {
                var normalized = NormalizeYear(ty);
                if (normalized is >= 1960 and <= 2026) return normalized;
            }
        }

        return null;
    }

    private static string? ExtractFechaSancion(IReadOnlyList<IndexedDocumento> docs)
    {
        foreach (var doc in docs.Where(d => d.TipoDocumento == "TEXTO_DEFINITIVO"))
        {
            var m = FileDateRegex().Match(doc.NombreArchivo);
            if (m.Success)
            {
                return $"{m.Groups[1].Value.PadLeft(2, '0')}/{m.Groups[2].Value.PadLeft(2, '0')}/{m.Groups[3].Value}";
            }
        }
        return null;
    }

    private static (string? AniosAntecedentes, string? NormasAntecedentes) ExtractAntecedentesYearsAndNorms(
        string? numeroAnterior,
        int? anioBase,
        string antecedentesTexto)
    {
        var years = new SortedSet<int>();
        var norms = new List<string>();
        var seenNorms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (anioBase.HasValue)
        {
            years.Add(anioBase.Value);
        }

        if (!string.IsNullOrWhiteSpace(numeroAnterior))
        {
            var label = anioBase.HasValue ? $"Ord. {numeroAnterior} ({anioBase.Value})" : $"Ord. {numeroAnterior}";
            if (seenNorms.Add(numeroAnterior))
            {
                norms.Add(label);
            }
        }

        if (!string.IsNullOrWhiteSpace(antecedentesTexto))
        {
            // Scan only before "Observaciones:" for cleaner source table matches, or full text if Observaciones is before the table
            foreach (Match m in OrdRefInAntecedentesRegex().Matches(antecedentesTexto))
            {
                var numStr = m.Groups[1].Value.Trim();
                var yearStr = m.Groups[2].Value.Trim();

                // Skip 3-digit year typos such as 65/217
                if (yearStr.Length is not (2 or 4)) continue;

                if (!int.TryParse(yearStr, out int rawYear)) continue;
                int fullYear = NormalizeYear(rawYear);
                if (fullYear is < 1960 or > 2026) continue;

                years.Add(fullYear);
                var codeKey = $"{numStr}/{yearStr}";
                if (seenNorms.Add(codeKey))
                {
                    norms.Add($"Ord. {codeKey} ({fullYear})");
                }
            }
        }

        string? aniosStr = years.Count > 0 ? string.Join(", ", years) : null;
        string? normasStr = norms.Count > 0
            ? TruncateAtWord(string.Join(", ", norms.Take(35)), 900)
            : null;

        return (aniosStr, normasStr);
    }

    private static int NormalizeYear(int y)
    {
        if (y >= 1900) return y;
        return y >= 50 ? 1900 + y : 2000 + y;
    }

    private static (string Titulo, string TemaGeneral) ExtractTitleAndTopic(
        string folderName,
        string textoPrincipal,
        string antecedentesTexto,
        IReadOnlyList<IndexedDocumento> docs,
        string codigoDigesto)
    {
        string? folderHint = ExtractDescriptiveHintFromFolderOrFiles(folderName, docs);
        string? headerTitle = ExtractHeaderBlockTitle(textoPrincipal);
        string? articleOne = ExtractFirstArticleSummary(textoPrincipal);

        // Special handling when a provincial/annex decree text was placed as Texto Definitivo (e.g. ORDENANZA XIII - N° 2)
        if (!string.IsNullOrWhiteSpace(headerTitle) &&
            (headerTitle.StartsWith("Anexo Único", StringComparison.OrdinalIgnoreCase) ||
             headerTitle.Contains("POSADAS", StringComparison.OrdinalIgnoreCase)))
        {
            var vistoTitle = ExtractVistoTitle(textoPrincipal);
            if (!string.IsNullOrWhiteSpace(vistoTitle))
            {
                headerTitle = vistoTitle;
            }
        }

        string titulo = !string.IsNullOrWhiteSpace(headerTitle)
            ? CleanTitleCasing(headerTitle)
            : !string.IsNullOrWhiteSpace(folderHint)
                ? folderHint
                : !string.IsNullOrWhiteSpace(articleOne)
                    ? TruncateAtWord(articleOne, 160)
                    : codigoDigesto;

        if (titulo.Length > 240)
        {
            titulo = TruncateAtWord(titulo, 240);
        }

        string temaGeneral;
        if (!string.IsNullOrWhiteSpace(articleOne))
        {
            temaGeneral = TruncateAtWord(articleOne, 360);
        }
        else if (!string.IsNullOrWhiteSpace(headerTitle))
        {
            temaGeneral = CleanTitleCasing(headerTitle);
        }
        else if (!string.IsNullOrWhiteSpace(antecedentesTexto))
        {
            temaGeneral = TruncateAtWord(ExtractFirstMeaningfulLine(antecedentesTexto) ?? titulo, 300);
        }
        else
        {
            temaGeneral = titulo;
        }

        return (titulo, temaGeneral);
    }

    private static string? ExtractDescriptiveHintFromFolderOrFiles(string folderName, IReadOnlyList<IndexedDocumento> docs)
    {
        var folderHintMatch = FolderHintRegex().Match(folderName);
        if (folderHintMatch.Success)
        {
            var hint = folderHintMatch.Groups[1].Value.Trim();
            if (hint.Length >= 4)
            {
                return NormalizeTitleCase(hint);
            }
        }

        foreach (var doc in docs.Where(d => d.TipoDocumento == "TEXTO_DEFINITIVO"))
        {
            var nameNoExt = Path.GetFileNameWithoutExtension(doc.NombreArchivo);
            var m = DocTitleHintRegex().Match(nameNoExt);
            if (m.Success)
            {
                var h = m.Groups[1].Value.Replace(" - DEM", "", StringComparison.OrdinalIgnoreCase).Trim(' ', '-', '_');
                if (h.Length >= 6)
                {
                    return h;
                }
            }

            if (nameNoExt.Contains("CESION", StringComparison.OrdinalIgnoreCase))
            {
                return "Cesión de Bienes e Inmuebles Municipales";
            }
            if (nameNoExt.Contains("DONACION", StringComparison.OrdinalIgnoreCase))
            {
                return "Donaciones de Bienes e Inmuebles Municipales";
            }
        }

        return null;
    }

    private static string? ExtractHeaderBlockTitle(string textoPrincipal)
    {
        if (string.IsNullOrWhiteSpace(textoPrincipal))
        {
            return null;
        }

        var lines = textoPrincipal.Split('\n')
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Take(25)
            .ToList();

        // Advance past top ORDENANZA / (Antes ...) lines ONLY before body starts
        int startIdx = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            var u = lines[i].ToUpperInvariant();
            if (u.StartsWith("ARTÍCULO") || u.StartsWith("ARTICULO") || u.StartsWith("ART.") || u.StartsWith("VISTO:"))
            {
                break;
            }
            if (u.StartsWith("ORDENANZA") || u.StartsWith("ORENANZA") || u.StartsWith("(ANTES") || u.StartsWith("ANTES "))
            {
                startIdx = i + 1;
            }
        }

        var titleLines = new List<string>();
        bool hasStructuralHeader = false;

        for (int i = startIdx; i < lines.Count; i++)
        {
            var line = lines[i];
            var u = line.ToUpperInvariant();

            if (u.StartsWith("ARTÍCULO") || u.StartsWith("ARTICULO") || u.StartsWith("ART.") || u.StartsWith("VISTO:"))
            {
                break;
            }

            // Inline "CAPÍTULO I: TRANSPORTE..." or "CAPÍTULO I DECLARACIÓN..."
            var inlineCap = InlineChapterHeadingRegex().Match(line);
            if (inlineCap.Success)
            {
                var remainder = inlineCap.Groups[1].Value.Trim(' ', '.', ':', '—', '-');
                if (remainder.Length >= 4)
                {
                    titleLines.Add(remainder);
                    break;
                }
            }

            // Skip standalone structural divider lines ("TÍTULO I", "CAPÍTULO I", "PARTE GENERAL", "SECCIÓN I")
            if (StructuralDividerRegex().IsMatch(line))
            {
                if (titleLines.Count > 0)
                {
                    // We already captured the main title before this CAPÍTULO/SECCIÓN
                    break;
                }
                hasStructuralHeader = true;
                continue;
            }

            if (line.Length >= 4 && line.Length <= 180)
            {
                titleLines.Add(line.TrimEnd('.'));
                if (titleLines.Count >= 4)
                {
                    break;
                }

                // If next line looks like a separate section or article, stop cleanly
                if (i + 1 < lines.Count)
                {
                    var nextU = lines[i + 1].ToUpperInvariant();
                    if (nextU.StartsWith("ARTÍCULO") || nextU.StartsWith("ARTICULO") || nextU.StartsWith("ART.")
                        || StructuralDividerRegex().IsMatch(lines[i + 1]))
                    {
                        break;
                    }
                    // Stop if we didn't have a multi-line uppercase wrap
                    if (!hasStructuralHeader && !IsMostlyUppercase(line))
                    {
                        break;
                    }
                }
            }
        }

        if (titleLines.Count == 0)
        {
            return null;
        }

        var combined = MultiSpaceRegex().Replace(string.Join(" ", titleLines), " ").Trim();
        return combined.Length >= 5 ? combined : null;
    }

    private static string? ExtractVistoTitle(string textoPrincipal)
    {
        var m = VistoRegex().Match(textoPrincipal);
        if (!m.Success) return null;

        var raw = MultiSpaceRegex().Replace(m.Groups[1].Value.Replace('\n', ' '), " ").Trim(' ', ';', '.', ',');
        return raw.Length >= 10 ? TruncateAtWord(raw, 160) : null;
    }

    private static bool IsMostlyUppercase(string s)
    {
        int upper = s.Count(char.IsUpper);
        int letters = s.Count(char.IsLetter);
        return letters > 0 && (double)upper / letters > 0.75;
    }

    private static string? ExtractFirstArticleSummary(string textoPrincipal)
    {
        if (string.IsNullOrWhiteSpace(textoPrincipal))
        {
            return null;
        }

        var m = ArticleOneRegex().Match(textoPrincipal);
        if (!m.Success)
        {
            return null;
        }

        var afterArt1 = textoPrincipal[(m.Index + m.Length)..].Trim();
        var nextArt = NextArticleRegex().Match(afterArt1);
        if (nextArt.Success && nextArt.Index > 10)
        {
            afterArt1 = afterArt1[..nextArt.Index];
        }

        var singleLine = MultiSpaceRegex().Replace(afterArt1.Replace('\n', ' '), " ").Trim();
        return singleLine.Length >= 10 ? singleLine : null;
    }

    private static string? ExtractFirstMeaningfulLine(string text)
    {
        foreach (var line in text.Split('\n').Select(l => l.Trim()))
        {
            var u = line.ToUpperInvariant();
            if (line.Length < 10) continue;
            if (u.StartsWith("TABLA DE") || u.StartsWith("ORDENANZA") || u.StartsWith("(ANTES")) continue;
            return line;
        }
        return null;
    }

    private static string? ExtractObservaciones(string antecedentesTexto)
    {
        if (string.IsNullOrWhiteSpace(antecedentesTexto))
        {
            return null;
        }

        var idx = antecedentesTexto.IndexOf("Observaciones:", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return null;
        }

        var obs = antecedentesTexto[(idx + "Observaciones:".Length)..].Trim();
        obs = MultiSpaceRegex().Replace(obs.Replace('\n', ' '), " ").Trim();
        return string.IsNullOrWhiteSpace(obs) ? null : TruncateAtWord(obs, 550);
    }

    private static string ClassifyTipoNorma(string titulo, string? temaGeneral, string ramaRomano)
    {
        var combined = $"{titulo} {temaGeneral}".ToLowerInvariant();

        if (combined.Contains("código") || combined.Contains("codigo"))
        {
            return "Código Municipal";
        }
        if (combined.Contains("manual de organización") || combined.Contains("reglamento"))
        {
            return "Reglamento / Manual";
        }
        if (combined.Contains("presupuesto") || combined.Contains("cálculo de recursos") || combined.Contains("impositiva") || combined.Contains("tributaria") || combined.Contains("tasa"))
        {
            return "Presupuesto y Tributaria";
        }
        if (ramaRomano == "XIV" || combined.Contains("tierras") || combined.Contains("donaci") || combined.Contains("cesión") || combined.Contains("cesion") || combined.Contains("desafect"))
        {
            return "Tierras y Patrimonio";
        }
        if (combined.Contains("adhier") || combined.Contains("adhesi") || combined.Contains("convenio"))
        {
            return "Adhesión / Convenio";
        }
        return "Ordenanza";
    }

    private static string CleanTitleCasing(string s)
    {
        int upperCount = s.Count(char.IsUpper);
        int letterCount = s.Count(char.IsLetter);
        if (letterCount > 0 && (double)upperCount / letterCount > 0.85)
        {
            return NormalizeTitleCase(s);
        }
        return s;
    }

    private static string NormalizeTitleCase(string s)
    {
        var minor = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "de", "del", "la", "las", "el", "los", "y", "e", "o", "en", "a", "al", "por", "para", "con", "sin", "sobre"
        };

        var words = s.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            var w = words[i];
            if (i == 0 || !minor.Contains(w))
            {
                words[i] = char.ToUpperInvariant(w[0]) + w[1..];
            }
        }
        return string.Join(' ', words);
    }

    private static string TruncateAtWord(string text, int maxLength)
    {
        if (text.Length <= maxLength) return text;
        var cut = text[..maxLength];
        var lastSpace = cut.LastIndexOf(' ');
        return (lastSpace > maxLength / 2 ? cut[..lastSpace] : cut).TrimEnd(',', ';', ' ') + "…";
    }

    public static int RomanToInt(string roman)
    {
        var map = new Dictionary<char, int>
        {
            ['I'] = 1, ['V'] = 5, ['X'] = 10, ['L'] = 50, ['C'] = 100
        };
        int sum = 0;
        var upper = roman.Trim().ToUpperInvariant();
        for (int i = 0; i < upper.Length; i++)
        {
            if (!map.TryGetValue(upper[i], out int val)) continue;
            if (i + 1 < upper.Length && map.TryGetValue(upper[i + 1], out int next) && next > val)
                sum -= val;
            else
                sum += val;
        }
        return sum > 0 ? sum : 999;
    }

    [GeneratedRegex(@"^(I|II|III|IV|V|VI|VII|VIII|IX|X|XI|XII|XIII|XIV|XV|XVI)\b[\.\-\s]+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex RamaFolderRegex();

    [GeneratedRegex(@"(?:N[\.°º]*\s*|-\s*)(\d+)(?:\s+antes|\s*$)", RegexOptions.IgnoreCase)]
    private static partial Regex OrdenanzaNumberRegex();

    [GeneratedRegex(@"(\d+)\s*$")]
    private static partial Regex TrailingNumberRegex();

    [GeneratedRegex(@"-\s*copia(?:\s*\(\d+\))?$", RegexOptions.IgnoreCase)]
    private static partial Regex CopiaSuffixRegex();

    [GeneratedRegex(@"\bANEXO\s+([IVXLCDM]+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AnexoRomanRegex();

    [GeneratedRegex(@"Antes\s+(?:Ordenanzas?|Ord\.?)\s*(?:N[\.°º]*\s*)?(\d+)\s*[/\-]\s*(\d{2,4})", RegexOptions.IgnoreCase)]
    private static partial Regex AntesOrdenanzaTextRegex();

    [GeneratedRegex(@"antes\s+(\d+)\s+(\d{2,4})", RegexOptions.IgnoreCase)]
    private static partial Regex AntesFolderRegex();

    [GeneratedRegex(@"Ord\.?\s*(\d+)\s*[-_/]\s*(\d{2,4})", RegexOptions.IgnoreCase)]
    private static partial Regex OrdDashYearFileRegex();

    [GeneratedRegex(@"Ord\.?\s*(\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OrdSimpleFileRegex();

    [GeneratedRegex(@"\b(19\d{2}|20\d{2})\b")]
    private static partial Regex Year4Regex();

    [GeneratedRegex(@"\b(\d{1,2})[-/](\d{1,2})[-/]((?:19|20)\d{2})\b")]
    private static partial Regex FileDateRegex();

    [GeneratedRegex(@"Ord(?:enanzas?|\.)\s*(?:N[\.°º]*\s*)?(\d+)\s*[/\-]\s*(\d{2,4})", RegexOptions.IgnoreCase)]
    private static partial Regex OrdRefInAntecedentesRegex();

    [GeneratedRegex(@"antes\s+\d+\s+\d{2,4}\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex FolderHintRegex();

    [GeneratedRegex(@"^\d+_Ord\.?\s*\d+(?:-\d{2,4})?\s+(.+?)(?:\s+ANEXO.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex DocTitleHintRegex();

    [GeneratedRegex(@"^(?:T[ÍI]TULO|CAP[ÍI]TULO|SECCI[ÓO]N)\s*(?:[IVXLCDM\d]+)?(?:\s*[:\-]\s*|\s+)(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex InlineChapterHeadingRegex();

    [GeneratedRegex(@"^(?:T[ÍI]TULO(?:\s+[IVXLCDM\d]+)?|CAP[ÍI]TULO(?:\s+[IVXLCDM\d]+)?|SECCI[ÓO]N(?:\s+[IVXLCDM\d]+)?|PARTE\s+GENERAL)$", RegexOptions.IgnoreCase)]
    private static partial Regex StructuralDividerRegex();

    [GeneratedRegex(@"VISTO:\s*(.+?)(?:CONSIDERANDO:|POR ELLO:|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex VistoRegex();

    [GeneratedRegex(@"ART[ÍI]CULO\s*[1l][\.°º\s\-:]+", RegexOptions.IgnoreCase)]
    private static partial Regex ArticleOneRegex();

    [GeneratedRegex(@"ART[ÍI]CULO\s*2[\.°º\s\-:]+", RegexOptions.IgnoreCase)]
    private static partial Regex NextArticleRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();
}
