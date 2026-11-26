using System.Net;
using System.Net.Http.Json;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DigestoSanVicente.Tests;

public class DigestoApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:Mode", "LocalIndex");
    }
}

public class DigestoUnitAndIntegrationTests(DigestoApiFactory factory) : IClassFixture<DigestoApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public void LetterheadStripper_RemovesBoilerplateHeaderLines()
    {
        const string sample = """
            Honorable Concejo Deliberante
            San Vicente – Misiones
            Capital Nacional de la Madera
            2026
            “Año de la concientización y
            abordaje de las enfermedades
            inteligentes”
            Democracia 265 (N3364) - hcdsanvicente@gmail.com – Tel. Fijo: 03755-460300
            ORDENANZA I – N° 1
            (Antes Ordenanza N° 95/11)
            ARTÍCULO 1.- Se aprueba el Manual de Organización y Funciones.
            """;

        var cleaned = DocumentTextExtractor.StripLetterheadAndNormalize(sample);

        Assert.DoesNotContain("Capital Nacional de la Madera", cleaned, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Democracia 265", cleaned, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ORDENANZA I", cleaned);
        Assert.Contains("Manual de Organización y Funciones", cleaned);
    }

    [Theory]
    [InlineData("I", 1)]
    [InlineData("IV", 4)]
    [InlineData("IX", 9)]
    [InlineData("XIV", 14)]
    [InlineData("XVI", 16)]
    public void RomanToInt_ParsesCorrectly(string roman, int expected)
    {
        Assert.Equal(expected, OrdenanzaIndexerService.RomanToInt(roman));
    }

    [Fact]
    public async Task HealthAndResumen_UsesExactFolderNamesForAll15Ramas()
    {
        var health = await _client.GetFromJsonAsync<Dictionary<string, string>>("/api/health");
        Assert.NotNull(health);
        Assert.Equal("ok", health!["status"]);
        Assert.Equal("LocalIndex", health["storageMode"]);

        var resumen = await _client.GetFromJsonAsync<ResumenDigestoDto>("/api/resumen");
        Assert.NotNull(resumen);
        Assert.Equal(15, resumen!.TotalRamas);
        Assert.Equal(94, resumen.TotalOrdenanzas);
        Assert.True(resumen.TotalDocumentos > 300);

        Assert.Equal("I. ADMINISTRATIVO", resumen.Ramas.First(r => r.NumeroRomano == "I").Nombre);
        Assert.Equal("V. Deporte, Recreación y Turismo", resumen.Ramas.First(r => r.NumeroRomano == "V").Nombre);
        Assert.Equal("VII GENERO", resumen.Ramas.First(r => r.NumeroRomano == "VII").Nombre);
        Assert.Equal("XIV - Tierras Fiscales y Bienes del Municipio", resumen.Ramas.First(r => r.NumeroRomano == "XIV").Nombre);
        Assert.Equal("XVI - TRÁNSITO, TRANSPORTE Y SERVICIOS", resumen.Ramas.First(r => r.NumeroRomano == "XVI").Nombre);
    }

    [Fact]
    public async Task All94Ordenanzas_HaveValidDraftingYearAndCleanTitles()
    {
        var all = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?page=1&pageSize=50");
        var page2 = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?page=2&pageSize=50");
        Assert.NotNull(all);
        Assert.NotNull(page2);

        var combined = all!.Items.Concat(page2!.Items).ToList();
        Assert.Equal(94, combined.Count);
        Assert.All(combined, o =>
        {
            Assert.True(o.Anio is >= 1984 and <= 2025, $"Año inválido para {o.CodigoDigesto}: {o.Anio}");
        });

        // Verify fixed multi-line and structural titles
        var ordII4 = combined.First(o => o.CodigoDigesto == "ORDENANZA II - N° 4");
        Assert.Contains("Adhesiones", ordII4.Titulo, StringComparison.OrdinalIgnoreCase);

        var ordIII4 = combined.First(o => o.CodigoDigesto == "ORDENANZA III - N° 4");
        Assert.Contains("Identidad Institucional", ordIII4.Titulo, StringComparison.OrdinalIgnoreCase);

        var ordIII6 = combined.First(o => o.CodigoDigesto == "ORDENANZA III - N° 6");
        Assert.Contains("Juzgado Municipal de Faltas", ordIII6.Titulo, StringComparison.OrdinalIgnoreCase);

        var ordX7 = combined.First(o => o.CodigoDigesto == "ORDENANZA X - N° 7");
        Assert.Contains("Contribuciones por Mejoras", ordX7.Titulo, StringComparison.OrdinalIgnoreCase);

        var ordXIII2 = combined.First(o => o.CodigoDigesto == "ORDENANZA XIII - N° 2");
        Assert.DoesNotContain("Posadas, 3 Ene", ordXIII2.Titulo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchOrdenanzas_SupportsYearAndRefundedYears()
    {
        // ORDENANZA I - N° 1 has base year 2011 and refunded ordinances from 2000, 2020, 2025
        var base2020 = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?anio=2020&pageSize=50");
        Assert.NotNull(base2020);
        Assert.DoesNotContain(base2020!.Items, o => o.CodigoDigesto == "ORDENANZA I - N° 1");

        var withRefundidas = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?anio=2020&incluirRefundidas=true&pageSize=50");
        Assert.NotNull(withRefundidas);
        Assert.Contains(withRefundidas!.Items, o => o.CodigoDigesto == "ORDENANZA I - N° 1");
    }

    [Fact]
    public async Task SearchOrdenanzas_FiltersByKeywordNumberRamaAndTipo()
    {
        var byPrev = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?numero=95/11");
        Assert.NotNull(byPrev);
        Assert.Contains(byPrev!.Items, o => o.CodigoDigesto == "ORDENANZA I - N° 1");

        var byKeyword = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?q=fiscal&rama=VI");
        Assert.NotNull(byKeyword);
        Assert.True(byKeyword!.TotalItems >= 1);
        Assert.All(byKeyword.Items, item => Assert.Equal("VI", item.RamaRomano));
        Assert.Contains(byKeyword.Items, item => item.TieneWord);

        var rama14 = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?rama=XIV&pageSize=20");
        Assert.NotNull(rama14);
        Assert.Equal(7, rama14!.TotalItems);

        var ord4 = rama14.Items.First(o => o.Numero == 4);
        var detail = await _client.GetFromJsonAsync<OrdenanzaDetalleDto>($"/api/ordenanzas/{ord4.Id}");
        Assert.NotNull(detail);
        Assert.DoesNotContain(detail!.Documentos, d =>
            d.NombreArchivo.Contains("ESTE NO", StringComparison.OrdinalIgnoreCase) ||
            d.NombreArchivo.Contains("ESTO NO", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SearchOrdenanzas_DoesNotFalseMatchStrippedLetterhead()
    {
        var res = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?q=hcdsanvicente@gmail.com&pageSize=50");
        Assert.NotNull(res);
        Assert.Equal(0, res!.TotalItems);
    }

    [Fact]
    public async Task DocumentFileEndpoint_ServesPdfInlineAndCleansLegacyDoc()
    {
        var ordI1 = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?rama=I&numero=1");
        var first = ordI1!.Items.First();
        var detail = await _client.GetFromJsonAsync<OrdenanzaDetalleDto>($"/api/ordenanzas/{first.Id}");
        Assert.NotNull(detail);

        var pdfDoc = detail!.Documentos.First(d => d.Extension == "pdf");
        var pdfResponse = await _client.GetAsync($"/api/documentos/{pdfDoc.Id}/archivo?inline=true");
        Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);
        Assert.Equal("application/pdf", pdfResponse.Content.Headers.ContentType?.MediaType);

        // Rama VI Ord 4 has legacy TEXTO VI 4.doc — verify binary trailing noise was filtered out
        var ordVI4 = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?rama=VI&numero=4");
        var vi4Detail = await _client.GetFromJsonAsync<OrdenanzaDetalleDto>($"/api/ordenanzas/{ordVI4!.Items.First().Id}");
        var legacyDoc = vi4Detail!.Documentos.First(d => d.Extension == "doc");
        Assert.Contains("ARTÍCULO 1", legacyDoc.TextoExtraido);
        Assert.DoesNotContain("ôÉÀ", legacyDoc.TextoExtraido);
    }

    [Fact]
    public async Task InstitutionalEndpoints_ReturnPendingPlaceholders()
    {
        var autoridades = await _client.GetFromJsonAsync<List<AutoridadDto>>("/api/institucional/autoridades");
        Assert.NotNull(autoridades);
        Assert.Equal(4, autoridades!.Count);
        Assert.All(autoridades, a => Assert.True(a.Pendiente));

        var prologo = await _client.GetFromJsonAsync<PaginaInstitucionalDto>("/api/institucional/paginas/prologo");
        Assert.NotNull(prologo);
        Assert.True(prologo!.Pendiente);

        var docs = await _client.GetFromJsonAsync<List<DocumentoInstitucionalDto>>("/api/institucional/documentos");
        Assert.NotNull(docs);
        Assert.Equal(4, docs!.Count);
    }
}
