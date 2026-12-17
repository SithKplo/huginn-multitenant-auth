using System.Security.Claims;
using System.Text.Json;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using AuthService.Services;
using Dapper;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

/// <summary>
/// Endpoints de configuração de repositórios e integração com o Dify Knowledge por empresa.
/// </summary>
public static class ConfiguracaoEndpoints
{
    private sealed record EmpresaRepositorioTargetRow(
        Guid id_empresa,
        string? nm_apelido_empresa,
        bool is_active_empresa,
        string? id_dify_knowledge
    );

    private sealed record RepositorioDbRow(
        Guid? IdConfiguracaoRepositorio,
        Guid IdEmpresa,
        string? CdAzureTenantId,
        string? IdAzureClient,
        string? IdAzureClientSecretProtected,
        string? IdAzureScope,
        string? DsSharepointPath,
        string? IdDifyKnowledge,
        bool IsAtivo,
        DateTime? DtCriacao,
        DateTime? DtAtualizacao
    );

    public static IEndpointRouteBuilder MapConfiguracaoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/configuracao")
            .WithTags("Configuração")
            .RequireAuthorization("AdminPolicy");

        // Consulta a configuração de repositório (Azure/Entra ID, SharePoint path) e Dify Knowledge da empresa.
        group.MapGet("/repositorio", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    r.id_configuracao_repositorio AS IdConfiguracaoRepositorio,
                    e.id_empresa                  AS IdEmpresa,
                    r.cd_azure_tenant_id          AS CdAzureTenantId,
                    r.id_azure_client             AS IdAzureClient,
                    r.id_azure_client_secret      AS IdAzureClientSecretProtected,
                    r.id_azure_scope              AS IdAzureScope,
                    r.ds_sharepoint_path          AS DsSharepointPath,
                    e.id_dify_knowledge           AS IdDifyKnowledge,
                    COALESCE(r.is_ativo, true)    AS IsAtivo,
                    r.dt_criacao                  AS DtCriacao,
                    r.dt_atualizacao              AS DtAtualizacao
                FROM tb_empresas e
                LEFT JOIN tb_configuracoes_repositorio r ON r.id_empresa = e.id_empresa
                WHERE e.id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var row = await conn.QuerySingleOrDefaultAsync<RepositorioDbRow>(
                new CommandDefinition(sql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            return row is null
                ? Results.NotFound(new { error = "Empresa não encontrada." })
                : Results.Ok(MapToResponse(row));
        })
        .WithSummary("Consulta a configuração de repositório e o Dify Knowledge da empresa")
        .Produces<ConfiguracaoRepositorioResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // Cria o Knowledge no Dify (quando ainda não houver ID vinculado), grava id_dify_knowledge em tb_empresas
        // e salva/atualiza a configuração de repositório em tb_configuracoes_repositorio.
        group.MapPut("/repositorio", async (
            HttpContext httpContext,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] DifyKnowledgeService difyService,
            [FromServices] AzureSecretProtector secretProtector,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            string? tenantId = null;
            string? azureClientId = null;
            string? azureClientSecretPlain = null;
            string? azureScope = null;
            string? sharepointPath = null;
            bool isAtivo = true;

            if (httpContext.Request.ContentLength is > 0)
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(httpContext.Request.Body, cancellationToken: ct);
                    var root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Object)
                    {
                        tenantId = ReadOptionalString(root, "cd_azure_tenant_id", "cdAzureTenantId");
                        azureClientId = ReadOptionalString(root, "id_azure_client", "idAzureClient");
                        azureClientSecretPlain = ReadOptionalString(root, "id_azure_client_secret", "idAzureClientSecret");
                        azureScope = ReadOptionalString(root, "id_azure_scope", "idAzureScope");
                        sharepointPath = ReadOptionalString(root, "ds_sharepoint_path", "dsSharepointPath");

                        if (root.TryGetProperty("is_ativo", out var activeSnake) &&
                            (activeSnake.ValueKind == JsonValueKind.True || activeSnake.ValueKind == JsonValueKind.False))
                        {
                            isAtivo = activeSnake.GetBoolean();
                        }
                        else if (root.TryGetProperty("isActive", out var activeCamel) &&
                                 (activeCamel.ValueKind == JsonValueKind.True || activeCamel.ValueKind == JsonValueKind.False))
                        {
                            isAtivo = activeCamel.GetBoolean();
                        }
                    }
                }
                catch (JsonException)
                {
                    return Results.BadRequest(new { error = "JSON inválido no corpo da requisição." });
                }
            }

            await using var conn = await db.OpenConnectionAsync(ct);

            const string selectEmpresaSql = """
                SELECT
                    id_empresa,
                    nm_apelido_empresa,
                    is_active_empresa,
                    id_dify_knowledge
                FROM tb_empresas
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var empresaAtual = await conn.QuerySingleOrDefaultAsync<EmpresaRepositorioTargetRow>(
                new CommandDefinition(selectEmpresaSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            if (empresaAtual is null || empresaAtual.id_empresa == Guid.Empty)
                return Results.NotFound(new { error = "Empresa não encontrada." });

            if (!empresaAtual.is_active_empresa)
                return Results.BadRequest(new { error = "Empresa inativa. Não é possível configurar repositório." });

            const string selectExistingSecretSql = """
                SELECT id_azure_client_secret
                FROM tb_configuracoes_repositorio
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var existingProtectedSecret = await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(selectExistingSecretSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            string? protectedSecretToSave;
            if (!string.IsNullOrWhiteSpace(azureClientSecretPlain))
            {
                protectedSecretToSave = secretProtector.Protect(azureClientSecretPlain);
            }
            else
            {
                protectedSecretToSave = string.IsNullOrWhiteSpace(existingProtectedSecret)
                    ? null
                    : existingProtectedSecret;
            }

            var apelidoEmpresa = (empresaAtual.nm_apelido_empresa ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(apelidoEmpresa))
                return Results.BadRequest(new { error = "A empresa não possui apelido configurado para criar o Knowledge no Dify." });

            var difyKnowledgeId = string.IsNullOrWhiteSpace(empresaAtual.id_dify_knowledge)
                ? null
                : empresaAtual.id_dify_knowledge.Trim();

            string? difyApiKeyUsada = null;
            var knowledgeCriadoNestaChamada = false;

            if (string.IsNullOrWhiteSpace(difyKnowledgeId))
            {
                var difyCfg = await difyService.ObterConfiguracaoGlobalAsync(db, ct);
                if (difyCfg is null || string.IsNullOrWhiteSpace(difyCfg.ApiKey))
                {
                    return Results.Problem(
                        title: "Configuração global ausente",
                        detail: "Chave ds_dify_apikey não encontrada em tb_configuracoes_globais.",
                        statusCode: StatusCodes.Status500InternalServerError);
                }

                difyApiKeyUsada = difyCfg.ApiKey;

                try
                {
                    difyKnowledgeId = await difyService.CriarKnowledgeAsync(
                        difyApiKeyUsada,
                        apelidoEmpresa,
                        difyCfg.EmbeddingModel,
                        difyCfg.EmbeddingModelProvider,
                        ct);

                    knowledgeCriadoNestaChamada = true;
                }
                catch (Exception ex)
                {
                    return Results.BadRequest(new { error = ex.Message });
                }
            }

            try
            {
                await using var tx = await conn.BeginTransactionAsync(ct);

                const string updateEmpresaSql = """
                    UPDATE tb_empresas
                    SET id_dify_knowledge = @IdDifyKnowledge
                    WHERE id_empresa = @IdEmpresa;
                    """;

                await conn.ExecuteAsync(
                    new CommandDefinition(
                        updateEmpresaSql,
                        new { IdEmpresa = idEmpresa, IdDifyKnowledge = difyKnowledgeId },
                        transaction: tx,
                        cancellationToken: ct));

                const string upsertRepoSql = """
                    WITH upserted AS (
                        INSERT INTO tb_configuracoes_repositorio (
                            id_empresa,
                            cd_azure_tenant_id,
                            id_azure_client,
                            id_azure_client_secret,
                            id_azure_scope,
                            ds_sharepoint_path,
                            is_ativo,
                            dt_criacao,
                            dt_atualizacao
                        )
                        VALUES (
                            @IdEmpresa,
                            @CdAzureTenantId,
                            @IdAzureClient,
                            @IdAzureClientSecret,
                            @IdAzureScope,
                            @DsSharepointPath,
                            @IsAtivo,
                            now(),
                            now()
                        )
                        ON CONFLICT (id_empresa)
                        DO UPDATE SET
                            cd_azure_tenant_id     = EXCLUDED.cd_azure_tenant_id,
                            id_azure_client        = EXCLUDED.id_azure_client,
                            id_azure_client_secret = EXCLUDED.id_azure_client_secret,
                            id_azure_scope         = EXCLUDED.id_azure_scope,
                            ds_sharepoint_path     = EXCLUDED.ds_sharepoint_path,
                            is_ativo               = EXCLUDED.is_ativo,
                            dt_atualizacao         = now()
                        RETURNING
                            id_configuracao_repositorio,
                            id_empresa,
                            cd_azure_tenant_id,
                            id_azure_client,
                            id_azure_client_secret,
                            id_azure_scope,
                            ds_sharepoint_path,
                            is_ativo,
                            dt_criacao,
                            dt_atualizacao
                    )
                    SELECT
                        u.id_configuracao_repositorio AS IdConfiguracaoRepositorio,
                        u.id_empresa                  AS IdEmpresa,
                        u.cd_azure_tenant_id          AS CdAzureTenantId,
                        u.id_azure_client             AS IdAzureClient,
                        u.id_azure_client_secret      AS IdAzureClientSecretProtected,
                        u.id_azure_scope              AS IdAzureScope,
                        u.ds_sharepoint_path          AS DsSharepointPath,
                        e.id_dify_knowledge           AS IdDifyKnowledge,
                        u.is_ativo                    AS IsAtivo,
                        u.dt_criacao                  AS DtCriacao,
                        u.dt_atualizacao              AS DtAtualizacao
                    FROM upserted u
                    INNER JOIN tb_empresas e ON e.id_empresa = u.id_empresa;
                    """;

                var repoRow = await conn.QuerySingleAsync<RepositorioDbRow>(
                    new CommandDefinition(
                        upsertRepoSql,
                        new
                        {
                            IdEmpresa = idEmpresa,
                            CdAzureTenantId = tenantId,
                            IdAzureClient = azureClientId,
                            IdAzureClientSecret = protectedSecretToSave,
                            IdAzureScope = azureScope,
                            DsSharepointPath = sharepointPath,
                            IsAtivo = isAtivo
                        },
                        transaction: tx,
                        cancellationToken: ct));

                await tx.CommitAsync(ct);

                return Results.Ok(MapToResponse(repoRow));
            }
            catch (Exception ex)
            {
                if (knowledgeCriadoNestaChamada && !string.IsNullOrWhiteSpace(difyKnowledgeId))
                {
                    _ = await difyService.ExcluirKnowledgeAsync(
                        difyApiKeyUsada,
                        difyKnowledgeId,
                        CancellationToken.None);
                }

                return Results.Problem(
                    title: "Erro ao salvar configuração de repositório",
                    detail: $"Falha ao persistir a configuração após criar o Knowledge no Dify: {ex.Message}",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithSummary("Inclui ou altera a configuração de repositório da empresa")
        .Produces<ConfiguracaoRepositorioResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // Exclui o Knowledge no Dify (quando houver), remove a configuração de repositório
        // e limpa o ID do Dify Knowledge em tb_empresas.
        group.MapDelete("/repositorio", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] DifyKnowledgeService difyService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string selectDifyIdSql = """
                SELECT id_dify_knowledge
                FROM tb_empresas
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var difyKnowledgeId = (await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(selectDifyIdSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct)))?.Trim();

            string? avisoDify = null;

            if (!string.IsNullOrWhiteSpace(difyKnowledgeId))
            {
                var difyApiKey = await difyService.ObterApiKeyGlobalAsync(db, ct);
                avisoDify = await difyService.ExcluirKnowledgeAsync(
                    difyApiKey,
                    difyKnowledgeId,
                    ct);
            }

            await using var tx = await conn.BeginTransactionAsync(ct);

            const string deleteRepoSql = """
                DELETE FROM tb_configuracoes_repositorio
                WHERE id_empresa = @IdEmpresa;
                """;

            var deletedRows = await conn.ExecuteAsync(
                new CommandDefinition(deleteRepoSql, new { IdEmpresa = idEmpresa }, transaction: tx, cancellationToken: ct));

            const string clearDifySql = """
                UPDATE tb_empresas
                SET id_dify_knowledge = NULL
                WHERE id_empresa = @IdEmpresa;
                """;

            await conn.ExecuteAsync(
                new CommandDefinition(clearDifySql, new { IdEmpresa = idEmpresa }, transaction: tx, cancellationToken: ct));

            await tx.CommitAsync(ct);

            return Results.Ok(new
            {
                id_empresa = idEmpresa,
                removido = deletedRows > 0,
                id_dify_knowledge_removido = difyKnowledgeId,
                aviso_dify = avisoDify,
                cd_azure_tenant_id = (string?)null,
                id_azure_client = (string?)null,
                id_azure_scope = (string?)null,
                has_azure_client_secret = false,
                ds_sharepoint_path = (string?)null,
                id_dify_knowledge = (string?)null
            });
        })
        .WithSummary("Exclui o Knowledge no Dify, remove a configuração de repositório e limpa o Dify Knowledge")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static ConfiguracaoRepositorioResponse MapToResponse(RepositorioDbRow row)
    {
        return new ConfiguracaoRepositorioResponse(
            IdConfiguracaoRepositorio: row.IdConfiguracaoRepositorio,
            IdEmpresa: row.IdEmpresa,
            CdAzureTenantId: row.CdAzureTenantId,
            IdAzureClient: row.IdAzureClient,
            IdAzureScope: row.IdAzureScope,
            HasAzureClientSecret: !string.IsNullOrWhiteSpace(row.IdAzureClientSecretProtected),
            DsSharepointPath: row.DsSharepointPath,
            IdDifyKnowledge: row.IdDifyKnowledge,
            IsAtivo: row.IsAtivo,
            DtCriacao: row.DtCriacao,
            DtAtualizacao: row.DtAtualizacao
        );
    }

    private static string? ReadOptionalString(JsonElement root, string snakeCaseName, string camelCaseName)
    {
        if (root.TryGetProperty(snakeCaseName, out var snakeEl))
        {
            if (snakeEl.ValueKind == JsonValueKind.String)
            {
                var val = snakeEl.GetString()?.Trim();
                return string.IsNullOrWhiteSpace(val) ? null : val;
            }
            if (snakeEl.ValueKind == JsonValueKind.Null)
                return null;
        }

        if (root.TryGetProperty(camelCaseName, out var camelEl))
        {
            if (camelEl.ValueKind == JsonValueKind.String)
            {
                var val = camelEl.GetString()?.Trim();
                return string.IsNullOrWhiteSpace(val) ? null : val;
            }
            if (camelEl.ValueKind == JsonValueKind.Null)
                return null;
        }

        return null;
    }
}