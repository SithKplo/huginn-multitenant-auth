using AuthService.Data;
using AuthService.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

public static class EmpresaEndpoints
{
    public static IEndpointRouteBuilder MapEmpresaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/empresas")
            .WithTags("Empresas")
            .RequireAuthorization("AdminPolicy");

        group.MapGet("/", async (DbConnectionFactory db, CancellationToken ct) =>
        {
            await using var conn = await db.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    id_empresa AS IdEmpresa,
                    nm_empresa AS NmEmpresa,
                    nm_apelido_empresa AS NmApelidoEmpresa,
                    COALESCE(nm_cnpj_empresa, '') AS NmCnpjEmpresa,
                    is_active_empresa AS IsActiveEmpresa
                FROM tb_empresas
                ORDER BY nm_empresa;
                """;

            var empresas = await conn.QueryAsync<EmpresaResponse>(sql);
            return Results.Ok(empresas);
        })
        .WithSummary("Lista todas as empresas cadastradas")
        .Produces<IEnumerable<EmpresaResponse>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/", async (
            [FromBody] EmpresaUpsertRequest req,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            var validationError = ValidateEmpresaRequest(req);
            if (validationError is not null)
                return Results.BadRequest(new { error = validationError });

            var nmEmpresa = req.NmEmpresa!.Trim();
            var nmApelido = req.NmApelidoEmpresa!.Trim().ToLowerInvariant();
            var nmCnpj = (req.NmCnpjEmpresa ?? string.Empty).Trim();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string duplicateSql = """
                SELECT 1
                FROM tb_empresas
                WHERE LOWER(nm_apelido_empresa) = LOWER(@NmApelidoEmpresa)
                LIMIT 1;
                """;

            var exists = await conn.ExecuteScalarAsync<int?>(duplicateSql, new { NmApelidoEmpresa = nmApelido });
            if (exists.HasValue)
                return Results.Conflict(new { error = "Já existe uma empresa cadastrada com este apelido." });

            var idEmpresa = Guid.NewGuid();

            const string insertSql = """
                INSERT INTO tb_empresas (
                    id_empresa,
                    nm_empresa,
                    nm_apelido_empresa,
                    nm_cnpj_empresa,
                    is_active_empresa
                )
                VALUES (
                    @IdEmpresa,
                    @NmEmpresa,
                    @NmApelidoEmpresa,
                    @NmCnpjEmpresa,
                    @IsActiveEmpresa
                )
                RETURNING
                    id_empresa AS IdEmpresa,
                    nm_empresa AS NmEmpresa,
                    nm_apelido_empresa AS NmApelidoEmpresa,
                    COALESCE(nm_cnpj_empresa, '') AS NmCnpjEmpresa,
                    is_active_empresa AS IsActiveEmpresa;
                """;

            var created = await conn.QuerySingleAsync<EmpresaResponse>(insertSql, new
            {
                IdEmpresa = idEmpresa,
                NmEmpresa = nmEmpresa,
                NmApelidoEmpresa = nmApelido,
                NmCnpjEmpresa = nmCnpj,
                req.IsActiveEmpresa
            });

            return Results.Created($"/api/empresas/{created.IdEmpresa}", created);
        })
        .WithSummary("Cadastra uma nova empresa")
        .Produces<EmpresaResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}", async (
            Guid id,
            [FromBody] EmpresaUpsertRequest req,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            var validationError = ValidateEmpresaRequest(req);
            if (validationError is not null)
                return Results.BadRequest(new { error = validationError });

            var nmEmpresa = req.NmEmpresa!.Trim();
            var nmApelido = req.NmApelidoEmpresa!.Trim().ToLowerInvariant();
            var nmCnpj = (req.NmCnpjEmpresa ?? string.Empty).Trim();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string duplicateSql = """
                SELECT 1
                FROM tb_empresas
                WHERE LOWER(nm_apelido_empresa) = LOWER(@NmApelidoEmpresa)
                  AND id_empresa <> @IdEmpresa
                LIMIT 1;
                """;

            var duplicate = await conn.ExecuteScalarAsync<int?>(duplicateSql, new
            {
                IdEmpresa = id,
                NmApelidoEmpresa = nmApelido
            });

            if (duplicate.HasValue)
                return Results.Conflict(new { error = "Já existe outra empresa cadastrada com este apelido." });

            const string updateSql = """
                UPDATE tb_empresas
                SET
                    nm_empresa = @NmEmpresa,
                    nm_apelido_empresa = @NmApelidoEmpresa,
                    nm_cnpj_empresa = @NmCnpjEmpresa,
                    is_active_empresa = @IsActiveEmpresa
                WHERE id_empresa = @IdEmpresa
                RETURNING
                    id_empresa AS IdEmpresa,
                    nm_empresa AS NmEmpresa,
                    nm_apelido_empresa AS NmApelidoEmpresa,
                    COALESCE(nm_cnpj_empresa, '') AS NmCnpjEmpresa,
                    is_active_empresa AS IsActiveEmpresa;
                """;

            var updated = await conn.QueryFirstOrDefaultAsync<EmpresaResponse>(updateSql, new
            {
                IdEmpresa = id,
                NmEmpresa = nmEmpresa,
                NmApelidoEmpresa = nmApelido,
                NmCnpjEmpresa = nmCnpj,
                req.IsActiveEmpresa
            });

            return updated is null
                ? Results.NotFound(new { error = "Empresa não encontrada." })
                : Results.Ok(updated);
        })
        .WithSummary("Atualiza uma empresa existente")
        .Produces<EmpresaResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        return app;
    }

    private static string? ValidateEmpresaRequest(EmpresaUpsertRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NmEmpresa))
            return "Nome da empresa é obrigatório.";

        if (string.IsNullOrWhiteSpace(req.NmApelidoEmpresa))
            return "Apelido da empresa é obrigatório.";

        return null;
    }
}
