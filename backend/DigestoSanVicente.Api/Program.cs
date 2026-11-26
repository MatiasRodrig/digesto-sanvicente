using System.Threading.RateLimiting;
using DigestoSanVicente.Api.Data;
using DigestoSanVicente.Api.Endpoints;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 2; // Soporta Cloudflare Tunnel -> Nginx -> API
});

builder.Services.Configure<DigestoOptions>(builder.Configuration.GetSection("Digesto"));
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"));

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 50 * 1024 * 1024; // 50 MB
});
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 50 * 1024 * 1024; // 50 MB
});

builder.Services.AddSingleton<DocumentTextExtractor>();
builder.Services.AddSingleton<OrdenanzaIndexerService>();
builder.Services.AddSingleton<SqlSeedExporter>();
builder.Services.AddSingleton<PasswordHasherService>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<HtmlSanitizerService>();
builder.Services.AddSingleton<FileStorageService>();

var storageMode = builder.Configuration.GetValue<string>("Storage:Mode") ?? "MariaDb";
if (storageMode.Equals("LocalIndex", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IDigestoRepository, LocalIndexDigestoRepository>();
    builder.Services.AddSingleton<IAuthRepository, LocalIndexAuthRepository>();
}
else
{
    builder.Services.AddSingleton<IDigestoRepository, MariaDbDigestoRepository>();
    builder.Services.AddSingleton<IAuthRepository, MariaDbAuthRepository>();
    builder.Services.AddSingleton<MariaDbInitializer>();
}

builder.Services
    .AddAuthentication(JwtBearerAuthHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, JwtBearerAuthHandler>(JwtBearerAuthHandler.SchemeName, _ => { });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Authenticated", policy => policy.RequireAuthenticatedUser());
    options.AddPolicy("EditorOrAdmin", policy => policy.RequireRole(Roles.Admin, Roles.Editor));
    options.AddPolicy("AdminOnly", policy => policy.RequireRole(Roles.Admin));
});

var authCfg = builder.Configuration.GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Demasiados intentos de ingreso desde esta dirección IP. Esperá unos minutos antes de reintentar." },
            cancellationToken: token);
    };
    options.AddPolicy("login", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, authCfg.LoginRateLimitPermits),
            Window = TimeSpan.FromMinutes(Math.Max(1, authCfg.LoginRateLimitWindowMinutes)),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
});

var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var csvOrigins = (builder.Configuration.GetValue<string>("Cors:AllowedOriginsCsv") ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

var allowedOrigins = configuredOrigins
    .Concat(csvOrigins)
    .Where(o => !string.IsNullOrWhiteSpace(o))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

if (allowedOrigins.Length == 0)
{
    allowedOrigins = ["http://localhost:5173", "http://127.0.0.1:5173", "http://localhost:6107", "http://127.0.0.1:6107"];
}

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// CLI tool mode: --export-sql <outputPath>
var exportArgIdx = Array.FindIndex(args, a => a.Equals("--export-sql", StringComparison.OrdinalIgnoreCase));
if (exportArgIdx >= 0)
{
    var outputPath = exportArgIdx + 1 < args.Length
        ? args[exportArgIdx + 1]
        : Path.Combine(app.Services.GetRequiredService<OrdenanzaIndexerService>().ResolveRootPath(), "database", "seed_ordenanzas.sql");

    var exporter = app.Services.GetRequiredService<SqlSeedExporter>();
    var dataset = exporter.ExportToFile(outputPath);

    Console.WriteLine($"SQL seed generado en: {Path.GetFullPath(outputPath)}");
    Console.WriteLine($"Total Ramas: {dataset.Ramas.Count}");
    Console.WriteLine($"Total Ordenanzas: {dataset.Ordenanzas.Count}");
    Console.WriteLine($"Total Documentos: {dataset.Documentos.Count}");
    Console.WriteLine($"Ordenanzas con texto vacío: {dataset.Ordenanzas.Count(o => string.IsNullOrWhiteSpace(o.TextoCompleto))}");
    foreach (var r in dataset.Ramas)
    {
        int count = dataset.Ordenanzas.Count(o => o.RamaId == r.Id);
        Console.WriteLine($"  - Rama {r.NumeroRomano,-4} ({r.Nombre}): {count} ordenanzas");
    }
    return;
}

if (!storageMode.Equals("LocalIndex", StringComparison.OrdinalIgnoreCase))
{
    var initializer = app.Services.GetRequiredService<MariaDbInitializer>();
    await initializer.InitializeAsync();
}
else
{
    var authRepo = app.Services.GetRequiredService<IAuthRepository>();
    await authRepo.EnsureDefaultAdminAsync();
}

if (!app.Environment.IsDevelopment() &&
    (string.IsNullOrWhiteSpace(authCfg.JwtSecret) ||
     authCfg.JwtSecret.Length < 32 ||
     authCfg.JwtSecret.Contains("DevSecretKey", StringComparison.OrdinalIgnoreCase)))
{
    app.Logger.LogCritical("SEGURIDAD: Auth:JwtSecret no está configurado o usa una clave insegura. Definí Auth__JwtSecret (mínimo 32 caracteres) en el archivo .env de producción.");
}

app.UseForwardedHeaders();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "SAMEORIGIN";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

    var path = context.Request.Path;
    if (path.StartsWithSegments("/api/auth") || path.StartsWithSegments("/api/admin"))
    {
        headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
        headers["Pragma"] = "no-cache";
    }

    await next();
});

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api");

api.MapGet("/health", (IDigestoRepository repo) => Results.Ok(new
{
    status = "ok",
    storageMode = repo.StorageMode,
    service = "Digesto Jurídico HCD San Vicente"
}));

api.MapGet("/resumen", async (IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetResumenAsync(ct)));

api.MapGet("/ramas", async (IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetRamasAsync(ct)));

api.MapGet("/filtros", async (IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetFiltrosAsync(ct)));

api.MapGet("/ordenanzas", async (
    string? q,
    string? rama,
    string? numero,
    string? numeroAnterior,
    int? anio,
    bool incluirRefundidas = false,
    string? tipo = null,
    bool? conAnexos = null,
    string? formato = null,
    string? orden = null,
    int page = 1,
    int pageSize = 12,
    IDigestoRepository repo = null!,
    CancellationToken ct = default) =>
{
    var query = new BusquedaQuery(q, rama, numero, numeroAnterior, anio, incluirRefundidas, tipo, conAnexos, formato, orden, page, pageSize);
    return Results.Ok(await repo.SearchOrdenanzasAsync(query, ct));
});

api.MapGet("/ordenanzas/{id:int}", async (int id, IDigestoRepository repo, CancellationToken ct) =>
{
    var item = await repo.GetOrdenanzaByIdAsync(id, ct);
    return item is null ? Results.NotFound(new { error = "Ordenanza no encontrada." }) : Results.Ok(item);
});

api.MapGet("/documentos/{id:int}/archivo", async (
    int id,
    bool inline,
    IDigestoRepository repo,
    OrdenanzaIndexerService indexer,
    CancellationToken ct) =>
{
    var doc = await repo.GetDocumentoByIdAsync(id, ct);
    if (doc is null)
    {
        return Results.NotFound(new { error = "Documento no encontrado." });
    }

    var rootFull = Path.GetFullPath(indexer.ResolveRootPath());
    if (!rootFull.EndsWith(Path.DirectorySeparatorChar))
    {
        rootFull += Path.DirectorySeparatorChar;
    }

    var candidatePath = Path.GetFullPath(Path.Combine(rootFull, doc.RutaRelativa.Replace('/', Path.DirectorySeparatorChar)));
    if (!candidatePath.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new { error = "Ruta de archivo inválida." });
    }

    if (!File.Exists(candidatePath))
    {
        return Results.NotFound(new { error = "Archivo físico no disponible en el servidor." });
    }

    var contentType = doc.Extension.ToLowerInvariant() switch
    {
        "pdf" => "application/pdf",
        "docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "doc" => "application/msword",
        _ => "application/octet-stream"
    };

    if (inline && doc.Extension.Equals("pdf", StringComparison.OrdinalIgnoreCase))
    {
        return Results.File(candidatePath, contentType, enableRangeProcessing: true);
    }

    return Results.File(candidatePath, contentType, fileDownloadName: doc.NombreArchivo, enableRangeProcessing: true);
});

api.MapGet("/uploads/{**relativePath}", (
    string relativePath,
    HttpContext httpContext,
    FileStorageService storage) =>
{
    if (!storage.TryResolveUploadFile(relativePath, out var fullPath, out var contentType))
    {
        return Results.NotFound(new { error = "Archivo no encontrado." });
    }

    httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
    return Results.File(fullPath, contentType, enableRangeProcessing: true);
});

var inst = api.MapGroup("/institucional");

inst.MapGet("/autoridades", async (IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetAutoridadesAsync(ct)));

inst.MapGet("/paginas", async (IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetPaginasAsync(ct)));

inst.MapGet("/paginas/{slug}", async (string slug, IDigestoRepository repo, CancellationToken ct) =>
{
    var page = await repo.GetPaginaBySlugAsync(slug, ct);
    return page is null ? Results.NotFound(new { error = "Página institucional no encontrada." }) : Results.Ok(page);
});

inst.MapGet("/documentos", async (IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetDocumentosInstitucionalesAsync(ct)));

inst.MapGet("/boletines", async (int? anio, string? numero, IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetBoletinesAsync(anio, numero, ct)));

inst.MapGet("/consolidaciones", async (IDigestoRepository repo, CancellationToken ct) =>
    Results.Ok(await repo.GetConsolidacionesAsync(ct)));

api.MapAuthEndpoints();
api.MapAdminEndpoints();

app.Run();

public partial class Program;
