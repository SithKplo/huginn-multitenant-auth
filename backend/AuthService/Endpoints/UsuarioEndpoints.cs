using System.Security.Claims;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

public static class UsuarioEndpoints
{
    private sealed record EmpresaAlvoRow(Guid IdEmpresa, string NmApelidoEmpresa, bool IsActiveEmpresa);

    private sealed record UsuarioRow(
        Guid IdUsuario,
        Guid IdEmpresa,
        string NmApelidoEmpresa,
        string NmUsuario,
        string DsEmailUsuario,
        string? NrDdiUsuario,
        string? NrDddUsuario,
        string? NrTelefoneMovelUsuario,
        string DsRoleUsuario,
        bool IsActiveUsuario
    );

    private sealed record UsuarioRepoLinkRow(Guid IdUsuario, Guid IdRepositorio);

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
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();
            await using var conn = await db.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    u.id_usuario                      AS IdUsuario,
                    u.id_empresa                      AS IdEmpresa,
                    e.nm_apelido_empresa              AS NmApelidoEmpresa,
                    u.nm_usuario                      AS NmUsuario,
                    u.ds_email_usuario                AS DsEmailUsuario,
                    u.nr_ddi_usuario                  AS NrDdiUsuario,
                    u.nr_ddd_usuario                  AS NrDddUsuario,
                    u.nr_telefone_movel_usuario       AS NrTelefoneMovelUsuario,
                    u.ds_role_usuario                 AS DsRoleUsuario,
                    u.is_active_usuario               AS IsActiveUsuario
                FROM tb_usuarios u
                INNER JOIN tb_empresas e ON e.id_empresa = u.id_empresa
                WHERE (@IsSuperAdmin OR u.id_empresa = @TokenEmpresaId)
                ORDER BY u.nm_usuario ASC;
                """;

            var rows = (await conn.QueryAsync<UsuarioRow>(
                new CommandDefinition(sql, new { IsSuperAdmin = isSuperAdmin, TokenEmpresaId = tokenEmpresaId }, cancellationToken: ct)))
                .ToList();

            var ids = rows.Select(r => r.IdUsuario).ToArray();
            var linksByUser = new Dictionary<Guid, List<Guid>>();

            if (ids.Length > 0)
            {
                const string linksSql = """
                    SELECT
                        id_usuario                  AS IdUsuario,
                        id_configuracao_repositorio AS IdRepositorio
                    FROM tb_usuarios_repositorios
                    WHERE id_usuario = ANY(@Ids);
                    """;

                var links = await conn.QueryAsync<UsuarioRepoLinkRow>(
                    new CommandDefinition(linksSql, new { Ids = ids }, cancellationToken: ct));

                foreach (var link in links)
                {
                    if (!linksByUser.TryGetValue(link.IdUsuario, out var list))
                    {
                        list = [];
                        linksByUser[link.IdUsuario] = list;
                    }
                    list.Add(link.IdRepositorio);
                }
            }

            var result = rows.Select(r => new UsuarioResponse(
                IdUsuario: r.IdUsuario,
                IdEmpresa: r.IdEmpresa,
                NmApelidoEmpresa: r.NmApelidoEmpresa,
                NmUsuario: r.NmUsuario,
                DsEmailUsuario: r.DsEmailUsuario,
                NrDdiUsuario: r.NrDdiUsuario ?? string.Empty,
                NrDddUsuario: r.NrDddUsuario ?? string.Empty,
                NrTelefoneMovelUsuario: r.NrTelefoneMovelUsuario ?? string.Empty,
                DsRoleUsuario: r.DsRoleUsuario,
                IsActiveUsuario: r.IsActiveUsuario,
                IdsRepositorios: linksByUser.TryGetValue(r.IdUsuario, out var repos) ? repos : []
            ));

            return Results.Ok(result);
        });

        group.MapPost("/", async (
            [FromBody] UsuarioCreateRequest req,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(req.NmUsuario))
                return Results.BadRequest(new { error = "Nome do usuário é obrigatório." });

            if (string.IsNullOrWhiteSpace(req.DsEmailUsuario))
                return Results.BadRequest(new { error = "E-mail do usuário é obrigatório." });

            if (string.IsNullOrWhiteSpace(req.DsPasswordUsuario))
                return Results.BadRequest(new { error = "Senha do usuário é obrigatória." });

            var role = (req.DsRoleUsuario ?? "user").Trim().ToLowerInvariant();
            var isSuperAdmin = user.IsSuperAdmin();

            if (role == "superadmin" && !isSuperAdmin)
                return Results.Forbid();

            var repoIds = (req.IdsRepositorios ?? []).Where(g => g != Guid.Empty).Distinct().ToArray();
            if (role != "superadmin" && repoIds.Length == 0)
                return Results.BadRequest(new { error = "Selecione ao menos um repositório para o usuário." });

            await using var conn = await db.OpenConnectionAsync(ct);

            EmpresaAlvoRow? empresaAlvo;
            if (isSuperAdmin && !string.IsNullOrWhiteSpace(req.NmApelidoEmpresa))
            {
                const string empSql = """
                    SELECT id_empresa AS IdEmpresa, nm_apelido_empresa AS NmApelidoEmpresa, is_active_empresa AS IsActiveEmpresa
                    FROM tb_empresas
                    WHERE LOWER(nm_apelido_empresa) = LOWER(@Apelido)
                    LIMIT 1;
                    """;

                empresaAlvo = await conn.QueryFirstOrDefaultAsync<EmpresaAlvoRow>(
                    new CommandDefinition(empSql, new { Apelido = req.NmApelidoEmpresa.Trim() }, cancellationToken: ct));
            }
            else
            {
                const string empSql = """
                    SELECT id_empresa AS IdEmpresa, nm_apelido_empresa AS NmApelidoEmpresa, is_active_empresa AS IsActiveEmpresa
                    FROM tb_empresas
                    WHERE id_empresa = @IdEmpresa
                    LIMIT 1;
                    """;

                empresaAlvo = await conn.QueryFirstOrDefaultAsync<EmpresaAlvoRow>(
                    new CommandDefinition(empSql, new { IdEmpresa = tokenEmpresaId }, cancellationToken: ct));
            }

            if (empresaAlvo is null)
                return Results.BadRequest(new { error = "Empresa não encontrada." });

            if (repoIds.Length > 0)
            {
                const string validReposSql = """
                    SELECT COUNT(*)
                    FROM tb_configuracoes_repositorio
                    WHERE id_empresa = @IdEmpresa
                      AND id_configuracao_repositorio = ANY(@Ids);
                    """;

                var validCount = await conn.ExecuteScalarAsync<int>(
                    new CommandDefinition(validReposSql, new { IdEmpresa = empresaAlvo.IdEmpresa, Ids = repoIds }, cancellationToken: ct));

                if (validCount != repoIds.Length)
                    return Results.BadRequest(new { error = "Um ou mais repositórios não pertencem à empresa selecionada." });
            }

            var passwordHash = BCrypt.Net.BCrypt.HashPassword(req.DsPasswordUsuario, workFactor: 11);

            await using var tx = await conn.BeginTransactionAsync(ct);

            const string insertSql = """
                INSERT INTO tb_usuarios (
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
                RETURNING id_usuario;
                """;

            var idUsuario = await conn.ExecuteScalarAsync<Guid>(new CommandDefinition(
                insertSql,
                new
                {
                    IdEmpresa = empresaAlvo.IdEmpresa,
                    NmUsuario = req.NmUsuario.Trim(),
                    DsEmailUsuario = req.DsEmailUsuario.Trim(),
                    NrDdiUsuario = req.NrDdiUsuario?.Trim(),
                    NrDddUsuario = req.NrDddUsuario?.Trim(),
                    NrTelefoneMovelUsuario = req.NrTelefoneMovelUsuario?.Trim(),
                    DsPasswordUsuario = passwordHash,
                    DsRoleUsuario = role,
                    IsActiveUsuario = req.IsActiveUsuario
                },
                transaction: tx,
                cancellationToken: ct));

            if (role != "superadmin" && repoIds.Length > 0)
            {
                const string linkSql = """
                    INSERT INTO tb_usuarios_repositorios (id_usuario, id_configuracao_repositorio)
                    VALUES (@IdUsuario, @IdRepositorio)
                    ON CONFLICT DO NOTHING;
                    """;

                foreach (var repoId in repoIds)
                {
                    await conn.ExecuteAsync(new CommandDefinition(
                        linkSql,
                        new { IdUsuario = idUsuario, IdRepositorio = repoId },
                        transaction: tx,
                        cancellationToken: ct));
                }
            }

            await tx.CommitAsync(ct);

            return Results.Ok(new UsuarioResponse(
                IdUsuario: idUsuario,
                IdEmpresa: empresaAlvo.IdEmpresa,
                NmApelidoEmpresa: empresaAlvo.NmApelidoEmpresa,
                NmUsuario: req.NmUsuario.Trim(),
                DsEmailUsuario: req.DsEmailUsuario.Trim(),
                NrDdiUsuario: req.NrDdiUsuario?.Trim() ?? string.Empty,
                NrDddUsuario: req.NrDddUsuario?.Trim() ?? string.Empty,
                NrTelefoneMovelUsuario: req.NrTelefoneMovelUsuario?.Trim() ?? string.Empty,
                DsRoleUsuario: role,
                IsActiveUsuario: req.IsActiveUsuario,
                IdsRepositorios: role == "superadmin" ? [] : repoIds
            ));
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            [FromBody] UsuarioUpdateRequest req,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(req.NmUsuario))
                return Results.BadRequest(new { error = "Nome do usuário é obrigatório." });

            if (string.IsNullOrWhiteSpace(req.DsEmailUsuario))
                return Results.BadRequest(new { error = "E-mail do usuário é obrigatório." });

            var role = (req.DsRoleUsuario ?? "user").Trim().ToLowerInvariant();
            var isSuperAdmin = user.IsSuperAdmin();

            if (role == "superadmin" && !isSuperAdmin)
                return Results.Forbid();

            var repoIds = (req.IdsRepositorios ?? []).Where(g => g != Guid.Empty).Distinct().ToArray();
            if (role != "superadmin" && repoIds.Length == 0)
                return Results.BadRequest(new { error = "Selecione ao menos um repositório para o usuário." });

            await using var conn = await db.OpenConnectionAsync(ct);

            const string findSql = """
                SELECT
                    u.id_usuario                      AS IdUsuario,
                    u.id_empresa                      AS IdEmpresa,
                    e.nm_apelido_empresa              AS NmApelidoEmpresa,
                    u.nm_usuario                      AS NmUsuario,
                    u.ds_email_usuario                AS DsEmailUsuario,
                    u.nr_ddi_usuario                  AS NrDdiUsuario,
                    u.nr_ddd_usuario                  AS NrDddUsuario,
                    u.nr_telefone_movel_usuario       AS NrTelefoneMovelUsuario,
                    u.ds_role_usuario                 AS DsRoleUsuario,
                    u.is_active_usuario               AS IsActiveUsuario
                FROM tb_usuarios u
                INNER JOIN tb_empresas e ON e.id_empresa = u.id_empresa
                WHERE u.id_usuario = @Id
                  AND (@IsSuperAdmin OR u.id_empresa = @TokenEmpresaId)
                LIMIT 1;
                """;

            var existing = await conn.QueryFirstOrDefaultAsync<UsuarioRow>(
                new CommandDefinition(findSql, new { Id = id, IsSuperAdmin = isSuperAdmin, TokenEmpresaId = tokenEmpresaId }, cancellationToken: ct));

            if (existing is null)
                return Results.NotFound(new { error = "Usuário não encontrado." });

            if (repoIds.Length > 0)
            {
                const string validReposSql = """
                    SELECT COUNT(*)
                    FROM tb_configuracoes_repositorio
                    WHERE id_empresa = @IdEmpresa
                      AND id_configuracao_repositorio = ANY(@Ids);
                    """;

                var validCount = await conn.ExecuteScalarAsync<int>(
                    new CommandDefinition(validReposSql, new { IdEmpresa = existing.IdEmpresa, Ids = repoIds }, cancellationToken: ct));

                if (validCount != repoIds.Length)
                    return Results.BadRequest(new { error = "Um ou mais repositórios não pertencem à empresa do usuário." });
            }

            var passwordHash = string.IsNullOrWhiteSpace(req.DsPasswordUsuario)
                ? null
                : BCrypt.Net.BCrypt.HashPassword(req.DsPasswordUsuario, workFactor: 11);

            await using var tx = await conn.BeginTransactionAsync(ct);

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
                WHERE id_usuario = @Id;
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                updateSql,
                new
                {
                    Id = id,
                    NmUsuario = req.NmUsuario.Trim(),
                    DsEmailUsuario = req.DsEmailUsuario.Trim(),
                    NrDdiUsuario = req.NrDdiUsuario?.Trim(),
                    NrDddUsuario = req.NrDddUsuario?.Trim(),
                    NrTelefoneMovelUsuario = req.NrTelefoneMovelUsuario?.Trim(),
                    DsPasswordUsuario = passwordHash,
                    DsRoleUsuario = role,
                    IsActiveUsuario = req.IsActiveUsuario
                },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                "DELETE FROM tb_usuarios_repositorios WHERE id_usuario = @Id;",
                new { Id = id },
                transaction: tx,
                cancellationToken: ct));

            if (role != "superadmin" && repoIds.Length > 0)
            {
                const string linkSql = """
                    INSERT INTO tb_usuarios_repositorios (id_usuario, id_configuracao_repositorio)
                    VALUES (@IdUsuario, @IdRepositorio)
                    ON CONFLICT DO NOTHING;
                    """;

                foreach (var repoId in repoIds)
                {
                    await conn.ExecuteAsync(new CommandDefinition(
                        linkSql,
                        new { IdUsuario = id, IdRepositorio = repoId },
                        transaction: tx,
                        cancellationToken: ct));
                }
            }

            await tx.CommitAsync(ct);

            return Results.Ok(new UsuarioResponse(
                IdUsuario: id,
                IdEmpresa: existing.IdEmpresa,
                NmApelidoEmpresa: existing.NmApelidoEmpresa,
                NmUsuario: req.NmUsuario.Trim(),
                DsEmailUsuario: req.DsEmailUsuario.Trim(),
                NrDdiUsuario: req.NrDdiUsuario?.Trim() ?? string.Empty,
                NrDddUsuario: req.NrDddUsuario?.Trim() ?? string.Empty,
                NrTelefoneMovelUsuario: req.NrTelefoneMovelUsuario?.Trim() ?? string.Empty,
                DsRoleUsuario: role,
                IsActiveUsuario: req.IsActiveUsuario,
                IdsRepositorios: role == "superadmin" ? [] : repoIds
            ));
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();
            await using var conn = await db.OpenConnectionAsync(ct);

            const string deleteSql = """
                DELETE FROM tb_usuarios
                WHERE id_usuario = @Id
                  AND (@IsSuperAdmin OR id_empresa = @TokenEmpresaId)
                RETURNING id_usuario;
                """;

            var deletedId = await conn.ExecuteScalarAsync<Guid?>(
                new CommandDefinition(deleteSql, new { Id = id, IsSuperAdmin = isSuperAdmin, TokenEmpresaId = tokenEmpresaId }, cancellationToken: ct));

            return deletedId is null
                ? Results.NotFound(new { error = "Usuário não encontrado." })
                : Results.Ok(new { removido = true, id_usuario = deletedId.Value });
        });

        return app;
    }
}

public static class UsuarioRepositorioEndpoints
{
    private sealed record UsuarioTenantRow(Guid IdUsuario, Guid IdEmpresa);

    public static IEndpointRouteBuilder MapUsuarioRepositorioEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/usuarios/{id:guid}/repositorios")
            .WithTags("Usuários - Repositórios")
            .RequireAuthorization("AdminPolicy");

        group.MapGet("/", async (
            Guid id,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();
            await using var conn = await db.OpenConnectionAsync(ct);

            const string usuarioSql = """
                SELECT id_usuario AS IdUsuario, id_empresa AS IdEmpresa
                FROM tb_usuarios
                WHERE id_usuario = @IdUsuario
                  AND (@IsSuperAdmin OR id_empresa = @TokenEmpresaId)
                LIMIT 1;
                """;

            var usuario = await conn.QueryFirstOrDefaultAsync<UsuarioTenantRow>(
                new CommandDefinition(usuarioSql, new
                {
                    IdUsuario = id,
                    IsSuperAdmin = isSuperAdmin,
                    TokenEmpresaId = tokenEmpresaId
                }, cancellationToken: ct));

            if (usuario is null)
                return Results.NotFound(new { error = "Usuário não encontrado." });

            const string listSql = """
                SELECT
                    r.id_configuracao_repositorio AS IdConfiguracaoRepositorio,
                    r.id_empresa                  AS IdEmpresa,
                    r.nm_repositorio              AS NmRepositorio,
                    r.ds_sharepoint_folder_path   AS DsSharepointFolderPath,
                    r.id_dify_knowledge           AS IdDifyKnowledge,
                    COALESCE(r.is_ativo, true)    AS IsAtivo,
                    (ur.id_usuario IS NOT NULL)   AS Vinculado,
                    ur.dt_vinculo                 AS DtVinculo
                FROM tb_configuracoes_repositorio r
                LEFT JOIN tb_usuarios_repositorios ur
                       ON ur.id_configuracao_repositorio = r.id_configuracao_repositorio
                      AND ur.id_usuario = @IdUsuario
                WHERE r.id_empresa = @EmpresaId
                ORDER BY r.nm_repositorio ASC;
                """;

            var itens = await conn.QueryAsync<UsuarioRepositorioItemResponse>(
                new CommandDefinition(listSql, new
                {
                    IdUsuario = id,
                    EmpresaId = usuario.IdEmpresa
                }, cancellationToken: ct));

            return Results.Ok(itens);
        });

        group.MapPut("/", async (
            Guid id,
            [FromBody] UsuarioRepositoriosSyncRequest req,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();
            var idsDesejados = (req.IdsRepositorios ?? [])
                .Where(g => g != Guid.Empty)
                .Distinct()
                .ToArray();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string usuarioSql = """
                SELECT id_usuario AS IdUsuario, id_empresa AS IdEmpresa
                FROM tb_usuarios
                WHERE id_usuario = @IdUsuario
                  AND (@IsSuperAdmin OR id_empresa = @TokenEmpresaId)
                LIMIT 1;
                """;

            var usuario = await conn.QueryFirstOrDefaultAsync<UsuarioTenantRow>(
                new CommandDefinition(usuarioSql, new
                {
                    IdUsuario = id,
                    IsSuperAdmin = isSuperAdmin,
                    TokenEmpresaId = tokenEmpresaId
                }, cancellationToken: ct));

            if (usuario is null)
                return Results.NotFound(new { error = "Usuário não encontrado." });

            if (idsDesejados.Length > 0)
            {
                const string validReposSql = """
                    SELECT COUNT(*)
                    FROM tb_configuracoes_repositorio
                    WHERE id_empresa = @EmpresaId
                      AND id_configuracao_repositorio = ANY(@Ids);
                    """;

                var validCount = await conn.ExecuteScalarAsync<int>(
                    new CommandDefinition(validReposSql, new
                    {
                        EmpresaId = usuario.IdEmpresa,
                        Ids = idsDesejados
                    }, cancellationToken: ct));

                if (validCount != idsDesejados.Length)
                {
                    return Results.BadRequest(new
                    {
                        error = "Um ou mais repositórios informados não existem ou não pertencem à empresa do usuário."
                    });
                }
            }

            await using var tx = await conn.BeginTransactionAsync(ct);

            await conn.ExecuteAsync(new CommandDefinition(
                "DELETE FROM tb_usuarios_repositorios WHERE id_usuario = @IdUsuario;",
                new { IdUsuario = id },
                transaction: tx,
                cancellationToken: ct));

            if (idsDesejados.Length > 0)
            {
                const string insertSql = """
                    INSERT INTO tb_usuarios_repositorios (id_usuario, id_configuracao_repositorio)
                    VALUES (@IdUsuario, @IdRepositorio)
                    ON CONFLICT DO NOTHING;
                    """;

                foreach (var repoId in idsDesejados)
                {
                    await conn.ExecuteAsync(new CommandDefinition(
                        insertSql,
                        new { IdUsuario = id, IdRepositorio = repoId },
                        transaction: tx,
                        cancellationToken: ct));
                }
            }

            await tx.CommitAsync(ct);

            return Results.Ok(new
            {
                id_usuario = id,
                total_vinculados = idsDesejados.Length,
                ids_repositorios = idsDesejados
            });
        });

        group.MapPost("/{repositorioId:guid}", async (
            Guid id,
            Guid repositorioId,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();
            await using var conn = await db.OpenConnectionAsync(ct);

            const string checkSql = """
                SELECT 1
                FROM tb_usuarios u
                INNER JOIN tb_configuracoes_repositorio r
                        ON r.id_empresa = u.id_empresa
                WHERE u.id_usuario = @UsuarioId
                  AND r.id_configuracao_repositorio = @RepositorioId
                  AND (@IsSuperAdmin OR u.id_empresa = @TokenEmpresaId)
                LIMIT 1;
                """;

            var ok = await conn.ExecuteScalarAsync<int?>(
                new CommandDefinition(checkSql, new
                {
                    UsuarioId = id,
                    RepositorioId = repositorioId,
                    IsSuperAdmin = isSuperAdmin,
                    TokenEmpresaId = tokenEmpresaId
                }, cancellationToken: ct));

            if (ok is null)
                return Results.NotFound(new { error = "Usuário ou repositório não encontrado para a mesma empresa." });

            const string insertSql = """
                INSERT INTO tb_usuarios_repositorios (id_usuario, id_configuracao_repositorio)
                VALUES (@UsuarioId, @RepositorioId)
                ON CONFLICT DO NOTHING;
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertSql,
                new { UsuarioId = id, RepositorioId = repositorioId },
                cancellationToken: ct));

            return Results.Ok(new { vinculado = true, id_usuario = id, id_configuracao_repositorio = repositorioId });
        });

        group.MapDelete("/{repositorioId:guid}", async (
            Guid id,
            Guid repositorioId,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var tokenEmpresaId) || tokenEmpresaId == Guid.Empty)
                return Results.Unauthorized();

            var isSuperAdmin = user.IsSuperAdmin();
            await using var conn = await db.OpenConnectionAsync(ct);

            const string deleteSql = """
                DELETE FROM tb_usuarios_repositorios ur
                USING tb_usuarios u
                WHERE ur.id_usuario = u.id_usuario
                  AND ur.id_usuario = @UsuarioId
                  AND ur.id_configuracao_repositorio = @RepositorioId
                  AND (@IsSuperAdmin OR u.id_empresa = @TokenEmpresaId)
                RETURNING ur.id_configuracao_repositorio;
                """;

            var removed = await conn.ExecuteScalarAsync<Guid?>(
                new CommandDefinition(deleteSql, new
                {
                    UsuarioId = id,
                    RepositorioId = repositorioId,
                    IsSuperAdmin = isSuperAdmin,
                    TokenEmpresaId = tokenEmpresaId
                }, cancellationToken: ct));

            return removed is null
                ? Results.NotFound(new { error = "Vínculo não encontrado." })
                : Results.Ok(new { removido = true, id_usuario = id, id_configuracao_repositorio = removed.Value });
        });

        return app;
    }
}