using System.Security.Claims;
using System.Text.Json;
using DigestoSanVicente.Api.Data;
using DigestoSanVicente.Api.Models;
using DigestoSanVicente.Api.Services;

namespace DigestoSanVicente.Api.Endpoints;

public static class AdminEndpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed record ArchivoMetaInput(string? TipoDocumento, string? Etiqueta);

    public static void MapAdminEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin");

        // Bloquea modificaciones si el usuario aún debe cambiar su contraseña inicial/temporal
        admin.AddEndpointFilter(async (context, next) =>
        {
            var method = context.HttpContext.Request.Method;
            if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
            {
                var mustChange = context.HttpContext.User.FindFirstValue("must_change_password");
                if (string.Equals(mustChange, "true", StringComparison.OrdinalIgnoreCase))
                {
                    return Results.Json(
                        new
                        {
                            error = "Debés cambiar tu contraseña inicial antes de realizar modificaciones en el sistema.",
                            code = "PASSWORD_CHANGE_REQUIRED"
                        },
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }
            return await next(context);
        });

        // ==================== DASHBOARD & AUDITORÍA ====================

        admin.MapGet("/dashboard", async (
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var resumen = await repo.GetResumenAsync(ct);
            var autoridades = await repo.GetAllAutoridadesAdminAsync(ct);
            var paginas = await repo.GetPaginasAsync(ct);
            var docsInst = await repo.GetDocumentosInstitucionalesAsync(ct);
            var boletines = await repo.GetBoletinesAsync(null, null, ct);
            var consolidaciones = await repo.GetConsolidacionesAsync(ct);
            var activeUsers = await authRepo.CountActiveUsersAsync(ct);

            return Results.Ok(new AdminDashboardDto(
                resumen.TotalRamas,
                resumen.TotalOrdenanzas,
                resumen.TotalDocumentos,
                autoridades.Count(a => a.Pendiente),
                paginas.Count(p => p.Pendiente),
                docsInst.Count(d => d.Pendiente),
                boletines.Count,
                consolidaciones.Count,
                activeUsers,
                resumen.ModoAlmacenamiento));
        }).RequireAuthorization("Authenticated");

        admin.MapGet("/auditoria", async (
            int? limit,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var logs = await authRepo.GetAuditLogAsync(limit ?? 100, ct);
            return Results.Ok(logs);
        }).RequireAuthorization("Authenticated");

        // ==================== USUARIOS (SOLO ADMIN) ====================

        admin.MapGet("/usuarios", async (IAuthRepository authRepo, CancellationToken ct) =>
            Results.Ok(await authRepo.GetAllUsersAsync(ct)))
            .RequireAuthorization("AdminOnly");

        admin.MapPost("/usuarios", async (
            CreateUserRequest request,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            PasswordHasherService hasher,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Trim().Length < 3)
            {
                return Results.BadRequest(new { error = "El nombre de usuario debe tener al menos 3 caracteres." });
            }
            if (string.IsNullOrWhiteSpace(request.NombreCompleto))
            {
                return Results.BadRequest(new { error = "El nombre completo es obligatorio." });
            }
            var (isValidPwd, pwdError) = hasher.ValidatePasswordStrength(request.Password, request.Username);
            if (!isValidPwd)
            {
                return Results.BadRequest(new { error = pwdError });
            }
            if (!Roles.IsValid(request.Rol))
            {
                return Results.BadRequest(new { error = "Rol inválido. Valores permitidos: Admin, Editor, Consulta." });
            }

            try
            {
                var hash = hasher.HashPassword(request.Password);
                var created = await authRepo.CreateUserAsync(request, hash, ct);
                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "CREAR",
                    "usuarios",
                    created.Id.ToString(),
                    $"Creó usuario '{created.Username}' con rol '{created.Rol}'",
                    ct);
                return Results.Created($"/api/admin/usuarios/{created.Id}", created);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        admin.MapPut("/usuarios/{id:int}", async (
            int id,
            UpdateUserRequest request,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.NombreCompleto))
            {
                return Results.BadRequest(new { error = "El nombre completo es obligatorio." });
            }
            if (!Roles.IsValid(request.Rol))
            {
                return Results.BadRequest(new { error = "Rol inválido. Valores permitidos: Admin, Editor, Consulta." });
            }

            var currentUserId = AuthEndpoints.GetUserId(principal);
            var existing = await authRepo.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound(new { error = "Usuario no encontrado." });

            var normalizedNewRole = Roles.Normalize(request.Rol);

            if (currentUserId == id && (!request.Activo || normalizedNewRole != Roles.Admin))
            {
                return Results.BadRequest(new { error = "No podés desactivar ni quitar el rol Admin de tu propia cuenta." });
            }

            if (existing.Rol == Roles.Admin && existing.Activo && (!request.Activo || normalizedNewRole != Roles.Admin))
            {
                int adminsCount = await authRepo.CountActiveAdminsAsync(ct);
                if (adminsCount <= 1)
                {
                    return Results.BadRequest(new { error = "Debe existir al menos un usuario Administrador activo en el sistema." });
                }
            }

            var updated = await authRepo.UpdateUserAsync(id, request, ct);
            if (updated is null) return Results.NotFound(new { error = "Usuario no encontrado." });

            await authRepo.LogAuditAsync(
                currentUserId,
                AuthEndpoints.GetUsername(principal),
                "EDITAR",
                "usuarios",
                id.ToString(),
                $"Actualizó usuario '{updated.Username}' (rol: {updated.Rol}, activo: {updated.Activo})",
                ct);

            return Results.Ok(updated);
        }).RequireAuthorization("AdminOnly");

        admin.MapPost("/usuarios/{id:int}/reset-password", async (
            int id,
            ResetPasswordRequest request,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            PasswordHasherService hasher,
            CancellationToken ct) =>
        {
            var existing = await authRepo.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound(new { error = "Usuario no encontrado." });

            var (isValidPwd, pwdError) = hasher.ValidatePasswordStrength(request.NewPassword, existing.Username);
            if (!isValidPwd)
            {
                return Results.BadRequest(new { error = pwdError });
            }

            var hash = hasher.HashPassword(request.NewPassword);
            await authRepo.UpdatePasswordAsync(id, hash, request.DebeCambiarPassword, ct);
            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "RESET_PASSWORD",
                "usuarios",
                id.ToString(),
                $"Restableció la contraseña de '{existing.Username}'",
                ct);

            return Results.Ok(new { message = "Contraseña restablecida correctamente." });
        }).RequireAuthorization("AdminOnly");

        admin.MapPost("/usuarios/{id:int}/desbloquear", async (
            int id,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var existing = await authRepo.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound(new { error = "Usuario no encontrado." });

            await authRepo.UnlockUserAsync(id, ct);
            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "DESBLOQUEAR",
                "usuarios",
                id.ToString(),
                $"Desbloqueó la cuenta de '{existing.Username}'",
                ct);

            return Results.Ok(new { message = $"Cuenta '{existing.Username}' desbloqueada correctamente." });
        }).RequireAuthorization("AdminOnly");

        admin.MapPost("/usuarios/{id:int}/revocar-sesiones", async (
            int id,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var existing = await authRepo.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound(new { error = "Usuario no encontrado." });

            await authRepo.RevokeSessionsAsync(id, ct);
            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "REVOCAR_SESIONES",
                "usuarios",
                id.ToString(),
                $"Revocó todas las sesiones activas de '{existing.Username}'",
                ct);

            return Results.Ok(new { message = $"Sesiones revocadas para '{existing.Username}'." });
        }).RequireAuthorization("AdminOnly");

        admin.MapDelete("/usuarios/{id:int}", async (
            int id,
            ClaimsPrincipal principal,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var currentUserId = AuthEndpoints.GetUserId(principal);
            if (currentUserId == id)
            {
                return Results.BadRequest(new { error = "No podés eliminar tu propio usuario." });
            }

            var existing = await authRepo.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound(new { error = "Usuario no encontrado." });

            if (existing.Rol == Roles.Admin && existing.Activo)
            {
                int adminsCount = await authRepo.CountActiveAdminsAsync(ct);
                if (adminsCount <= 1)
                {
                    return Results.BadRequest(new { error = "No se puede eliminar al último Administrador activo." });
                }
            }

            await authRepo.DeleteUserAsync(id, ct);
            await authRepo.LogAuditAsync(
                currentUserId,
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR",
                "usuarios",
                id.ToString(),
                $"Eliminó usuario '{existing.Username}'",
                ct);

            return Results.Ok(new { deleted = true });
        }).RequireAuthorization("AdminOnly");

        // ==================== AUTORIDADES ====================

        admin.MapGet("/autoridades", async (IDigestoRepository repo, CancellationToken ct) =>
            Results.Ok(await repo.GetAllAutoridadesAdminAsync(ct)))
            .RequireAuthorization("Authenticated");

        admin.MapPost("/autoridades", async (
            UpsertAutoridadRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Cargo))
            {
                return Results.BadRequest(new { error = "El cargo es obligatorio." });
            }

            try
            {
                var created = await repo.CreateAutoridadAsync(request, ct);
                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "CREAR",
                    "autoridades",
                    created.Id.ToString(),
                    $"Creó autoridad '{created.Cargo}' ({created.NombreCompleto ?? "Sin nombre"})",
                    ct);
                return Results.Created($"/api/admin/autoridades/{created.Id}", created);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPut("/autoridades/{id:int}", async (
            int id,
            UpsertAutoridadRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Cargo))
            {
                return Results.BadRequest(new { error = "El cargo es obligatorio." });
            }

            try
            {
                var updated = await repo.UpdateAutoridadAsync(id, request, ct);
                if (updated is null) return Results.NotFound(new { error = "Autoridad no encontrada." });

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "EDITAR",
                    "autoridades",
                    id.ToString(),
                    $"Actualizó autoridad '{updated.Cargo}' ({updated.NombreCompleto ?? "Pendiente"})",
                    ct);
                return Results.Ok(updated);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPost("/autoridades/{id:int}/foto", async (
            int id,
            HttpRequest httpRequest,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            if (!httpRequest.HasFormContentType)
            {
                return Results.BadRequest(new { error = "Se esperaba multipart/form-data con el campo 'foto'." });
            }

            var form = await httpRequest.ReadFormAsync(ct);
            var file = form.Files.GetFile("foto") ?? form.Files.FirstOrDefault();
            if (file is null) return Results.BadRequest(new { error = "Adjuntá una imagen." });

            try
            {
                var url = await storage.SaveInstitutionalFileAsync(file, "autoridades", imageOnly: true, ct);
                var updated = await repo.UpdateAutoridadFotoAsync(id, url, ct);
                if (updated is null)
                {
                    storage.MoveToTrashIfExists(url);
                    return Results.NotFound(new { error = "Autoridad no encontrada." });
                }

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "SUBIR_FOTO",
                    "autoridades",
                    id.ToString(),
                    $"Actualizó foto de '{updated.Cargo}'",
                    ct);
                return Results.Ok(updated);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapDelete("/autoridades/{id:int}", async (
            int id,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var deleted = await repo.DeleteAutoridadAsync(id, ct);
            if (!deleted) return Results.NotFound(new { error = "Autoridad no encontrada." });

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR",
                "autoridades",
                id.ToString(),
                $"Eliminó autoridad ID {id}",
                ct);
            return Results.Ok(new { deleted = true });
        }).RequireAuthorization("AdminOnly");

        // ==================== PÁGINAS INSTITUCIONALES (PRÓLOGO, RENUMERACIÓN, RESEÑA, METODOLOGÍA, ETC.) ====================

        admin.MapPost("/paginas", async (
            UpsertPaginaRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            HtmlSanitizerService sanitizer,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Slug) || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "El slug y el título son obligatorios." });
            }

            try
            {
                var sanitized = sanitizer.Sanitize(request.ContenidoHtml);
                var created = await repo.CreatePaginaAsync(request, sanitized, ct);
                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "CREAR",
                    "paginas_institucionales",
                    created.Slug,
                    $"Creó página '{created.Titulo}' ({created.Slug})",
                    ct);
                return Results.Created($"/api/institucional/paginas/{created.Slug}", created);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPut("/paginas/{slug}", async (
            string slug,
            UpsertPaginaRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            HtmlSanitizerService sanitizer,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "El título es obligatorio." });
            }

            var sanitized = sanitizer.Sanitize(request.ContenidoHtml);
            var updated = await repo.UpdatePaginaBySlugAsync(slug, request, sanitized, ct);
            if (updated is null) return Results.NotFound(new { error = "Página institucional no encontrada." });

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "EDITAR",
                "paginas_institucionales",
                updated.Slug,
                $"Editó página '{updated.Titulo}' (pendiente: {updated.Pendiente})",
                ct);
            return Results.Ok(updated);
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapDelete("/paginas/{slug}", async (
            string slug,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var deleted = await repo.DeletePaginaBySlugAsync(slug, ct);
            if (!deleted) return Results.NotFound(new { error = "Página institucional no encontrada." });

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR",
                "paginas_institucionales",
                slug,
                $"Eliminó página '{slug}'",
                ct);
            return Results.Ok(new { deleted = true });
        }).RequireAuthorization("AdminOnly");

        // ==================== DOCUMENTOS INSTITUCIONALES ====================

        admin.MapPost("/documentos-institucionales", async (
            UpsertDocumentoInstitucionalRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Categoria) || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "La categoría y el título son obligatorios." });
            }

            try
            {
                var created = await repo.CreateDocumentoInstitucionalAsync(request, ct);
                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "CREAR",
                    "documentos_institucionales",
                    created.Id.ToString(),
                    $"Creó documento institucional '{created.Titulo}'",
                    ct);
                return Results.Created($"/api/admin/documentos-institucionales/{created.Id}", created);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPut("/documentos-institucionales/{id:int}", async (
            int id,
            UpsertDocumentoInstitucionalRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Categoria) || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "La categoría y el título son obligatorios." });
            }

            try
            {
                var updated = await repo.UpdateDocumentoInstitucionalAsync(id, request, ct);
                if (updated is null) return Results.NotFound(new { error = "Documento institucional no encontrado." });

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "EDITAR",
                    "documentos_institucionales",
                    id.ToString(),
                    $"Editó documento institucional '{updated.Titulo}'",
                    ct);
                return Results.Ok(updated);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPost("/documentos-institucionales/{id:int}/archivo", async (
            int id,
            HttpRequest httpRequest,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            if (!httpRequest.HasFormContentType)
            {
                return Results.BadRequest(new { error = "Se esperaba multipart/form-data con el campo 'archivo'." });
            }

            var form = await httpRequest.ReadFormAsync(ct);
            var file = form.Files.GetFile("archivo") ?? form.Files.FirstOrDefault();
            if (file is null) return Results.BadRequest(new { error = "Adjuntá un archivo." });

            try
            {
                var url = await storage.SaveInstitutionalFileAsync(file, "documentos-institucionales", imageOnly: false, ct);
                var updated = await repo.UpdateDocumentoInstitucionalArchivoAsync(id, url, ct);
                if (updated is null)
                {
                    storage.MoveToTrashIfExists(url);
                    return Results.NotFound(new { error = "Documento institucional no encontrado." });
                }

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "SUBIR_ARCHIVO",
                    "documentos_institucionales",
                    id.ToString(),
                    $"Cargó archivo para '{updated.Titulo}'",
                    ct);
                return Results.Ok(updated);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapDelete("/documentos-institucionales/{id:int}", async (
            int id,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var deleted = await repo.DeleteDocumentoInstitucionalAsync(id, ct);
            if (!deleted) return Results.NotFound(new { error = "Documento institucional no encontrado." });

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR",
                "documentos_institucionales",
                id.ToString(),
                $"Eliminó documento institucional ID {id}",
                ct);
            return Results.Ok(new { deleted = true });
        }).RequireAuthorization("AdminOnly");

        // ==================== BOLETINES OFICIALES ====================

        admin.MapPost("/boletines", async (
            UpsertBoletinRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (request.Anio < 1950 || string.IsNullOrWhiteSpace(request.Numero) || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "Año, número y título del boletín son obligatorios." });
            }

            var created = await repo.CreateBoletinAsync(request, ct);
            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "CREAR",
                "boletines_oficiales",
                created.Id.ToString(),
                $"Creó Boletín N° {created.Numero} ({created.Anio})",
                ct);
            return Results.Created($"/api/admin/boletines/{created.Id}", created);
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPut("/boletines/{id:int}", async (
            int id,
            UpsertBoletinRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (request.Anio < 1950 || string.IsNullOrWhiteSpace(request.Numero) || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "Año, número y título del boletín son obligatorios." });
            }

            var updated = await repo.UpdateBoletinAsync(id, request, ct);
            if (updated is null) return Results.NotFound(new { error = "Boletín no encontrado." });

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "EDITAR",
                "boletines_oficiales",
                id.ToString(),
                $"Editó Boletín N° {updated.Numero} ({updated.Anio})",
                ct);
            return Results.Ok(updated);
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPost("/boletines/{id:int}/archivo", async (
            int id,
            HttpRequest httpRequest,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            if (!httpRequest.HasFormContentType)
            {
                return Results.BadRequest(new { error = "Se esperaba multipart/form-data con el campo 'archivo'." });
            }

            var form = await httpRequest.ReadFormAsync(ct);
            var file = form.Files.GetFile("archivo") ?? form.Files.FirstOrDefault();
            if (file is null) return Results.BadRequest(new { error = "Adjuntá un archivo." });

            try
            {
                var url = await storage.SaveInstitutionalFileAsync(file, "boletines", imageOnly: false, ct);
                var updated = await repo.UpdateBoletinArchivoAsync(id, url, ct);
                if (updated is null)
                {
                    storage.MoveToTrashIfExists(url);
                    return Results.NotFound(new { error = "Boletín no encontrado." });
                }

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "SUBIR_ARCHIVO",
                    "boletines_oficiales",
                    id.ToString(),
                    $"Cargó archivo para Boletín N° {updated.Numero}",
                    ct);
                return Results.Ok(updated);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapDelete("/boletines/{id:int}", async (
            int id,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var deleted = await repo.DeleteBoletinAsync(id, ct);
            if (!deleted) return Results.NotFound(new { error = "Boletín no encontrado." });

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR",
                "boletines_oficiales",
                id.ToString(),
                $"Eliminó Boletín ID {id}",
                ct);
            return Results.Ok(new { deleted = true });
        }).RequireAuthorization("AdminOnly");

        // ==================== CONSOLIDACIONES ====================

        admin.MapPost("/consolidaciones", async (
            UpsertConsolidacionRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.NumeroEdicion) || request.Anio < 1950 || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "Edición, año y título son obligatorios." });
            }

            try
            {
                var created = await repo.CreateConsolidacionAsync(request, ct);
                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "CREAR",
                    "consolidaciones",
                    created.Id.ToString(),
                    $"Creó consolidación '{created.NumeroEdicion} ({created.Anio})'",
                    ct);
                return Results.Created($"/api/admin/consolidaciones/{created.Id}", created);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPut("/consolidaciones/{id:int}", async (
            int id,
            UpsertConsolidacionRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.NumeroEdicion) || request.Anio < 1950 || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "Edición, año y título son obligatorios." });
            }

            try
            {
                var updated = await repo.UpdateConsolidacionAsync(id, request, ct);
                if (updated is null) return Results.NotFound(new { error = "Consolidación no encontrada." });

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "EDITAR",
                    "consolidaciones",
                    id.ToString(),
                    $"Editó consolidación '{updated.NumeroEdicion} ({updated.Anio})'",
                    ct);
                return Results.Ok(updated);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPost("/consolidaciones/{id:int}/archivo", async (
            int id,
            HttpRequest httpRequest,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            if (!httpRequest.HasFormContentType)
            {
                return Results.BadRequest(new { error = "Se esperaba multipart/form-data con el campo 'archivo'." });
            }

            var form = await httpRequest.ReadFormAsync(ct);
            var file = form.Files.GetFile("archivo") ?? form.Files.FirstOrDefault();
            if (file is null) return Results.BadRequest(new { error = "Adjuntá un archivo." });

            try
            {
                var url = await storage.SaveInstitutionalFileAsync(file, "consolidaciones", imageOnly: false, ct);
                var updated = await repo.UpdateConsolidacionArchivoAsync(id, url, ct);
                if (updated is null)
                {
                    storage.MoveToTrashIfExists(url);
                    return Results.NotFound(new { error = "Consolidación no encontrada." });
                }

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "SUBIR_ARCHIVO",
                    "consolidaciones",
                    id.ToString(),
                    $"Cargó archivo para consolidación '{updated.NumeroEdicion}'",
                    ct);
                return Results.Ok(updated);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapDelete("/consolidaciones/{id:int}", async (
            int id,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var deleted = await repo.DeleteConsolidacionAsync(id, ct);
            if (!deleted) return Results.NotFound(new { error = "Consolidación no encontrada." });

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR",
                "consolidaciones",
                id.ToString(),
                $"Eliminó consolidación ID {id}",
                ct);
            return Results.Ok(new { deleted = true });
        }).RequireAuthorization("AdminOnly");

        // ==================== RAMAS (SOLO ADMIN) ====================

        admin.MapPost("/ramas", async (
            UpsertRamaRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.NumeroRomano) || string.IsNullOrWhiteSpace(request.Nombre) || string.IsNullOrWhiteSpace(request.CarpetaOrigen))
            {
                return Results.BadRequest(new { error = "Número romano, nombre y carpeta origen son obligatorios." });
            }

            try
            {
                storage.EnsureRamaDirectoryExists(request.CarpetaOrigen.Trim());
                var created = await repo.CreateRamaAsync(request, ct);
                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "CREAR",
                    "ramas",
                    created.Id.ToString(),
                    $"Creó rama {created.NumeroRomano} ({created.Nombre})",
                    ct);
                return Results.Created($"/api/ramas", created);
            }
            catch (Exception ex) when (ex is ConflictException or InvalidOperationException)
            {
                return ex is ConflictException
                    ? Results.Conflict(new { error = ex.Message })
                    : Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        admin.MapPut("/ramas/{id:int}", async (
            int id,
            UpsertRamaRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.NumeroRomano) || string.IsNullOrWhiteSpace(request.Nombre) || string.IsNullOrWhiteSpace(request.CarpetaOrigen))
            {
                return Results.BadRequest(new { error = "Número romano, nombre y carpeta origen son obligatorios." });
            }

            try
            {
                var updated = await repo.UpdateRamaAsync(id, request, ct);
                if (updated is null) return Results.NotFound(new { error = "Rama no encontrada." });

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "EDITAR",
                    "ramas",
                    id.ToString(),
                    $"Editó rama {updated.NumeroRomano} ({updated.Nombre})",
                    ct);
                return Results.Ok(updated);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        // ==================== ORDENANZAS ====================

        admin.MapGet("/ordenanzas/siguiente-numero/{ramaId:int}", async (
            int ramaId,
            IDigestoRepository repo,
            CancellationToken ct) =>
        {
            var rama = await repo.GetRamaByIdAsync(ramaId, ct);
            if (rama is null) return Results.NotFound(new { error = "Rama no encontrada." });
            var nextNum = await repo.GetNextOrdenanzaNumeroAsync(ramaId, ct);
            return Results.Ok(new
            {
                ramaId,
                ramaRomano = rama.NumeroRomano,
                siguienteNumero = nextNum,
                codigoSugerido = $"ORDENANZA {rama.NumeroRomano} - N° {nextNum}"
            });
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPost("/ordenanzas", async (
            HttpRequest httpRequest,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            CreateOrdenanzaRequest? metadata = null;
            IFormFileCollection? formFiles = null;
            List<ArchivoMetaInput> archivosMeta = [];

            if (httpRequest.HasFormContentType)
            {
                var form = await httpRequest.ReadFormAsync(ct);
                var metaRaw = form["metadata"].FirstOrDefault();
                if (string.IsNullOrWhiteSpace(metaRaw))
                {
                    return Results.BadRequest(new { error = "Falta el campo 'metadata' con los datos de la ordenanza." });
                }

                try
                {
                    metadata = JsonSerializer.Deserialize<CreateOrdenanzaRequest>(metaRaw, JsonOpts);
                }
                catch
                {
                    return Results.BadRequest(new { error = "Formato JSON inválido en 'metadata'." });
                }

                var metaListRaw = form["archivosMeta"].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(metaListRaw))
                {
                    try
                    {
                        archivosMeta = JsonSerializer.Deserialize<List<ArchivoMetaInput>>(metaListRaw, JsonOpts) ?? [];
                    }
                    catch
                    {
                        archivosMeta = [];
                    }
                }

                formFiles = form.Files;
            }
            else
            {
                try
                {
                    metadata = await JsonSerializer.DeserializeAsync<CreateOrdenanzaRequest>(httpRequest.Body, JsonOpts, ct);
                }
                catch
                {
                    return Results.BadRequest(new { error = "Cuerpo JSON inválido." });
                }
            }

            if (metadata is null || metadata.RamaId <= 0 || string.IsNullOrWhiteSpace(metadata.Titulo))
            {
                return Results.BadRequest(new { error = "La rama jurídica y el título son obligatorios." });
            }

            var rama = await repo.GetRamaByIdAsync(metadata.RamaId, ct);
            if (rama is null)
            {
                return Results.BadRequest(new { error = "La rama jurídica seleccionada no existe." });
            }

            int numero = metadata.Numero ?? await repo.GetNextOrdenanzaNumeroAsync(metadata.RamaId, ct);
            if (numero <= 0)
            {
                return Results.BadRequest(new { error = "El número de ordenanza debe ser mayor a cero." });
            }

            var savedDocs = new List<NewOrdenanzaDocumentoInput>();
            try
            {
                var carpetaRelativa = storage.ResolveOrdenanzaRelativeFolder(rama.CarpetaOrigen, rama.NumeroRomano, numero);

                if (formFiles is not null && formFiles.Count > 0)
                {
                    for (int i = 0; i < formFiles.Count; i++)
                    {
                        var file = formFiles[i];
                        var meta = i < archivosMeta.Count ? archivosMeta[i] : null;
                        var saved = await storage.SaveOrdenanzaFileAsync(
                            rama.CarpetaOrigen,
                            rama.NumeroRomano,
                            numero,
                            file,
                            meta?.TipoDocumento,
                            meta?.Etiqueta,
                            ct: ct);
                        savedDocs.Add(saved);
                    }

                    // Ensure exactly one principal document if any were uploaded
                    if (savedDocs.Count > 0 && !savedDocs.Any(d => d.EsPrincipal))
                    {
                        var first = savedDocs[0];
                        savedDocs[0] = first with { EsPrincipal = true };
                    }
                }

                var created = await repo.CreateOrdenanzaAsync(
                    metadata with { Numero = numero },
                    carpetaRelativa,
                    savedDocs,
                    ct);

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "CREAR",
                    "ordenanzas",
                    created.Id.ToString(),
                    $"Subió {created.CodigoDigesto} - '{created.Titulo}' ({created.Documentos.Count} documento/s)",
                    ct);

                return Results.Created($"/api/ordenanzas/{created.Id}", created);
            }
            catch (ConflictException ex)
            {
                foreach (var d in savedDocs) storage.MoveToTrashIfExists(d.RutaRelativa);
                return Results.Conflict(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                foreach (var d in savedDocs) storage.MoveToTrashIfExists(d.RutaRelativa);
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPut("/ordenanzas/{id:int}", async (
            int id,
            UpdateOrdenanzaRequest request,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            if (request.RamaId <= 0 || request.Numero <= 0 || string.IsNullOrWhiteSpace(request.Titulo))
            {
                return Results.BadRequest(new { error = "Rama, número y título son obligatorios." });
            }

            try
            {
                var updated = await repo.UpdateOrdenanzaAsync(id, request, ct);
                if (updated is null) return Results.NotFound(new { error = "Ordenanza no encontrada." });

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "EDITAR",
                    "ordenanzas",
                    id.ToString(),
                    $"Editó metadatos de {updated.CodigoDigesto}",
                    ct);
                return Results.Ok(updated);
            }
            catch (ConflictException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapPost("/ordenanzas/{id:int}/documentos", async (
            int id,
            HttpRequest httpRequest,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            if (!httpRequest.HasFormContentType)
            {
                return Results.BadRequest(new { error = "Se esperaba multipart/form-data con el campo 'archivo'." });
            }

            var ord = await repo.GetOrdenanzaByIdAsync(id, ct);
            if (ord is null) return Results.NotFound(new { error = "Ordenanza no encontrada." });

            var rama = await repo.GetRamaByIdAsync(ord.RamaId, ct);
            if (rama is null) return Results.NotFound(new { error = "Rama jurídica no encontrada." });

            var form = await httpRequest.ReadFormAsync(ct);
            var file = form.Files.GetFile("archivo") ?? form.Files.FirstOrDefault();
            if (file is null) return Results.BadRequest(new { error = "Adjuntá un archivo válido." });

            var tipoDoc = form["tipoDocumento"].FirstOrDefault();
            var etiqueta = form["etiqueta"].FirstOrDefault();

            NewOrdenanzaDocumentoInput? saved = null;
            try
            {
                saved = await storage.SaveOrdenanzaFileAsync(
                    rama.CarpetaOrigen,
                    rama.NumeroRomano,
                    ord.Numero,
                    file,
                    tipoDoc,
                    etiqueta,
                    ct: ct);

                var updated = await repo.AddOrdenanzaDocumentoAsync(id, saved, ct);
                if (updated is null)
                {
                    storage.MoveToTrashIfExists(saved.RutaRelativa);
                    return Results.NotFound(new { error = "Ordenanza no encontrada." });
                }

                await authRepo.LogAuditAsync(
                    AuthEndpoints.GetUserId(principal),
                    AuthEndpoints.GetUsername(principal),
                    "ADJUNTAR_DOCUMENTO",
                    "ordenanzas",
                    id.ToString(),
                    $"Adjuntó '{saved.NombreArchivo}' ({saved.Etiqueta}) a {ord.CodigoDigesto}",
                    ct);
                return Results.Ok(updated);
            }
            catch (InvalidOperationException ex)
            {
                if (saved is not null) storage.MoveToTrashIfExists(saved.RutaRelativa);
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("EditorOrAdmin");

        admin.MapDelete("/ordenanzas/{id:int}/documentos/{docId:int}", async (
            int id,
            int docId,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            var (deleted, rutaRelativa) = await repo.DeleteOrdenanzaDocumentoAsync(id, docId, ct);
            if (!deleted) return Results.NotFound(new { error = "Documento de ordenanza no encontrado." });

            storage.MoveToTrashIfExists(rutaRelativa);

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR_DOCUMENTO",
                "ordenanzas",
                id.ToString(),
                $"Eliminó documento ID {docId} ({rutaRelativa})",
                ct);
            return Results.Ok(await repo.GetOrdenanzaByIdAsync(id, ct));
        }).RequireAuthorization("AdminOnly");

        admin.MapDelete("/ordenanzas/{id:int}", async (
            int id,
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            FileStorageService storage,
            CancellationToken ct) =>
        {
            var existing = await repo.GetOrdenanzaByIdAsync(id, ct);
            if (existing is null) return Results.NotFound(new { error = "Ordenanza no encontrada." });

            var (deleted, rutas) = await repo.DeleteOrdenanzaAsync(id, ct);
            if (!deleted) return Results.NotFound(new { error = "Ordenanza no encontrada." });

            foreach (var r in rutas)
            {
                storage.MoveToTrashIfExists(r);
            }

            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "ELIMINAR",
                "ordenanzas",
                id.ToString(),
                $"Eliminó {existing.CodigoDigesto} - '{existing.Titulo}'",
                ct);
            return Results.Ok(new { deleted = true });
        }).RequireAuthorization("AdminOnly");

        // ==================== REINDEXACIÓN (SOLO ADMIN) ====================

        admin.MapPost("/reindex", async (
            ClaimsPrincipal principal,
            IDigestoRepository repo,
            IAuthRepository authRepo,
            CancellationToken ct) =>
        {
            var stats = await repo.ReindexAsync(ct);
            await authRepo.LogAuditAsync(
                AuthEndpoints.GetUserId(principal),
                AuthEndpoints.GetUsername(principal),
                "REINDEX",
                "digesto",
                null,
                $"Reindexación completada: {stats.Ramas} ramas, {stats.Ordenanzas} ordenanzas, {stats.Documentos} documentos",
                ct);

            return Results.Ok(new
            {
                status = "reindexed",
                storageMode = repo.StorageMode,
                ramas = stats.Ramas,
                ordenanzas = stats.Ordenanzas,
                documentos = stats.Documentos
            });
        }).RequireAuthorization("AdminOnly");
    }
}
