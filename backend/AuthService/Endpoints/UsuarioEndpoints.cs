using System.Security.Claims;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

/// <summary>
/// Endpoints e validações para gerenciamento de usuários (/api/usuarios) com isolamento multi-tenant.
/// </summary>
public static class UsuarioEndpoints
{
    private sealed record EmpresaAlvoRow(Guid IdEmpresa, string NmApelidoEmpresa, bool IsActiveEmpresa);
    private sealed record EmpresaTokenRow(Guid IdEmpresa, string NmApelidoEmpresa);
    private sealed record UsuarioInsertedRow(
        Guid IdUsuario,
        Guid IdEmpresa,
        string NmUsuario,
        string DsEmailUsuario,
        string NrDdiUsuario,
        string NrDddUsuario,
        string NrTelefoneMovelUsuario,
        string DsRoleUsuario,
        bool IsActiveUsuario
    );
    private sealed record UsuarioUpdatedRow(
        Guid IdUsuario,
        Guid IdEmpresa,
        string NmUsuario,
        string DsEmailUsuario,
        string NrDdiUsuario,
        string NrDddUsuario,
        string NrTelefoneMovelUsuario,
        string DsRoleUsuario,
        bool IsActiveUsuario
    );
    private sealed record UsuarioDeleteTargetRow(
        Guid IdUsuario,
        Guid IdEmpresa,
        string? DsRoleUsuario
    );

    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "superadmin",
        "admin",
        "master",
        "user"
    };

    /// <summary>
    /// Registra as rotas de listagem, criação, atualização e exclusão de usuários.
    /// </summary>
    public static IEndpointRouteBuilder MapUsuarioEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/usuarios")
            .WithTags("Usuários")
            .RequireAuthorization("AdminPolicy");

        // GET /api/usuarios — lista todos os usuários para SuperAdmin ou apenas os da empresa do token JWT.
        group.MapGet("/", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string sqlAll = """
                SELECT
                    u.id_usuario                      AS IdUsuario,
                    u.id_empresa                      AS IdEmpresa,
                    COALESCE(e.nm_apelido_empresa, '') AS NmApelidoEmpresa,
                    u.nm_usuario                      AS NmUsuario,
                    u.ds_email_usuario                AS DsEmailUsuario,
                    COALESCE(u.nr_ddi_usuario, '')    AS NrDdiUsuario,
                    COALESCE(u.nr_ddd_usuario, '')    AS NrDddUsuario,
                    COALESCE(u.nr_telefone_movel_usuario, '') AS NrTelefoneMovelUsuario,
                    u.ds_role_usuario                 AS DsRoleUsuario,
                    u.is_active_usuario               AS IsActiveUsuario
                FROM tb_usuarios u
                LEFT JOIN tb_empresas e ON e.id_empresa = u.id_empresa
                ORDER BY e.nm_apelido_empresa ASC NULLS LAST, u.nm_usuario ASC;
                """;

            const string sqlByTenant = """
                SELECT
                    u.id_usuario                      AS IdUsuario,
                    u.id_empresa                      AS IdEmpresa,
                    COALESCE(e.nm_apelido_empresa, '') AS NmApelidoEmpresa,
                    u.nm_usuario                      AS NmUsuario,
                    u.ds_email_usuario                AS DsEmailUsuario,
                    COALESCE(u.nr_ddi_usuario, '')    AS NrDdiUsuario,
                    COALESCE(u.nr_ddd_usuario, '')    AS NrDddUsuario,
                    COALESCE(u.nr_telefone_movel_usuario, '') AS NrTelefoneMovelUsuario,
                    u.ds_role_usuario                 AS DsRoleUsuario,
                    u.is_active_usuario               AS IsActiveUsuario
                FROM tb_usuarios u
                LEFT JOIN tb_empresas e ON e.id_empresa = u.id_empresa
                WHERE u.id_empresa = @IdEmpresa
                ORDER BY u.nm_usuario ASC;
                """;

            var usuarios = isSuperAdmin
                ? await conn.QueryAsync<UsuarioResponse>(sqlAll)
                : await conn.QueryAsync<UsuarioResponse>(sqlByTenant, new { IdEmpresa = idEmpresa });

            return Results.Ok(usuarios);
        })
        .WithSummary("Lista todos os usuários para SuperAdmin ou apenas os usuários da empresa do token JWT")
        .Produces<IEnumerable<UsuarioResponse>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        // POST /api/usuarios — cadastra um novo usuário com validação obrigatória de DDI, DDD e telefone móvel.
        group.MapPost("/", async (
            [FromBody] UsuarioCreateRequest req,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var (validationError, normalizedRole, cleanDdi, cleanDdd, cleanTelefone) = ValidateUsuarioFields(
                req.NmUsuario,
                req.DsEmailUsuario,
                req.NrDdiUsuario,
                req.NrDddUsuario,
                req.NrTelefoneMovelUsuario,
                req.DsRoleUsuario);

            if (validationError is not null)
                return Results.BadRequest(new { error = validationError });

            if (normalizedRole == "superadmin" && !user.IsSuperAdmin())
                return Results.Forbid();

            if (string.IsNullOrWhiteSpace(req.DsPasswordUsuario))
                return Results.BadRequest(new { error = "Senha é obrigatória no cadastro de usuário." });

            var apelidoSolicitado = req.NmApelidoEmpresa?.Trim().ToLowerInvariant();
            Guid targetEmpresaId;
            string targetApelidoEmpresa;

            await using var conn = await db.OpenConnectionAsync(ct);

            if (!string.IsNullOrWhiteSpace(apelidoSolicitado))
            {
                const string empresaSql = """
                    SELECT
                        id_empresa         AS IdEmpresa,
                        nm_apelido_empresa AS NmApelidoEmpresa,
                        is_active_empresa  AS IsActiveEmpresa
                    FROM tb_empresas
                    WHERE LOWER(nm_apelido_empresa) = @Apelido
                    LIMIT 1;
                    """;

                var empresaRow = await conn.QueryFirstOrDefaultAsync<EmpresaAlvoRow>(
                    empresaSql,
                    new { Apelido = apelidoSolicitado });

                if (empresaRow is null)
                    return Results.BadRequest(new { error = "Empresa informada não encontrada." });

                if (!empresaRow.IsActiveEmpresa)
                    return Results.BadRequest(new { error = "Empresa informada está inativa." });

                if (empresaRow.IdEmpresa != idEmpresa && !user.IsSuperAdmin())
                    return Results.Forbid();

                targetEmpresaId = empresaRow.IdEmpresa;
                targetApelidoEmpresa = empresaRow.NmApelidoEmpresa;
            }
            else
            {
                const string tokenEmpresaSql = """
                    SELECT
                        id_empresa         AS IdEmpresa,
                        nm_apelido_empresa AS NmApelidoEmpresa
                    FROM tb_empresas
                    WHERE id_empresa = @IdEmpresa
                    LIMIT 1;
                    """;

                var currentEmpresa = await conn.QueryFirstOrDefaultAsync<EmpresaTokenRow>(
                    tokenEmpresaSql,
                    new { IdEmpresa = idEmpresa });

                if (currentEmpresa is null)
                    return Results.BadRequest(new { error = "Empresa do token não encontrada." });

                targetEmpresaId = currentEmpresa.IdEmpresa;
                targetApelidoEmpresa = currentEmpresa.NmApelidoEmpresa;
            }

            var nmUsuario = req.NmUsuario!.Trim();
            var dsEmail = req.DsEmailUsuario!.Trim().ToLowerInvariant();
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(req.DsPasswordUsuario, workFactor: 11);

            const string duplicateSql = """
                SELECT 1
                FROM tb_usuarios
                WHERE LOWER(ds_email_usuario) = LOWER(@DsEmailUsuario)
                LIMIT 1;
                """;

            var exists = await conn.ExecuteScalarAsync<int?>(duplicateSql, new
            {
                DsEmailUsuario = dsEmail
            });

            if (exists.HasValue)
                return Results.Conflict(new { error = "Já existe um usuário cadastrado com este e-mail." });

            var idUsuario = Guid.NewGuid();

            const string insertSql = """
                INSERT INTO tb_usuarios (
                    id_usuario,
                    id_empresa,
                    nm_usuario,
                    ds_email_usuario,
                    nr_ddi_usuario,
                    nr_ddd_usuario,
                    nr_telefone_movel_usuario,
                    ds_password_usuario,
                    ds_role_usuario,
                    is_active_usuario
                )
                VALUES (
                    @IdUsuario,
                    @IdEmpresa,
                    @NmUsuario,
                    @DsEmailUsuario,
                    @NrDdiUsuario,
                    @NrDddUsuario,
                    @NrTelefoneMovelUsuario,
                    @DsPasswordUsuario,
                    @DsRoleUsuario,
                    @IsActiveUsuario
                )
                RETURNING
                    id_usuario                AS IdUsuario,
                    id_empresa                AS IdEmpresa,
                    nm_usuario                AS NmUsuario,
                    ds_email_usuario          AS DsEmailUsuario,
                    nr_ddi_usuario            AS NrDdiUsuario,
                    nr_ddd_usuario            AS NrDddUsuario,
                    nr_telefone_movel_usuario AS NrTelefoneMovelUsuario,
                    ds_role_usuario           AS DsRoleUsuario,
                    is_active_usuario         AS IsActiveUsuario;
                """;

            var insertedRow = await conn.QuerySingleAsync<UsuarioInsertedRow>(insertSql, new
            {
                IdUsuario = idUsuario,
                IdEmpresa = targetEmpresaId,
                NmUsuario = nmUsuario,
                DsEmailUsuario = dsEmail,
                NrDdiUsuario = cleanDdi,
                NrDddUsuario = cleanDdd,
                NrTelefoneMovelUsuario = cleanTelefone,
                DsPasswordUsuario = passwordHash,
                DsRoleUsuario = normalizedRole,
                req.IsActiveUsuario
            });

            var created = new UsuarioResponse(
                IdUsuario: insertedRow.IdUsuario,
                IdEmpresa: insertedRow.IdEmpresa,
                NmApelidoEmpresa: targetApelidoEmpresa,
                NmUsuario: insertedRow.NmUsuario,
                DsEmailUsuario: insertedRow.DsEmailUsuario,
                NrDdiUsuario: insertedRow.NrDdiUsuario,
                NrDddUsuario: insertedRow.NrDddUsuario,
                NrTelefoneMovelUsuario: insertedRow.NrTelefoneMovelUsuario,
                DsRoleUsuario: insertedRow.DsRoleUsuario,
                IsActiveUsuario: insertedRow.IsActiveUsuario
            );

            return Results.Created($"/api/usuarios/{created.IdUsuario}", created);
        })
        .WithSummary("Cadastra um usuário na empresa selecionada ou na empresa do token JWT")
        .Produces<UsuarioResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status409Conflict);

        // PUT /api/usuarios/{id:guid} — atualiza dados cadastrais e DDI/DDD/telefone móvel do usuário.
        group.MapPut("/{id:guid}", async (
            Guid id,
            [FromBody] UsuarioUpdateRequest req,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var (validationError, normalizedRole, cleanDdi, cleanDdd, cleanTelefone) = ValidateUsuarioFields(
                req.NmUsuario,
                req.DsEmailUsuario,
                req.NrDdiUsuario,
                req.NrDddUsuario,
                req.NrTelefoneMovelUsuario,
                req.DsRoleUsuario);

            if (validationError is not null)
                return Results.BadRequest(new { error = validationError });

            if (normalizedRole == "superadmin" && !user.IsSuperAdmin())
                return Results.Forbid();

            var isSuperAdmin = user.IsSuperAdmin();
            var nmUsuario = req.NmUsuario!.Trim();
            var dsEmail = req.DsEmailUsuario!.Trim().ToLowerInvariant();
            var newPasswordHash = string.IsNullOrWhiteSpace(req.DsPasswordUsuario)
                ? null
                : BCrypt.Net.BCrypt.HashPassword(req.DsPasswordUsuario, workFactor: 11);

            await using var conn = await db.OpenConnectionAsync(ct);

            const string currentRoleSql = """
                SELECT ds_role_usuario
                FROM tb_usuarios
                WHERE id_usuario = @IdUsuario
                  AND (@IsSuperAdmin OR id_empresa = @IdEmpresa)
                LIMIT 1;
                """;

            var currentRole = await conn.ExecuteScalarAsync<string?>(currentRoleSql, new
            {
                IdUsuario = id,
                IsSuperAdmin = isSuperAdmin,
                IdEmpresa = idEmpresa
            });

            if (currentRole is null)
                return Results.NotFound(new { error = "Usuário não encontrado." });

            if (string.Equals(currentRole.Trim(), "superadmin", StringComparison.OrdinalIgnoreCase) && !isSuperAdmin)
                return Results.Forbid();

            const string duplicateSql = """
                SELECT 1
                FROM tb_usuarios
                WHERE LOWER(ds_email_usuario) = LOWER(@DsEmailUsuario)
                  AND id_usuario <> @IdUsuario
                LIMIT 1;
                """;

            var duplicate = await conn.ExecuteScalarAsync<int?>(duplicateSql, new
            {
                IdUsuario = id,
                DsEmailUsuario = dsEmail
            });

            if (duplicate.HasValue)
                return Results.Conflict(new { error = "Já existe outro usuário cadastrado com este e-mail." });

            const string updateSql = """
                UPDATE tb_usuarios
                SET
                    nm_usuario                = @NmUsuario,
                    ds_email_usuario          = @DsEmailUsuario,
                    nr_ddi_usuario            = @NrDdiUsuario,
                    nr_ddd_usuario            = @NrDddUsuario,
                    nr_telefone_movel_usuario = @NrTelefoneMovelUsuario,
                    ds_password_usuario       = COALESCE(@DsPasswordUsuario, ds_password_usuario),
                    ds_role_usuario           = @DsRoleUsuario,
                    is_active_usuario         = @IsActiveUsuario
                WHERE id_usuario = @IdUsuario
                  AND (@IsSuperAdmin OR id_empresa = @IdEmpresa)
                RETURNING
                    id_usuario                AS IdUsuario,
                    id_empresa                AS IdEmpresa,
                    nm_usuario                AS NmUsuario,
                    ds_email_usuario          AS DsEmailUsuario,
                    nr_ddi_usuario            AS NrDdiUsuario,
                    nr_ddd_usuario            AS NrDddUsuario,
                    nr_telefone_movel_usuario AS NrTelefoneMovelUsuario,
                    ds_role_usuario           AS DsRoleUsuario,
                    is_active_usuario         AS IsActiveUsuario;
                """;

            var updatedRow = await conn.QueryFirstOrDefaultAsync<UsuarioUpdatedRow>(updateSql, new
            {
                IdUsuario = id,
                IsSuperAdmin = isSuperAdmin,
                IdEmpresa = idEmpresa,
                NmUsuario = nmUsuario,
                DsEmailUsuario = dsEmail,
                NrDdiUsuario = cleanDdi,
                NrDddUsuario = cleanDdd,
                NrTelefoneMovelUsuario = cleanTelefone,
                DsPasswordUsuario = newPasswordHash,
                DsRoleUsuario = normalizedRole,
                req.IsActiveUsuario
            });

            if (updatedRow is null)
                return Results.NotFound(new { error = "Usuário não encontrado." });

            const string apelidoSql = """
                SELECT COALESCE(nm_apelido_empresa, '')
                FROM tb_empresas
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var nmApelidoEmpresa = await conn.ExecuteScalarAsync<string>(
                apelidoSql,
                new { IdEmpresa = updatedRow.IdEmpresa }) ?? string.Empty;

            var updated = new UsuarioResponse(
                IdUsuario: updatedRow.IdUsuario,
                IdEmpresa: updatedRow.IdEmpresa,
                NmApelidoEmpresa: nmApelidoEmpresa,
                NmUsuario: updatedRow.NmUsuario,
                DsEmailUsuario: updatedRow.DsEmailUsuario,
                NrDdiUsuario: updatedRow.NrDdiUsuario,
                NrDddUsuario: updatedRow.NrDddUsuario,
                NrTelefoneMovelUsuario: updatedRow.NrTelefoneMovelUsuario,
                DsRoleUsuario: updatedRow.DsRoleUsuario,
                IsActiveUsuario: updatedRow.IsActiveUsuario
            );

            return Results.Ok(updated);
        })
        .WithSummary("Atualiza um usuário da empresa do token JWT (ou de qualquer empresa para SuperAdmin)")
        .Produces<UsuarioResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        // DELETE /api/usuarios/{id:guid} — exclui um usuário respeitando o tenant, permissões e bloqueio de autoexclusão.
        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();

            if (user.TryGetUsuarioId(out var currentUsuarioId) && currentUsuarioId == id)
            {
                return Results.Conflict(new
                {
                    error = "Não é possível excluir o usuário da sessão atual."
                });
            }

            await using var conn = await db.OpenConnectionAsync(ct);

            const string selectTargetSql = """
                SELECT
                    id_usuario      AS IdUsuario,
                    id_empresa      AS IdEmpresa,
                    ds_role_usuario AS DsRoleUsuario
                FROM tb_usuarios
                WHERE id_usuario = @IdUsuario
                  AND (@IsSuperAdmin OR id_empresa = @IdEmpresa)
                LIMIT 1;
                """;

            var target = await conn.QueryFirstOrDefaultAsync<UsuarioDeleteTargetRow>(
                selectTargetSql,
                new
                {
                    IdUsuario = id,
                    IsSuperAdmin = isSuperAdmin,
                    IdEmpresa = idEmpresa
                });

            if (target is null)
                return Results.NotFound(new { error = "Usuário não encontrado." });

            if (string.Equals(target.DsRoleUsuario?.Trim(), "superadmin", StringComparison.OrdinalIgnoreCase) && !isSuperAdmin)
                return Results.Forbid();

            try
            {
                const string deleteSql = """
                    DELETE FROM tb_usuarios
                    WHERE id_usuario = @IdUsuario
                      AND (@IsSuperAdmin OR id_empresa = @IdEmpresa)
                    RETURNING id_usuario;
                    """;

                var deletedId = await conn.ExecuteScalarAsync<Guid?>(deleteSql, new
                {
                    IdUsuario = id,
                    IsSuperAdmin = isSuperAdmin,
                    IdEmpresa = idEmpresa
                });

                return deletedId is null
                    ? Results.NotFound(new { error = "Usuário não encontrado." })
                    : Results.Ok(new { deleted = true, id_usuario = deletedId.Value });
            }
            catch (System.Data.Common.DbException ex) when (ex.SqlState == "23503")
            {
                return Results.Conflict(new
                {
                    error = "Não é possível excluir o usuário porque existem registros vinculados a ele."
                });
            }
        })
        .WithSummary("Exclui um usuário da empresa do token JWT (ou de qualquer empresa para SuperAdmin)")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        return app;
    }

    /// <summary>
    /// Valida e normaliza nome, e-mail, DDI, DDD, telefone móvel e perfil do usuário.
    /// </summary>
    private static (
        string? Error,
        string NormalizedRole,
        string CleanDdi,
        string CleanDdd,
        string CleanTelefone
    ) ValidateUsuarioFields(
        string? nmUsuario,
        string? dsEmailUsuario,
        string? nrDdiUsuario,
        string? nrDddUsuario,
        string? nrTelefoneMovelUsuario,
        string? dsRoleUsuario)
    {
        if (string.IsNullOrWhiteSpace(nmUsuario))
            return ("Nome do usuário é obrigatório.", string.Empty, string.Empty, string.Empty, string.Empty);

        if (string.IsNullOrWhiteSpace(dsEmailUsuario) || !dsEmailUsuario.Contains('@'))
            return ("E-mail válido é obrigatório.", string.Empty, string.Empty, string.Empty, string.Empty);

        var cleanDdi = ExtractDigits(nrDdiUsuario);
        if (string.IsNullOrEmpty(cleanDdi) || cleanDdi.Length is < 1 or > 3)
            return ("DDI válido é obrigatório (1 a 3 dígitos).", string.Empty, string.Empty, string.Empty, string.Empty);

        var cleanDdd = ExtractDigits(nrDddUsuario);
        if (string.IsNullOrEmpty(cleanDdd) || cleanDdd.Length is < 2 or > 3)
            return ("DDD válido é obrigatório (2 a 3 dígitos).", string.Empty, string.Empty, string.Empty, string.Empty);

        var cleanTelefone = ExtractDigits(nrTelefoneMovelUsuario);
        if (string.IsNullOrEmpty(cleanTelefone) || cleanTelefone.Length is < 8 or > 11)
            return ("Telefone móvel válido é obrigatório (8 a 11 dígitos).", string.Empty, string.Empty, string.Empty, string.Empty);

        var role = string.IsNullOrWhiteSpace(dsRoleUsuario)
            ? "user"
            : dsRoleUsuario.Trim().ToLowerInvariant();

        if (!AllowedRoles.Contains(role))
            return ("Perfil inválido. Valores permitidos: superadmin, admin, master, user.", string.Empty, string.Empty, string.Empty, string.Empty);

        return (null, role, cleanDdi, cleanDdd, cleanTelefone);
    }

    /// <summary>
    /// Extrai apenas caracteres numéricos de uma string.
    /// </summary>
    private static string ExtractDigits(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return new string(value.Where(char.IsDigit).ToArray());
    }
}