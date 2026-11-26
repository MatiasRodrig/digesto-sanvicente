using System.Text;
using DigestoSanVicente.Api.Models;

namespace DigestoSanVicente.Api.Services;

public sealed class SqlSeedExporter(OrdenanzaIndexerService indexer)
{
    public IndexedDataset ExportToFile(string outputPath)
    {
        var dataset = indexer.ScanWorkspace();
        var fullOutputPath = Path.GetFullPath(outputPath);
        var dir = Path.GetDirectoryName(fullOutputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        using var writer = new StreamWriter(fullOutputPath, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        writer.WriteLine("-- Digesto Jurídico Municipal de San Vicente, Misiones");
        writer.WriteLine("-- Seed SQL generado automáticamente desde las carpetas de ordenanzas");
        writer.WriteLine("USE digesto_san_vicente;");
        writer.WriteLine("SET NAMES utf8mb4;");
        writer.WriteLine("SET FOREIGN_KEY_CHECKS = 0;");
        writer.WriteLine("DELETE FROM ordenanza_documentos;");
        writer.WriteLine("DELETE FROM ordenanzas;");
        writer.WriteLine("DELETE FROM ramas;");
        writer.WriteLine("SET FOREIGN_KEY_CHECKS = 1;");
        writer.WriteLine();

        foreach (var r in dataset.Ramas)
        {
            writer.WriteLine(
                $"INSERT INTO ramas (id, numero_romano, orden, nombre, carpeta_origen, descripcion) VALUES " +
                $"({r.Id}, {SqlStr(r.NumeroRomano)}, {r.Orden}, {SqlStr(r.Nombre)}, {SqlStr(r.CarpetaOrigen)}, {SqlStr(r.Descripcion)});");
        }

        writer.WriteLine();

        foreach (var o in dataset.Ordenanzas)
        {
            writer.WriteLine(
                $"INSERT INTO ordenanzas (" +
                "id, rama_id, numero, codigo_digesto, numero_anterior, anio, tipo_norma, " +
                "titulo, tema_general, estado, fecha_sancion, observaciones, carpeta_relativa, " +
                "texto_completo, antecedentes_texto, anios_antecedentes, normas_antecedentes, cantidad_anexos" +
                ") VALUES (" +
                $"{o.Id}, {o.RamaId}, {o.Numero}, {SqlStr(o.CodigoDigesto)}, {SqlStr(o.NumeroAnterior)}, " +
                $"{(o.Anio.HasValue ? o.Anio.Value.ToString() : "NULL")}, {SqlStr(o.TipoNorma)}, " +
                $"{SqlStr(o.Titulo)}, {SqlStr(o.TemaGeneral)}, {SqlStr(o.Estado)}, {SqlStr(o.FechaSancion)}, {SqlStr(o.Observaciones)}, {SqlStr(o.CarpetaRelativa)}, " +
                $"{SqlStr(o.TextoCompleto)}, {SqlStr(o.AntecedentesTexto)}, {SqlStr(o.AniosAntecedentes)}, {SqlStr(o.NormasAntecedentes)}, {o.CantidadAnexos});");
        }

        writer.WriteLine();

        foreach (var d in dataset.Documentos)
        {
            writer.WriteLine(
                $"INSERT INTO ordenanza_documentos (" +
                "id, ordenanza_id, tipo_documento, etiqueta, orden_visual, nombre_archivo, " +
                "ruta_relativa, extension, tamano_bytes, texto_extraido, es_principal" +
                ") VALUES (" +
                $"{d.Id}, {d.OrdenanzaId}, {SqlStr(d.TipoDocumento)}, {SqlStr(d.Etiqueta)}, {d.OrdenVisual}, {SqlStr(d.NombreArchivo)}, " +
                $"{SqlStr(d.RutaRelativa)}, {SqlStr(d.Extension)}, {d.TamanoBytes}, {SqlStr(d.TextoExtraido)}, {(d.EsPrincipal ? 1 : 0)});");
        }

        return dataset;
    }

    private static string SqlStr(string? value)
    {
        if (value is null) return "NULL";

        var sb = new StringBuilder(value.Length + 8);
        sb.Append('\'');
        foreach (char c in value)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '\'': sb.Append("\\'"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\0': break;
                default: sb.Append(c); break;
            }
        }
        sb.Append('\'');
        return sb.ToString();
    }
}
