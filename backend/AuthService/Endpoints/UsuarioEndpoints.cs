using System.Security.Claims;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

public static class UsuarioEndpoints
{
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "superadmin",
        "admin",
        "master",
        "user"
    };

    public static IEndpointRouteBuilder MapUsuarioEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/usuarios")
            .WithTags("Usuários")
            .RequireAuthorization("AdminPolicy");

        group.MapGet("/", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa))
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    tb_u.id_usuario AS IdUsuario,
                    tb_u.id_empresa AS IdEmpresa,
                    tb_e.nm_apelido_empresa AS NmApelidoEmpresa,
                    tb_u.nm_usuario AS NmUsuario,
                    tb_u.ds_email_usuario AS DsEmailUsuario,
                    tb_u.ds_role_usuario AS DsRoleUsuario,
                    tb_u.is_active_usuario AS IsActiveUsuario
                FROM tb_usuarios tb_u
                INNER JOIN tb_empresas tb_e ON tb_u.id_empresa = tb_e.id_empresa
                WHERE tb_u.id_empresa = @IdEmpresa
                ORDER BY tb_u.nm_usuario;
                """;

            var usuarios = await conn.QueryAsync<UsuarioResponse>(sql, new { IdEmpresa = idEmpresa });
            return Results.Ok(usuarios);
        })
        .WithSummary("Lista usuários da empresa do token JWT")
        .Produces<IEnumerable<UsuarioResponse>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/", async (
            [FromBody] UsuarioCreateRequest req,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa))
                return Results.Unauthorized();

            var (validationError, normalizedRole) = ValidateUsuarioFields(
                req.NmUsuario,
                req.DsEmailUsuario,
                req.DsRoleUsuario);

            if (validationError is not null)
                return Results.BadRequest(new { error = validationError });

            if (normalizedRole == "superadmin" && !user.IsSuperAdmin())
                return Results.Forbid();

            if (string.IsNullOrWhiteSpace(req.DsPasswordUsuario))
                return Results.BadRequest(new { error = "Senha é obrigatória no cadastro de usuário." });

            var nmUsuario = req.NmUsuario!.Trim();
            var dsEmail = req.DsEmailUsuario!.Trim().ToLowerInvariant();
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(req.DsPasswordUsuario, workFactor: 11);

            await using var conn = await db.OpenConnectionAsync(ct);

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
                    ds_password_usuario,
                    ds_role_usuario,
                    is_active_usuario
                )
                VALUES (
                    @IdUsuario,
                    @IdEmpresa,
                    @NmUsuario,
                    @DsEmailUsuario,
                    @DsPasswordUsuario,
                    @DsRoleUsuario,
                    @IsActiveUsuario
                )
                RETURNING
                    id_usuario AS IdUsuario,
                    id_empresa AS IdEmpresa,
                    nm_usuario AS NmUsuario,
                    ds_email_usuario AS DsEmailUsuario,
                    ds_role_usuario AS DsRoleUsuario,
                    is_active_usuario AS IsActiveUsuario;
                """;

            var created = await conn.QuerySingleAsync<UsuarioResponse>(insertSql, new
            {
                IdUsuario = idUsuario,
                IdEmpresa = idEmpresa,
                NmUsuario = nmUsuario,
                DsEmailUsuario = dsEmail,
                DsPasswordUsuario = passwordHash,
                DsRoleUsuario = normalizedRole,
                req.IsActiveUsuario
            });

            return Results.Created($"/api/usuarios/{created.IdUsuario}", created);
        })
        .WithSummary("Cadastra um usuário na empresa do token JWT")
        .Produces<UsuarioResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}", async (
            Guid id,
            [FromBody] UsuarioUpdateRequest req,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa))
                return Results.Unauthorized();

            var (validationError, normalizedRole) = ValidateUsuarioFields(
                req.NmUsuario,
                req.DsEmailUsuario,
                req.DsRoleUsuario);

            if (validationError is not null)
                return Results.BadRequest(new { error = validationError });

            if (normalizedRole == "superadmin" && !user.IsSuperAdmin())
                return Results.Forbid();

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
                  AND id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var currentRole = await conn.ExecuteScalarAsync<string?>(currentRoleSql, new
            {
                IdUsuario = id,
                IdEmpresa = idEmpresa
            });

            if (currentRole is null)
                return Results.NotFound(new { error = "Usuário não encontrado nesta empresa." });

            if (string.Equals(currentRole.Trim(), "superadmin", StringComparison.OrdinalIgnoreCase) && !user.IsSuperAdmin())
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
                    nm_usuario = @NmUsuario,
                    ds_email_usuario = @DsEmailUsuario,
                    ds_password_usuario = COALESCE(@DsPasswordUsuario, ds_password_usuario),
                    ds_role_usuario = @DsRoleUsuario,
                    is_active_usuario = @IsActiveUsuario
                WHERE id_usuario = @IdUsuario
                  AND id_empresa = @IdEmpresa
                RETURNING
                    id_usuario AS IdUsuario,
                    id_empresa AS IdEmpresa,
                    nm_usuario AS NmUsuario,
                    ds_email_usuario AS DsEmailUsuario,
                    ds_role_usuario AS DsRoleUsuario,
                    is_active_usuario AS IsActiveUsuario;
                """;

            var updated = await conn.QueryFirstOrDefaultAsync<UsuarioResponse>(updateSql, new
            {
                IdUsuario = id,
                IdEmpresa = idEmpresa,
                NmUsuario = nmUsuario,
                DsEmailUsuario = dsEmail,
                DsPasswordUsuario = newPasswordHash,
                DsRoleUsuario = normalizedRole,
                req.IsActiveUsuario
            });

            return updated is null
                ? Results.NotFound(new { error = "Usuário não encontrado nesta empresa." })
                : Results.Ok(updated);
        })
        .WithSummary("Atualiza um usuário da empresa do token JWT")
        .Produces<UsuarioResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        return app;
    }

    private static (string? Error, string NormalizedRole) ValidateUsuarioFields(
        string? nmUsuario,
        string? dsEmailUsuario,
        string? dsRoleUsuario)
    {
        if (string.IsNullOrWhiteSpace(nmUsuario))
            return ("Nome do usuário é obrigatório.", string.Empty);

        if (string.IsNullOrWhiteSpace(dsEmailUsuario) || !dsEmailUsuario.Contains('@'))
            return ("E-mail válido é obrigatório.", string.Empty);

        var role = string.IsNullOrWhiteSpace(dsRoleUsuario)
            ? "user"
            : dsRoleUsuario.Trim().ToLowerInvariant();

        if (!AllowedRoles.Contains(role))
            return ("Perfil inválido. Valores permitidos: superadmin, admin, master, user.", string.Empty);

        return (null, role);
    }
}
