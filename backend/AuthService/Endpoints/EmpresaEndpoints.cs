using System.Data.Common;
using System.Security.Claims;
using AuthService.Data;
using AuthService.Extensions;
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
            .RequireAuthorization("SuperAdminPolicy");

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

            var cnpjDigits = ExtractDigits(req.NmCnpjEmpresa);
            if (!IsValidCnpj(cnpjDigits))
                return Results.BadRequest(new { error = "CNPJ inválido." });

            var nmEmpresa = req.NmEmpresa!.Trim();
            var nmApelido = req.NmApelidoEmpresa!.Trim().ToLowerInvariant();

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
                NmCnpjEmpresa = cnpjDigits,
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

            var cnpjDigits = ExtractDigits(req.NmCnpjEmpresa);
            if (!IsValidCnpj(cnpjDigits))
                return Results.BadRequest(new { error = "CNPJ inválido." });

            var nmEmpresa = req.NmEmpresa!.Trim();
            var nmApelido = req.NmApelidoEmpresa!.Trim().ToLowerInvariant();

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
                NmCnpjEmpresa = cnpjDigits,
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

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] IHttpClientFactory httpClientFactory,
            CancellationToken ct) =>
        {
            if (user.TryGetEmpresaId(out var currentEmpresaId) && currentEmpresaId == id)
            {
                return Results.Conflict(new
                {
                    error = "Não é possível excluir a empresa vinculada à sua própria sessão."
                });
            }

            await using var conn = await db.OpenConnectionAsync(ct);

            var configResultado = await ConfiguracaoEndpoints.ExcluirInstanciaEConfiguracaoAsync(
                conn,
                httpClientFactory,
                id,
                ct);

            try
            {
                const string deleteSql = """
                    DELETE FROM tb_empresas
                    WHERE id_empresa = @IdEmpresa
                    RETURNING id_empresa;
                    """;

                var deletedId = await conn.ExecuteScalarAsync<Guid?>(deleteSql, new { IdEmpresa = id });
                return deletedId is null
                    ? Results.NotFound(new { error = "Empresa não encontrada." })
                    : Results.Ok(new
                    {
                        deleted = true,
                        id_empresa = deletedId.Value,
                        instancia_evolution = configResultado.NmInstanciaEvolution,
                        configuracao_removida = configResultado.ConfiguracaoRemovida,
                        aviso_evolution = configResultado.AvisoEvolution
                    });
            }
            catch (DbException ex) when (ex.SqlState == "23503")
            {
                return Results.Conflict(new
                {
                    error = "Não é possível excluir a empresa porque existem usuários ou outros registros vinculados a ela."
                });
            }
        })
        .WithSummary("Exclui a instância no Evolution, remove tb_configuracoes e exclui a empresa da base de dados")
        .Produces(StatusCodes.Status200OK)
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

    private static string? ExtractDigits(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var digits = new string(raw.Where(char.IsDigit).ToArray());
        return string.IsNullOrEmpty(digits) ? null : digits;
    }

    private static bool IsValidCnpj(string? rawCnpj)
    {
        var digits = ExtractDigits(rawCnpj);
        if (digits is null || digits.Length != 14)
            return false;

        if (digits.Distinct().Count() == 1)
            return false;

        int[] weights1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        int[] weights2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

        static int CalcDigit(string baseDigits, int[] weights)
        {
            var sum = 0;
            for (var i = 0; i < weights.Length; i++)
                sum += (baseDigits[i] - '0') * weights[i];

            var remainder = sum % 11;
            return remainder < 2 ? 0 : 11 - remainder;
        }

        var d1 = CalcDigit(digits[..12], weights1);
        if (d1 != (digits[12] - '0'))
            return false;

        var d2 = CalcDigit(digits[..13], weights2);
        return d2 == (digits[13] - '0');
    }
}