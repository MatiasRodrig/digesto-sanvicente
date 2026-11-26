using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using OpenMcdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace DigestoSanVicente.Api.Services;

public sealed partial class DocumentTextExtractor(ILogger<DocumentTextExtractor> logger)
{
    private const int MaxDocumentChars = 250_000;

    static DocumentTextExtractor()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public string ExtractCleanText(string fullPath)
    {
        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        string raw = ext switch
        {
            ".pdf" => ExtractPdfText(fullPath),
            ".docx" => ExtractDocxText(fullPath),
            ".doc" => ExtractLegacyDocText(fullPath),
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var cleaned = StripLetterheadAndNormalize(raw);
        return cleaned.Length > MaxDocumentChars ? cleaned[..MaxDocumentChars] : cleaned;
    }

    private string ExtractPdfText(string path)
    {
        try
        {
            using var doc = PdfDocument.Open(path);
            var sb = new StringBuilder();
            foreach (var page in doc.GetPages())
            {
                var pageText = ContentOrderTextExtractor.GetText(page);
                if (string.IsNullOrWhiteSpace(pageText))
                {
                    pageText = page.Text;
                }

                if (!string.IsNullOrWhiteSpace(pageText))
                {
                    sb.AppendLine(pageText);
                    sb.AppendLine();
                }

                if (sb.Length > MaxDocumentChars * 2)
                {
                    break;
                }
            }

            return sb.ToString();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo extraer texto del PDF {Path}", path);
            return string.Empty;
        }
    }

    private string ExtractDocxText(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: false);
            var entry = archive.GetEntry("word/document.xml");
            if (entry is null)
            {
                return string.Empty;
            }

            using var stream = entry.Open();
            var xdoc = XDocument.Load(stream);
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

            var sb = new StringBuilder();
            foreach (var p in xdoc.Descendants(w + "p"))
            {
                var line = string.Concat(p.Descendants(w + "t").Select(t => t.Value));
                if (!string.IsNullOrWhiteSpace(line))
                {
                    sb.AppendLine(line.Trim());
                }

                if (sb.Length > MaxDocumentChars * 2)
                {
                    break;
                }
            }

            return sb.ToString();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo extraer texto del DOCX {Path}", path);
            return string.Empty;
        }
    }

    private string ExtractLegacyDocText(string path)
    {
        try
        {
            byte[] wordBytes;
            using (var root = RootStorage.OpenRead(path))
            {
                if (root.TryOpenStream("WordDocument", out var wordStream))
                {
                    using var ms = new MemoryStream();
                    wordStream.CopyTo(ms);
                    wordBytes = ms.ToArray();
                }
                else
                {
                    wordBytes = File.ReadAllBytes(path);
                }
            }

            var spans = new List<string>();
            ExtractAsciiOrLatin1Spans(wordBytes, spans);
            ExtractUtf16Spans(wordBytes, spans);

            var filtered = spans
                .Select(s => s.Trim())
                .Where(s => s.Length >= 8 && LooksLikeReadableSentence(s))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            return string.Join(Environment.NewLine, filtered);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo extraer texto del DOC heredado {Path}", path);
            return string.Empty;
        }
    }

    private static void ExtractAsciiOrLatin1Spans(byte[] data, List<string> output)
    {
        var encoding = Encoding.GetEncoding(1252);
        var current = new List<byte>();

        void Flush()
        {
            if (current.Count >= 12)
            {
                var text = encoding.GetString(current.ToArray()).Trim();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    output.Add(text);
                }
            }
            current.Clear();
        }

        foreach (var b in data)
        {
            if (b == '\r' || b == '\n')
            {
                Flush();
            }
            else if ((b >= 32 && b <= 126) || b >= 160)
            {
                current.Add(b);
            }
            else
            {
                Flush();
            }
        }

        Flush();
    }

    private static void ExtractUtf16Spans(byte[] data, List<string> output)
    {
        var sb = new StringBuilder();

        void Flush()
        {
            if (sb.Length >= 10)
            {
                output.Add(sb.ToString().Trim());
            }
            sb.Clear();
        }

        for (int i = 0; i + 1 < data.Length; i += 2)
        {
            char ch = (char)(data[i] | (data[i + 1] << 8));
            if (ch == '\r' || ch == '\n')
            {
                Flush();
            }
            else if (ch >= 32 && ch <= 0x024F && !char.IsControl(ch))
            {
                sb.Append(ch);
            }
            else
            {
                Flush();
            }
        }

        Flush();
    }

    private static bool LooksLikeReadableSentence(string s)
    {
        if (s.Length < 10) return false;

        const string allowedNonAscii = "áéíóúüñÁÉÍÓÚÜÑ°ºª¿¡–—“”‘’´";
        const string allowedPunctuation = " .,;:()-–—°ºª/\"'%$#?![]";
        const string vowels = "aeiouáéíóúüAEIOUÁÉÍÓÚÜ";

        int letters = 0;
        int vowelCount = 0;
        int spaces = 0;

        foreach (char c in s)
        {
            if (c > 126 && allowedNonAscii.IndexOf(c) < 0)
            {
                return false;
            }

            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || allowedNonAscii.IndexOf(c) >= 0)
            {
                letters++;
                if (vowels.IndexOf(c) >= 0) vowelCount++;
            }
            else if (c == ' ')
            {
                spaces++;
            }
            else if (!char.IsDigit(c) && allowedPunctuation.IndexOf(c) < 0)
            {
                return false;
            }
        }

        if (letters < 6 || spaces < 1) return false;
        if ((double)vowelCount / letters < 0.25) return false;

        if (s.Contains("Microsoft Word", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Times New Roman", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Calibri", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Normal.dot", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Root Entry", StringComparison.OrdinalIgnoreCase)
            || s.Contains("Word.Document", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    public static string StripLetterheadAndNormalize(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return string.Empty;
        }

        var normalizedLineEndings = rawText.Replace("\r\n", "\n").Replace('\r', '\n');
        var rawLines = normalizedLineEndings.Split('\n');
        var keptLines = new List<string>(rawLines.Length);
        bool inYearMotto = false;

        foreach (var rawLine in rawLines)
        {
            var line = MultiSpaceRegex().Replace(rawLine.Replace('\u00A0', ' '), " ").Trim();
            if (string.IsNullOrEmpty(line))
            {
                if (keptLines.Count > 0 && keptLines[^1] != string.Empty)
                {
                    keptLines.Add(string.Empty);
                }
                inYearMotto = false;
                continue;
            }

            if (IsLetterheadLine(line, ref inYearMotto))
            {
                continue;
            }

            // Strip inline signature stamp repetitions found in some DOCX files
            line = SignatureStampRegex().Replace(line, string.Empty).Trim();
            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            keptLines.Add(line);
        }

        var joined = string.Join("\n", keptLines);
        joined = MultiNewlineRegex().Replace(joined, "\n\n").Trim();
        return joined;
    }

    private static bool IsLetterheadLine(string line, ref bool inYearMotto)
    {
        if (inYearMotto)
        {
            // Motto spans multiple short lines until closing quote or end of header block
            if (line.EndsWith('"') || line.EndsWith('”') || line.EndsWith("inteligentes\"", StringComparison.OrdinalIgnoreCase))
            {
                inYearMotto = false;
            }
            if (line.Length < 110 && !line.StartsWith("ORDENANZA", StringComparison.OrdinalIgnoreCase)
                && !line.StartsWith("ARTÍCULO", StringComparison.OrdinalIgnoreCase)
                && !line.StartsWith("ARTICULO", StringComparison.OrdinalIgnoreCase)
                && !line.StartsWith("TABLA", StringComparison.OrdinalIgnoreCase)
                && !line.StartsWith("ANEXO", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            inYearMotto = false;
        }

        var lower = line.ToLowerInvariant();

        if (lower.Contains("honorable concejo deliberante") && line.Length < 80)
        {
            return true;
        }
        if ((lower.StartsWith("san vicente") && lower.Contains("misiones") && line.Length < 60)
            || lower == "capital nacional de la madera"
            || lower.StartsWith("democracia 265")
            || lower.Contains("hcdsanvicente@gmail.com")
            || lower.StartsWith("tel. fijo:")
            || lower.StartsWith("tel fijo:"))
        {
            return true;
        }
        if (YearOnlyRegex().IsMatch(line))
        {
            return true;
        }
        if (MottoStartRegex().IsMatch(line))
        {
            if (!(line.EndsWith('"') || line.EndsWith('”')))
            {
                inYearMotto = true;
            }
            return true;
        }
        if (lower == "marco aurelio rodriguez" || lower == "presidente" || lower == "municipalidad de san vicente")
        {
            return true;
        }

        return false;
    }

    public static string NormalizeForSearch(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var decomposed = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        return MultiSpaceRegex().Replace(sb.ToString().Normalize(NormalizationForm.FormC), " ").Trim();
    }

    [GeneratedRegex(@"[ \t]+")]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex MultiNewlineRegex();

    [GeneratedRegex(@"^(202[0-9])$")]
    private static partial Regex YearOnlyRegex();

    [GeneratedRegex(@"^[""“]?Año de la\b", RegexOptions.IgnoreCase)]
    private static partial Regex MottoStartRegex();

    [GeneratedRegex(@"(?:MARCO AURELIO RODRIGUEZ\s*PRESIDENTE\s*Honorable Concejo Deliberante\s*Municipalidad de San Vicente\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex SignatureStampRegex();
}
