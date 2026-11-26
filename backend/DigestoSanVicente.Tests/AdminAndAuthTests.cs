using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DigestoSanVicente.Api.Data;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DigestoSanVicente.Tests;

public sealed class IsolatedAdminApiFactory : WebApplicationFactory<Program>
{
    public string TempRoot { get; }
    public string TempUploads { get; }

    public IsolatedAdminApiFactory()
    {
        TempRoot = Path.Combine(Path.GetTempPath(), $"digesto-sv-test-{Guid.NewGuid():N}");
        TempUploads = Path.Combine(TempRoot, "uploads");
        var rama1 = Path.Combine(TempRoot, "I. ADMINISTRATIVO", "ORDENANZA I - N° 1");
        Directory.CreateDirectory(rama1);
        Directory.CreateDirectory(TempUploads);

        var sampleDocx = Path.Combine(rama1, "ORDENANZA I N 1 TEXTO DEFINITIVO.docx");
        File.WriteAllBytes(sampleDocx, CreateMinimalDocx("ORDENANZA I - N° 1\nARTÍCULO 1.- Normativa administrativa inicial."));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:Mode", "LocalIndex");
        builder.UseSetting("Digesto:RootPath", TempRoot);
        builder.UseSetting("Digesto:UploadsPath", TempUploads);
        builder.UseSetting("Auth:JwtSecret", "DigestoSanVicente-HCD-2026-TestSecretKey-SoloPruebasUnitarias!");
        builder.UseSetting("Auth:BcryptWorkFactor", "6");
        builder.UseSetting("Auth:LoginRateLimitPermits", "100");
        builder.UseSetting("Auth:MaxFailedLoginAttempts", "5");
        builder.UseSetting("Auth:LockoutMinutes", "15");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(TempRoot))
        {
            try
            {
                Directory.Delete(TempRoot, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup lock
            }
        }
    }

    public static byte[] CreateMinimalDocx(string text)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var contentTypes = archive.CreateEntry("[Content_Types].xml");
            using (var w = new StreamWriter(contentTypes.Open(), Encoding.UTF8))
            {
                w.Write("""
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                      <Default Extension="xml" ContentType="application/xml"/>
                      <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                    </Types>
                    """);
            }

            var docEntry = archive.CreateEntry("word/document.xml");
            using (var w = new StreamWriter(docEntry.Open(), Encoding.UTF8))
            {
                var escaped = System.Security.SecurityElement.Escape(text) ?? text;
                w.Write($"""
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                      <w:body>
                        <w:p><w:r><w:t>{escaped}</w:t></w:r></w:p>
                      </w:body>
                    </w:document>
                    """);
            }
        }
        return ms.ToArray();
    }
}

public sealed class RateLimitAdminApiFactory : WebApplicationFactory<Program>
{
    public string TempRoot { get; }
    public string TempUploads { get; }

    public RateLimitAdminApiFactory()
    {
        TempRoot = Path.Combine(Path.GetTempPath(), $"digesto-sv-rl-{Guid.NewGuid():N}");
        TempUploads = Path.Combine(TempRoot, "uploads");
        Directory.CreateDirectory(Path.Combine(TempRoot, "I. ADMINISTRATIVO", "ORDENANZA I - N° 1"));
        Directory.CreateDirectory(TempUploads);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:Mode", "LocalIndex");
        builder.UseSetting("Digesto:RootPath", TempRoot);
        builder.UseSetting("Digesto:UploadsPath", TempUploads);
        builder.UseSetting("Auth:JwtSecret", "DigestoSanVicente-HCD-2026-TestSecretKey-SoloPruebasUnitarias!");
        builder.UseSetting("Auth:BcryptWorkFactor", "4");
        builder.UseSetting("Auth:LoginRateLimitPermits", "3");
        builder.UseSetting("Auth:LoginRateLimitWindowMinutes", "5");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(TempRoot))
        {
            try { Directory.Delete(TempRoot, recursive: true); } catch { }
        }
    }
}

public class AdminAndAuthTests : IDisposable
{
    private readonly IsolatedAdminApiFactory _factory;
    private readonly HttpClient _client;

    public AdminAndAuthTests()
    {
        _factory = new IsolatedAdminApiFactory();
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<LoginResponse> LoginAsAsync(string username, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        resp.EnsureSuccessStatusCode();
        var data = await resp.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(data);
        return data!;
    }

    private async Task<string> LoginAdminReadyAsync()
    {
        var login = await LoginAsAsync("admin", "AdminDigesto2026!");
        if (!login.User.DebeCambiarPassword) return login.Token;

        var changeResp = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/auth/change-password",
            login.Token,
            JsonContent.Create(new ChangePasswordRequest("AdminDigesto2026!", "NuevaClaveSegura#2026!"))));
        changeResp.EnsureSuccessStatusCode();
        var changed = await changeResp.Content.ReadFromJsonAsync<ChangePasswordResponse>();
        Assert.NotNull(changed);
        return changed!.Token;
    }

    private static HttpRequestMessage AuthReq(HttpMethod method, string url, string token, HttpContent? content = null)
    {
        var req = new HttpRequestMessage(method, url) { Content = content };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }

    [Fact]
    public void BcryptHasher_UsesWorkFactor12_UniqueRandomSalts_AndStrongPasswordPolicy()
    {
        var hasher = new PasswordHasherService(Options.Create(new AuthOptions { BcryptWorkFactor = 12 }));

        var h1 = hasher.HashPassword("ClaveInstitucional#2026");
        var h2 = hasher.HashPassword("ClaveInstitucional#2026");

        Assert.StartsWith("$2", h1);
        Assert.Contains("$12$", h1);
        Assert.NotEqual(h1, h2); // Unique 128-bit random salt per hash
        Assert.True(hasher.VerifyPassword("ClaveInstitucional#2026", h1));
        Assert.True(hasher.VerifyPassword("ClaveInstitucional#2026", h2));
        Assert.False(hasher.VerifyPassword("ClaveIncorrecta#2026", h1));
        Assert.False(hasher.NeedsRehash(h1));

        // Password strength checks
        Assert.False(hasher.ValidatePasswordStrength("Corta1!", "admin").IsValid);
        Assert.False(hasher.ValidatePasswordStrength("sinmayuscula1!", "admin").IsValid);
        Assert.False(hasher.ValidatePasswordStrength("SINMINUSCULA1!", "admin").IsValid);
        Assert.False(hasher.ValidatePasswordStrength("SinNumeroAqui!", "admin").IsValid);
        Assert.False(hasher.ValidatePasswordStrength("SinSimbolo2026", "admin").IsValid);
        Assert.False(hasher.ValidatePasswordStrength("AdminClave#2026", "admin").IsValid);
        Assert.True(hasher.ValidatePasswordStrength("DigestoHCD#2026!", "admin").IsValid);
    }

    [Fact]
    public async Task AnonymousRequests_AreRejected_AndSecurityHeadersPresent()
    {
        var meResp = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meResp.StatusCode);
        Assert.Equal("nosniff", meResp.Headers.GetValues("X-Content-Type-Options").First());
        Assert.Equal("SAMEORIGIN", meResp.Headers.GetValues("X-Frame-Options").First());
        Assert.Contains("no-store", meResp.Headers.CacheControl?.ToString() ?? string.Empty);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/admin/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/admin/reindex", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/admin/usuarios")).StatusCode);
    }

    [Fact]
    public async Task AuthFlow_ForcedPasswordChange_SessionRevocation_And_RBAC_WorkEndToEnd()
    {
        // 1. Default admin login starts with debeCambiarPassword = true
        var adminLogin = await LoginAsAsync("admin", "AdminDigesto2026!");
        Assert.Equal(Roles.Admin, adminLogin.User.Rol);
        Assert.True(adminLogin.User.DebeCambiarPassword);

        // Mutations are blocked while initial password hasn't been changed
        var blockedMutation = await _client.SendAsync(AuthReq(
            HttpMethod.Put,
            "/api/admin/paginas/prologo",
            adminLogin.Token,
            JsonContent.Create(new UpsertPaginaRequest("prologo", "Prólogo", "Resumen", "<p>Texto</p>", false, 1))));
        Assert.Equal(HttpStatusCode.Forbidden, blockedMutation.StatusCode);

        // Weak password rejected
        var weakChange = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/auth/change-password",
            adminLogin.Token,
            JsonContent.Create(new ChangePasswordRequest("AdminDigesto2026!", "debil123"))));
        Assert.Equal(HttpStatusCode.BadRequest, weakChange.StatusCode);

        // 2. Valid strong password change returns new token and revokes old token
        var changeResp = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/auth/change-password",
            adminLogin.Token,
            JsonContent.Create(new ChangePasswordRequest("AdminDigesto2026!", "NuevaClaveSegura#2026!"))));
        Assert.Equal(HttpStatusCode.OK, changeResp.StatusCode);
        var changed = await changeResp.Content.ReadFromJsonAsync<ChangePasswordResponse>();
        Assert.NotNull(changed);
        Assert.False(changed!.User.DebeCambiarPassword);

        // Old token is immediately invalidated (token_version incremented)
        var oldTokenMe = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/auth/me", adminLogin.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, oldTokenMe.StatusCode);

        // Old password fails
        var badLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "AdminDigesto2026!"));
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        var adminToken = changed.Token;

        // 3. Cannot self-demote or delete last active admin
        var demoteSelf = await _client.SendAsync(AuthReq(
            HttpMethod.Put,
            $"/api/admin/usuarios/{changed.User.Id}",
            adminToken,
            JsonContent.Create(new UpdateUserRequest(changed.User.NombreCompleto, null, Roles.Editor, true))));
        Assert.Equal(HttpStatusCode.BadRequest, demoteSelf.StatusCode);

        var deleteSelf = await _client.SendAsync(AuthReq(
            HttpMethod.Delete,
            $"/api/admin/usuarios/{changed.User.Id}",
            adminToken));
        Assert.Equal(HttpStatusCode.BadRequest, deleteSelf.StatusCode);

        // 4. Create Editor and Consulta users with strong passwords
        var createEditor = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/admin/usuarios",
            adminToken,
            JsonContent.Create(new CreateUserRequest("editor_hcd", "Secretaría Legislativa", "sec@hcd.gob", "EditorClave#2026!", Roles.Editor, true, false))));
        Assert.Equal(HttpStatusCode.Created, createEditor.StatusCode);

        var createConsulta = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/admin/usuarios",
            adminToken,
            JsonContent.Create(new CreateUserRequest("consulta_hcd", "Concejal Consulta", null, "ConsultaClave#2026!", Roles.Consulta, true, false))));
        Assert.Equal(HttpStatusCode.Created, createConsulta.StatusCode);

        var editorLogin = await LoginAsAsync("editor_hcd", "EditorClave#2026!");
        var consultaLogin = await LoginAsAsync("consulta_hcd", "ConsultaClave#2026!");

        // 5. Consulta can read dashboard, cannot write content
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/admin/dashboard", consultaLogin.Token))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(
            HttpMethod.Put,
            "/api/admin/paginas/prologo",
            consultaLogin.Token,
            JsonContent.Create(new UpsertPaginaRequest("prologo", "Prólogo", "Resumen", "<p>Texto</p>", false, 1))))).StatusCode);

        // 6. Editor can update pages & authorities, cannot manage users or reindex or delete
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/admin/usuarios", editorLogin.Token))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/reindex", editorLogin.Token))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, "/api/admin/autoridades/1", editorLogin.Token))).StatusCode);

        var editPrologo = await _client.SendAsync(AuthReq(
            HttpMethod.Put,
            "/api/admin/paginas/prologo",
            editorLogin.Token,
            JsonContent.Create(new UpsertPaginaRequest(
                "prologo",
                "Prólogo Institucional",
                "Palabras de apertura",
                "<p>Texto oficial del prólogo.</p><script>alert('xss')</script><p onclick=\"evil()\">Seguro</p>",
                false,
                1))));
        Assert.Equal(HttpStatusCode.OK, editPrologo.StatusCode);

        var prologoPublic = await _client.GetFromJsonAsync<PaginaInstitucionalDto>("/api/institucional/paginas/prologo");
        Assert.NotNull(prologoPublic);
        Assert.False(prologoPublic!.Pendiente);
        Assert.Contains("Texto oficial del prólogo.", prologoPublic.ContenidoHtml);
        Assert.DoesNotContain("<script", prologoPublic.ContenidoHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", prologoPublic.ContenidoHtml, StringComparison.OrdinalIgnoreCase);

        // 7. Server-side logout immediately revokes token
        var logoutResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/auth/logout", editorLogin.Token));
        Assert.Equal(HttpStatusCode.OK, logoutResp.StatusCode);
        var editorMeAfterLogout = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/auth/me", editorLogin.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, editorMeAfterLogout.StatusCode);
    }

    [Fact]
    public async Task AccountLockout_AdminUnlock_SessionRevoke_And_LegacyHashUpgrade_Work()
    {
        var adminToken = await LoginAdminReadyAsync();

        // Create a user and test 5 failed attempts -> 423 Locked
        var createResp = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/admin/usuarios",
            adminToken,
            JsonContent.Create(new CreateUserRequest("bloqueado_user", "Usuario Bloqueo", null, "ClaveSegura#2026!", Roles.Editor, true, false))));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var createdUser = await createResp.Content.ReadFromJsonAsync<UserInfoDto>();
        Assert.NotNull(createdUser);

        for (int i = 0; i < 4; i++)
        {
            var fail = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("bloqueado_user", "Incorrecta#1234"));
            Assert.Equal(HttpStatusCode.Unauthorized, fail.StatusCode);
        }

        // 5th failed attempt locks account (423 Locked)
        var fifthFail = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("bloqueado_user", "Incorrecta#1234"));
        Assert.Equal((HttpStatusCode)423, fifthFail.StatusCode);

        // Even valid password is rejected while locked
        var validWhileLocked = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("bloqueado_user", "ClaveSegura#2026!"));
        Assert.Equal((HttpStatusCode)423, validWhileLocked.StatusCode);

        // Admin unlocks account
        var unlockResp = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            $"/api/admin/usuarios/{createdUser!.Id}/desbloquear",
            adminToken));
        Assert.Equal(HttpStatusCode.OK, unlockResp.StatusCode);

        var okAfterUnlock = await LoginAsAsync("bloqueado_user", "ClaveSegura#2026!");
        Assert.NotNull(okAfterUnlock.Token);

        // Admin revokes user's active sessions
        var revokeResp = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            $"/api/admin/usuarios/{createdUser.Id}/revocar-sesiones",
            adminToken));
        Assert.Equal(HttpStatusCode.OK, revokeResp.StatusCode);
        var revokedMe = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/auth/me", okAfterUnlock.Token));
        Assert.Equal(HttpStatusCode.Unauthorized, revokedMe.StatusCode);

        // Legacy PBKDF2 v1$ hash transparently upgrades to BCrypt upon login
        var authRepo = _factory.Services.GetRequiredService<IAuthRepository>();
        byte[] legacySalt = RandomNumberGenerator.GetBytes(16);
        byte[] legacyKey = Rfc2898DeriveBytes.Pbkdf2("LegacyClave#2026!", legacySalt, 100_000, HashAlgorithmName.SHA256, 32);
        var legacyHash = $"v1$100000${Convert.ToBase64String(legacySalt)}${Convert.ToBase64String(legacyKey)}";
        await authRepo.CreateUserAsync(
            new CreateUserRequest("legacy_user", "Usuario Legacy", null, "ignored", Roles.Editor, true, false),
            legacyHash);

        var legacyBefore = await authRepo.GetByUsernameAsync("legacy_user");
        Assert.StartsWith("v1$", legacyBefore!.PasswordHash);

        var legacyLogin = await LoginAsAsync("legacy_user", "LegacyClave#2026!");
        Assert.NotNull(legacyLogin.Token);

        var legacyAfter = await authRepo.GetByUsernameAsync("legacy_user");
        Assert.StartsWith("$2", legacyAfter!.PasswordHash);
    }

    [Fact]
    public async Task LoginRateLimiter_Returns429_WhenExceedingPermits()
    {
        using var rlFactory = new RateLimitAdminApiFactory();
        using var rlClient = rlFactory.CreateClient();

        for (int i = 0; i < 3; i++)
        {
            var resp = await rlClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("no_existe", "ClaveErronea#123"));
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        var limited = await rlClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("no_existe", "ClaveErronea#123"));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task InstitutionalEntities_And_FileUploads_PersistAndServeCorrectly()
    {
        var adminToken = await LoginAdminReadyAsync();

        // Update Autoridad + upload PNG photo
        var updateAut = await _client.SendAsync(AuthReq(
            HttpMethod.Put,
            "/api/admin/autoridades/1",
            adminToken,
            JsonContent.Create(new UpsertAutoridadRequest("Presidencia HCD", "Juan Pérez", "Honorable Concejo Deliberante", null, 1, true))));
        Assert.Equal(HttpStatusCode.OK, updateAut.StatusCode);

        using var photoForm = new MultipartFormDataContent();
        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        var fileContent = new ByteArrayContent(pngBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        photoForm.Add(fileContent, "foto", "presidente.png");

        var photoResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/autoridades/1/foto", adminToken, photoForm));
        Assert.Equal(HttpStatusCode.OK, photoResp.StatusCode);
        var updatedAut = await photoResp.Content.ReadFromJsonAsync<AutoridadDto>();
        Assert.NotNull(updatedAut?.FotoUrl);
        Assert.StartsWith("/api/uploads/autoridades/", updatedAut!.FotoUrl);

        var publicPhotoResp = await _client.GetAsync(updatedAut.FotoUrl);
        Assert.Equal(HttpStatusCode.OK, publicPhotoResp.StatusCode);
        Assert.Equal("nosniff", publicPhotoResp.Headers.GetValues("X-Content-Type-Options").First());

        // Path traversal guard on /api/uploads
        var traversal = await _client.GetAsync("/api/uploads/..%2F..%2Fappsettings.json");
        Assert.Equal(HttpStatusCode.NotFound, traversal.StatusCode);

        // Create Boletín + Consolidación
        var createBol = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/admin/boletines",
            adminToken,
            JsonContent.Create(new UpsertBoletinRequest(2026, "140", "20/11/2026", "Edición Ordinaria N° 140", null))));
        Assert.Equal(HttpStatusCode.Created, createBol.StatusCode);

        var boletines = await _client.GetFromJsonAsync<List<BoletinOficialDto>>("/api/institucional/boletines?anio=2026");
        Assert.NotNull(boletines);
        Assert.Single(boletines!);

        var createCons = await _client.SendAsync(AuthReq(
            HttpMethod.Post,
            "/api/admin/consolidaciones",
            adminToken,
            JsonContent.Create(new UpsertConsolidacionRequest("II Edición", 2026, "Consolidación 2026", "Vigente", "Actualización anual", null))));
        Assert.Equal(HttpStatusCode.Created, createCons.StatusCode);
    }

    [Fact]
    public async Task CreateOrdenanza_WithDocxUpload_ExtractsTextAndBecomesSearchable()
    {
        var adminToken = await LoginAdminReadyAsync();
        var ramas = await _client.GetFromJsonAsync<List<RamaDto>>("/api/ramas");
        Assert.NotNull(ramas);
        var rama1 = ramas!.First();

        using var form = new MultipartFormDataContent();
        var metadata = new CreateOrdenanzaRequest(
            rama1.Id,
            2,
            "120/26",
            2026,
            "Ordenanza",
            "Programa Municipal de Arbolado Urbano",
            "Regulación del arbolado público en San Vicente.",
            "Vigente",
            "15/10/2026",
            "Aprobada por unanimidad",
            "B.O.M.",
            "140",
            "20/10/2026",
            "4",
            "Expresa",
            "Decreto 88/26",
            "22/10/2026",
            null,
            null);

        form.Add(new StringContent(JsonSerializer.Serialize(metadata), Encoding.UTF8, "application/json"), "metadata");
        form.Add(new StringContent(JsonSerializer.Serialize(new[]
        {
            new { tipoDocumento = "TEXTO_DEFINITIVO", etiqueta = "Texto Definitivo" }
        }), Encoding.UTF8, "application/json"), "archivosMeta");

        var docxBytes = IsolatedAdminApiFactory.CreateMinimalDocx(
            "ORDENANZA I - N° 2\nARTÍCULO 1.- Créase el Programa de Protección Ambiental y Arbolado Urbano de San Vicente.");
        var docxContent = new ByteArrayContent(docxBytes);
        docxContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        form.Add(docxContent, "archivos", "ORDENANZA_I_2_TEXTO.docx");

        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/ordenanzas", adminToken, form));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<OrdenanzaDetalleDto>();
        Assert.NotNull(created);
        Assert.Equal("ORDENANZA I - N° 2", created!.CodigoDigesto);
        Assert.Single(created.Documentos);
        Assert.Contains("Protección Ambiental", created.TextoCompleto);

        // Searchable immediately
        var search = await _client.GetFromJsonAsync<PagedResultDto<OrdenanzaResumenDto>>("/api/ordenanzas?q=Arbolado");
        Assert.NotNull(search);
        Assert.Contains(search!.Items, o => o.Id == created.Id);

        // Audit log recorded creation
        var audit = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/admin/auditoria", adminToken));
        var auditItems = await audit.Content.ReadFromJsonAsync<List<AuditoriaDto>>();
        Assert.NotNull(auditItems);
        Assert.Contains(auditItems!, a => a.Entidad == "ordenanzas" && a.Accion == "CREAR");
    }
}
