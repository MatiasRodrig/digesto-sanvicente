using System.Text.RegularExpressions;
using DigestoSanVicente.Api.Models;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Api.Services;

public sealed partial class FileStorageService(
    IOptions<DigestoOptions> digestoOptions,
    OrdenanzaIndexerService indexer,
    DocumentTextExtractor extractor)
{
    private const long MaxImageBytes = 5 * 1024 * 1024;      // 5 MB
    private const long MaxDocumentBytes = 25 * 1024 * 1024;  // 25 MB

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".doc"
    };

    public string ResolveUploadsRootPath()
    {
        var configured = digestoOptions.Value.UploadsPath;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.IsPathRooted(configured)
                ? Path.GetFullPath(configured)
                : Path.GetFullPath(Path.Combine(indexer.ResolveRootPath(), configured));
        }

        return Path.GetFullPath(Path.Combine(indexer.ResolveRootPath(), "uploads"));
    }

    public async Task<string> SaveInstitutionalFileAsync(
        IFormFile file,
        string subFolder,
        bool imageOnly,
        CancellationToken ct = default)
    {
        if (file is null || file.Length <= 0)
        {
            throw new InvalidOperationException("El archivo enviado está vacío.");
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (imageOnly)
        {
            if (!ImageExtensions.Contains(ext))
            {
                throw new InvalidOperationException("Formato de imagen no permitido. Usá JPG, PNG o WebP.");
            }
            if (file.Length > MaxImageBytes)
            {
                throw new InvalidOperationException("La imagen supera el límite máximo permitido de 5 MB.");
            }
        }
        else
        {
            if (!DocumentExtensions.Contains(ext))
            {
                throw new InvalidOperationException("Formato de documento no permitido. Usá PDF, DOCX o DOC.");
            }
            if (file.Length > MaxDocumentBytes)
            {
                throw new InvalidOperationException("El documento supera el límite máximo permitido de 25 MB.");
            }
        }

        var safeSubFolder = SanitizeSegment(subFolder);
        if (string.IsNullOrWhiteSpace(safeSubFolder))
        {
            safeSubFolder = "general";
        }

        var uploadsRoot = ResolveUploadsRootPath();
        var targetDir = Path.Combine(uploadsRoot, safeSubFolder);
        Directory.CreateDirectory(targetDir);

        var baseName = SanitizeFileName(Path.GetFileNameWithoutExtension(file.FileName));
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = imageOnly ? "imagen" : "documento";
        }

        var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var shortId = Guid.NewGuid().ToString("N")[..6];
        var finalFileName = $"{stamp}_{shortId}_{baseName}{ext}";
        var fullPath = Path.Combine(targetDir, finalFileName);

        await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(fs, ct);
        }

        return $"/api/uploads/{safeSubFolder}/{finalFileName}";
    }

    public async Task<NewOrdenanzaDocumentoInput> SaveOrdenanzaFileAsync(
        string ramaCarpetaOrigen,
        string ramaRomano,
        int numeroOrdenanza,
        IFormFile file,
        string? tipoDocumento,
        string? etiqueta,
        int? ordenVisualOverride = null,
        bool? esPrincipalOverride = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length <= 0)
        {
            throw new InvalidOperationException("El archivo de ordenanza está vacío.");
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!DocumentExtensions.Contains(ext))
        {
            throw new InvalidOperationException($"Formato no permitido ({ext}). Solo se admiten PDF, DOCX o DOC.");
        }
        if (file.Length > MaxDocumentBytes)
        {
            throw new InvalidOperationException($"El archivo {file.FileName} supera el límite de 25 MB.");
        }

        var rootPath = Path.GetFullPath(indexer.ResolveRootPath());
        var ramaDir = Path.GetFullPath(Path.Combine(rootPath, ramaCarpetaOrigen));
        if (!ramaDir.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Carpeta de rama inválida.");
        }

        // Support nested convention like "I. ADMINISTRATIVO/I. ADMINISTRATIVO"
        var nestedDir = Path.Combine(ramaDir, ramaCarpetaOrigen);
        var baseRamaScanDir = Directory.Exists(nestedDir) ? nestedDir : ramaDir;
        Directory.CreateDirectory(baseRamaScanDir);

        var ordFolderName = $"ORDENANZA {ramaRomano.ToUpperInvariant()} - N° {numeroOrdenanza}";
        var existingMatch = Directory.Exists(baseRamaScanDir)
            ? Directory.GetDirectories(baseRamaScanDir)
                .FirstOrDefault(d => OrdenanzaIndexerService.ParseOrdenanzaNumber(Path.GetFileName(d)) == numeroOrdenanza)
            : null;

        var ordDir = existingMatch ?? Path.Combine(baseRamaScanDir, ordFolderName);
        Directory.CreateDirectory(ordDir);

        var originalSafeName = SanitizeFileNameWithSpaces(Path.GetFileNameWithoutExtension(file.FileName));
        if (string.IsNullOrWhiteSpace(originalSafeName))
        {
            originalSafeName = $"ORDENANZA_{ramaRomano}_{numeroOrdenanza}";
        }

        var finalFileName = $"{originalSafeName}{ext}";
        var targetPath = Path.Combine(ordDir, finalFileName);
        if (File.Exists(targetPath))
        {
            var unique = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            finalFileName = $"{originalSafeName}_{unique}{ext}";
            targetPath = Path.Combine(ordDir, finalFileName);
        }

        await using (var fs = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(fs, ct);
        }

        var normalizedTipo = NormalizeTipoDocumento(tipoDocumento, finalFileName);
        var (defaultLabel, defaultOrder) = ResolveLabelAndOrder(normalizedTipo, etiqueta);
        var extracted = extractor.ExtractCleanText(targetPath);
        var relPath = Path.GetRelativePath(rootPath, targetPath).Replace('\\', '/');

        return new NewOrdenanzaDocumentoInput(
            normalizedTipo,
            defaultLabel,
            ordenVisualOverride ?? defaultOrder,
            finalFileName,
            relPath,
            ext.TrimStart('.'),
            new FileInfo(targetPath).Length,
            extracted,
            esPrincipalOverride ?? normalizedTipo == "TEXTO_DEFINITIVO");
    }

    public string ResolveOrdenanzaRelativeFolder(string ramaCarpetaOrigen, string ramaRomano, int numeroOrdenanza)
    {
        var rootPath = Path.GetFullPath(indexer.ResolveRootPath());
        var ramaDir = Path.GetFullPath(Path.Combine(rootPath, ramaCarpetaOrigen));
        var nestedDir = Path.Combine(ramaDir, ramaCarpetaOrigen);
        var baseRamaScanDir = Directory.Exists(nestedDir) ? nestedDir : ramaDir;

        var existingMatch = Directory.Exists(baseRamaScanDir)
            ? Directory.GetDirectories(baseRamaScanDir)
                .FirstOrDefault(d => OrdenanzaIndexerService.ParseOrdenanzaNumber(Path.GetFileName(d)) == numeroOrdenanza)
            : null;

        var ordDir = existingMatch ?? Path.Combine(baseRamaScanDir, $"ORDENANZA {ramaRomano.ToUpperInvariant()} - N° {numeroOrdenanza}");
        Directory.CreateDirectory(ordDir);
        return Path.GetRelativePath(rootPath, ordDir).Replace('\\', '/');
    }

    public void EnsureRamaDirectoryExists(string carpetaOrigen)
    {
        var rootPath = Path.GetFullPath(indexer.ResolveRootPath());
        var candidate = Path.GetFullPath(Path.Combine(rootPath, carpetaOrigen));
        if (!candidate.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Nombre de carpeta de rama inválido.");
        }
        Directory.CreateDirectory(candidate);
    }

    public bool TryResolveUploadFile(string relativePath, out string fullPath, out string contentType)
    {
        fullPath = string.Empty;
        contentType = "application/octet-stream";

        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        var uploadsRoot = ResolveUploadsRootPath();
        if (!uploadsRoot.EndsWith(Path.DirectorySeparatorChar))
        {
            uploadsRoot += Path.DirectorySeparatorChar;
        }

        var normalized = relativePath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
        var candidate = Path.GetFullPath(Path.Combine(uploadsRoot, normalized));

        if (!candidate.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(candidate))
        {
            return false;
        }

        // Disallow accessing trash folder directly
        var trashDir = Path.Combine(uploadsRoot, "_papelera") + Path.DirectorySeparatorChar;
        if (candidate.StartsWith(trashDir, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var ext = Path.GetExtension(candidate).ToLowerInvariant();
        if (!ImageExtensions.Contains(ext) && !DocumentExtensions.Contains(ext))
        {
            return false;
        }

        contentType = ext switch
        {
            ".pdf" => "application/pdf",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".doc" => "application/msword",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };

        fullPath = candidate;
        return true;
    }

    public void MoveToTrashIfExists(string? relativePathFromRoot)
    {
        if (string.IsNullOrWhiteSpace(relativePathFromRoot))
        {
            return;
        }

        try
        {
            string? sourceFull = null;
            if (relativePathFromRoot.StartsWith("/api/uploads/", StringComparison.OrdinalIgnoreCase))
            {
                var relUpload = relativePathFromRoot["/api/uploads/".Length..];
                if (TryResolveUploadFile(relUpload, out var uploadFull, out _))
                {
                    sourceFull = uploadFull;
                }
            }
            else
            {
                var rootPath = Path.GetFullPath(indexer.ResolveRootPath());
                if (!rootPath.EndsWith(Path.DirectorySeparatorChar))
                {
                    rootPath += Path.DirectorySeparatorChar;
                }
                var candidate = Path.GetFullPath(Path.Combine(rootPath, relativePathFromRoot.Replace('/', Path.DirectorySeparatorChar)));
                if (candidate.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                {
                    sourceFull = candidate;
                }
            }

            if (sourceFull is null || !File.Exists(sourceFull))
            {
                return;
            }

            var trashDir = Path.Combine(ResolveUploadsRootPath(), "_papelera");
            Directory.CreateDirectory(trashDir);
            var dest = Path.Combine(trashDir, $"{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..6]}_{Path.GetFileName(sourceFull)}");
            File.Move(sourceFull, dest);
        }
        catch
        {
            // Non-critical cleanup failure should not block DB delete
        }
    }

    private static string NormalizeTipoDocumento(string? tipoDocumento, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(tipoDocumento))
        {
            var t = tipoDocumento.Trim().ToUpperInvariant();
            if (t is "TEXTO_DEFINITIVO" or "TABLA_ANTECEDENTES" or "TABLA_ANEXOS" or "ANEXO")
            {
                return t;
            }
        }

        var upper = fileName.ToUpperInvariant();
        if (upper.Contains("TABLA") && upper.Contains("ANEXO")) return "TABLA_ANEXOS";
        if (upper.Contains("TABLA")) return "TABLA_ANTECEDENTES";
        if (upper.Contains("ANEXO")) return "ANEXO";
        return "TEXTO_DEFINITIVO";
    }

    private static (string Etiqueta, int OrdenVisual) ResolveLabelAndOrder(string tipo, string? customEtiqueta)
    {
        var label = !string.IsNullOrWhiteSpace(customEtiqueta)
            ? customEtiqueta.Trim()
            : tipo switch
            {
                "TEXTO_DEFINITIVO" => "Texto Definitivo",
                "TABLA_ANTECEDENTES" => "Tabla de Antecedentes",
                "TABLA_ANEXOS" => "Tabla de Anexos",
                "ANEXO" => "Anexo",
                _ => "Documento"
            };

        var order = tipo switch
        {
            "TEXTO_DEFINITIVO" => 0,
            "TABLA_ANTECEDENTES" => 10,
            "TABLA_ANEXOS" => 20,
            "ANEXO" => 30,
            _ => 40
        };

        return (label, order);
    }

    private static string SanitizeSegment(string value) =>
        InvalidSlugCharsRegex().Replace(value.Trim().ToLowerInvariant(), "-").Trim('-');

    private static string SanitizeFileName(string value) =>
        InvalidFileCharsRegex().Replace(value.Trim(), "_").Trim('_');

    private static string SanitizeFileNameWithSpaces(string value) =>
        InvalidFileSpaceCharsRegex().Replace(value.Trim(), "_").Trim();

    [GeneratedRegex(@"[^a-z0-9\-_]")]
    private static partial Regex InvalidSlugCharsRegex();

    [GeneratedRegex(@"[^a-zA-Z0-9\-_]")]
    private static partial Regex InvalidFileCharsRegex();

    [GeneratedRegex(@"[^a-zA-Z0-9áéíóúÁÉÍÓÚñÑüÜ°.\-\s_]")]
    private static partial Regex InvalidFileSpaceCharsRegex();
}
