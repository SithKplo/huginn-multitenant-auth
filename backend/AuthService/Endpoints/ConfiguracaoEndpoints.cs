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
/// Endpoints de configuração de múltiplos repositórios por empresa e integração com o Dify Knowledge.
/// </summary>
public static class ConfiguracaoEndpoints
{
    private sealed record EmpresaRepositorioTargetRow(
        Guid id_empresa,
        string? nm_apelido_empresa,
        bool is_active_empresa
    );

    private sealed record RepositorioExistenteRow(
        string? nm_repositorio,
        string? id_azure_client_secret,
        string? id_dify_knowledge
    );

    private sealed record RepositorioDbRow(
        Guid? IdConfiguracaoRepositorio,
        Guid IdEmpresa,
        string? NmRepositorio,
        string? CdAzureTenantId,
        string? IdAzureClient,
        string? IdAzureClientSecretProtected,
        string? IdAzureScope,
        string? DsSharepointHostname,
        string? DsSharepointSite,
        string? DsSharepointDriveId,
        string? DsSharepointFolderId,
        string? DsSharepointFolderPath,
        string? IdDifyKnowledge,
        bool IsAtivo,
        DateTime? DtCriacao,
        DateTime? DtAtualizacao
    );

    private sealed record RepositorioPayload(
        string? NmRepositorio,
        string? TenantId,
        string? AzureClientId,
        string? AzureClientSecretPlain,
        string? AzureScope,
        string? SharepointHostname,
        string? SharepointSite,
        string? SharepointDriveId,
        string? SharepointFolderId,
        string? SharepointFolderPath,
        bool IsAtivo
    );

    /// <summary>
    /// Mapeia os endpoints de configuração de repositórios da empresa sob /api/configuracao.
    /// </summary>
    public static IEndpointRouteBuilder MapConfiguracaoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/configuracao")
            .WithTags("Configuração")
            .RequireAuthorization("AdminPolicy");

        group.MapGet("/repositorio", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string existsSql = """
                SELECT 1
                FROM tb_empresas
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var exists = await conn.ExecuteScalarAsync<int?>(
                new CommandDefinition(existsSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            if (exists is null)
                return Results.NotFound(new { error = "Empresa não encontrada." });

            const string sql = """
                SELECT
                    r.id_configuracao_repositorio AS IdConfiguracaoRepositorio,
                    r.id_empresa                  AS IdEmpresa,
                    r.nm_repositorio              AS NmRepositorio,
                    r.cd_azure_tenant_id          AS CdAzureTenantId,
                    r.id_azure_client             AS IdAzureClient,
                    r.id_azure_client_secret      AS IdAzureClientSecretProtected,
                    r.id_azure_scope              AS IdAzureScope,
                    r.ds_sharepoint_hostname      AS DsSharepointHostname,
                    r.ds_sharepoint_site          AS DsSharepointSite,
                    r.ds_sharepoint_drive_id      AS DsSharepointDriveId,
                    r.ds_sharepoint_folder_id     AS DsSharepointFolderId,
                    r.ds_sharepoint_folder_path   AS DsSharepointFolderPath,
                    r.id_dify_knowledge           AS IdDifyKnowledge,
                    COALESCE(r.is_ativo, true)    AS IsAtivo,
                    r.dt_criacao                  AS DtCriacao,
                    r.dt_atualizacao              AS DtAtualizacao
                FROM tb_configuracoes_repositorio r
                WHERE r.id_empresa = @IdEmpresa
                ORDER BY r.dt_criacao DESC, r.nm_repositorio ASC;
                """;

            var rows = await conn.QueryAsync<RepositorioDbRow>(
                new CommandDefinition(sql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            var response = rows.Select(MapToResponse).ToList();
            return Results.Ok(response);
        })
        .WithSummary("Lista as configurações de repositório da empresa")
        .Produces<List<ConfiguracaoRepositorioResponse>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/repositorio", async (
            HttpContext httpContext,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] DifyKnowledgeService difyService,
            [FromServices] AzureSecretProtector secretProtector,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            RepositorioPayload payload;
            try
            {
                payload = await ReadPayloadAsync(httpContext, defaultIsAtivo: true, ct);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "JSON inválido no corpo da requisição." });
            }

            if (string.IsNullOrWhiteSpace(payload.NmRepositorio))
                return Results.BadRequest(new { error = "O nome do repositório (nm_repositorio) é obrigatório." });

            await using var conn = await db.OpenConnectionAsync(ct);

            var empresaAtual = await ObterEmpresaAlvoAsync(conn, idEmpresa, ct);
            if (empresaAtual is null || empresaAtual.id_empresa == Guid.Empty)
                return Results.NotFound(new { error = "Empresa não encontrada." });

            if (!empresaAtual.is_active_empresa)
                return Results.BadRequest(new { error = "Empresa inativa. Não é possível configurar repositório." });

            var apelidoEmpresa = (empresaAtual.nm_apelido_empresa ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(apelidoEmpresa))
                return Results.BadRequest(new { error = "A empresa não possui apelido configurado para criar o Knowledge no Dify." });

            var difyCfg = await difyService.ObterConfiguracaoGlobalAsync(db, ct);
            if (difyCfg is null || string.IsNullOrWhiteSpace(difyCfg.ApiKey))
            {
                return Results.Problem(
                    title: "Configuração global ausente",
                    detail: "Chave ds_dify_apikey não encontrada em tb_configuracoes_globais.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            string difyKnowledgeId;
            try
            {
                difyKnowledgeId = await difyService.CriarKnowledgeAsync(
                    difyCfg.ApiKey,
                    apelidoEmpresa,
                    payload.NmRepositorio,
                    difyCfg.EmbeddingModel,
                    difyCfg.EmbeddingModelProvider,
                    ct);
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }

            var protectedSecretToSave = string.IsNullOrWhiteSpace(payload.AzureClientSecretPlain)
                ? null
                : secretProtector.Protect(payload.AzureClientSecretPlain);

            try
            {
                await using var tx = await conn.BeginTransactionAsync(ct);

                const string insertRepoSql = """
                    INSERT INTO tb_configuracoes_repositorio (
                        id_empresa,
                        nm_repositorio,
                        cd_azure_tenant_id,
                        id_azure_client,
                        id_azure_client_secret,
                        id_azure_scope,
                        ds_sharepoint_hostname,
                        ds_sharepoint_site,
                        ds_sharepoint_drive_id,
                        ds_sharepoint_folder_id,
                        ds_sharepoint_folder_path,
                        id_dify_knowledge,
                        is_ativo,
                        dt_criacao,
                        dt_atualizacao
                    )
                    VALUES (
                        @IdEmpresa,
                        @NmRepositorio,
                        @CdAzureTenantId,
                        @IdAzureClient,
                        @IdAzureClientSecret,
                        @IdAzureScope,
                        @DsSharepointHostname,
                        @DsSharepointSite,
                        @DsSharepointDriveId,
                        @DsSharepointFolderId,
                        @DsSharepointFolderPath,
                        @IdDifyKnowledge,
                        @IsAtivo,
                        now(),
                        now()
                    )
                    RETURNING
                        id_configuracao_repositorio AS IdConfiguracaoRepositorio,
                        id_empresa                  AS IdEmpresa,
                        nm_repositorio              AS NmRepositorio,
                        cd_azure_tenant_id          AS CdAzureTenantId,
                        id_azure_client             AS IdAzureClient,
                        id_azure_client_secret      AS IdAzureClientSecretProtected,
                        id_azure_scope              AS IdAzureScope,
                        ds_sharepoint_hostname      AS DsSharepointHostname,
                        ds_sharepoint_site          AS DsSharepointSite,
                        ds_sharepoint_drive_id      AS DsSharepointDriveId,
                        ds_sharepoint_folder_id     AS DsSharepointFolderId,
                        ds_sharepoint_folder_path   AS DsSharepointFolderPath,
                        id_dify_knowledge           AS IdDifyKnowledge,
                        is_ativo                    AS IsAtivo,
                        dt_criacao                  AS DtCriacao,
                        dt_atualizacao              AS DtAtualizacao;
                    """;

                var repoRow = await conn.QuerySingleAsync<RepositorioDbRow>(
                    new CommandDefinition(
                        insertRepoSql,
                        new
                        {
                            IdEmpresa = idEmpresa,
                            NmRepositorio = payload.NmRepositorio,
                            CdAzureTenantId = payload.TenantId,
                            IdAzureClient = payload.AzureClientId,
                            IdAzureClientSecret = protectedSecretToSave,
                            IdAzureScope = payload.AzureScope,
                            DsSharepointHostname = payload.SharepointHostname,
                            DsSharepointSite = payload.SharepointSite,
                            DsSharepointDriveId = payload.SharepointDriveId,
                            DsSharepointFolderId = payload.SharepointFolderId,
                            DsSharepointFolderPath = payload.SharepointFolderPath,
                            IdDifyKnowledge = difyKnowledgeId,
                            IsAtivo = payload.IsAtivo
                        },
                        transaction: tx,
                        cancellationToken: ct));

                await tx.CommitAsync(ct);

                return Results.Ok(MapToResponse(repoRow));
            }
            catch (Exception ex)
            {
                _ = await difyService.ExcluirKnowledgeAsync(
                    difyCfg.ApiKey,
                    difyKnowledgeId,
                    CancellationToken.None);

                return Results.Problem(
                    title: "Erro ao salvar configuração de repositório",
                    detail: $"Falha ao persistir o repositório: {ex.Message}",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithSummary("Inclui um novo repositório para a empresa")
        .Produces<ConfiguracaoRepositorioResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/repositorio/{id:guid}", async (
            Guid id,
            HttpContext httpContext,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] DifyKnowledgeService difyService,
            [FromServices] AzureSecretProtector secretProtector,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            RepositorioPayload payload;
            try
            {
                payload = await ReadPayloadAsync(httpContext, defaultIsAtivo: true, ct);
            }
            catch (JsonException)
            {
                return Results.BadRequest(new { error = "JSON inválido no corpo da requisição." });
            }

            await using var conn = await db.OpenConnectionAsync(ct);

            const string selectExistingSql = """
                SELECT
                    nm_repositorio,
                    id_azure_client_secret,
                    id_dify_knowledge
                FROM tb_configuracoes_repositorio
                WHERE id_configuracao_repositorio = @Id
                  AND id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var existing = await conn.QuerySingleOrDefaultAsync<RepositorioExistenteRow>(
                new CommandDefinition(selectExistingSql, new { Id = id, IdEmpresa = idEmpresa }, cancellationToken: ct));

            if (existing is null)
                return Results.NotFound(new { error = "Repositório não encontrado para esta empresa." });

            var nomeAtual = (existing.nm_repositorio ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(payload.NmRepositorio) &&
                !string.Equals(payload.NmRepositorio.Trim(), nomeAtual, StringComparison.Ordinal))
            {
                return Results.BadRequest(new { error = "Não é permitido alterar o nome do repositório na edição." });
            }

            var difyKnowledgeId = string.IsNullOrWhiteSpace(existing.id_dify_knowledge)
                ? null
                : existing.id_dify_knowledge.Trim();

            string? difyApiKeyUsada = null;
            var knowledgeCriadoNestaChamada = false;

            if (string.IsNullOrWhiteSpace(difyKnowledgeId))
            {
                var empresaAtual = await ObterEmpresaAlvoAsync(conn, idEmpresa, ct);
                var apelidoEmpresa = (empresaAtual?.nm_apelido_empresa ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(apelidoEmpresa))
                    return Results.BadRequest(new { error = "A empresa não possui apelido configurado para criar o Knowledge no Dify." });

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
                        nomeAtual,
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

            var protectedSecretToSave = !string.IsNullOrWhiteSpace(payload.AzureClientSecretPlain)
                ? secretProtector.Protect(payload.AzureClientSecretPlain)
                : existing.id_azure_client_secret;

            const string updateSql = """
                UPDATE tb_configuracoes_repositorio
                SET
                    cd_azure_tenant_id        = @CdAzureTenantId,
                    id_azure_client           = @IdAzureClient,
                    id_azure_client_secret    = @IdAzureClientSecret,
                    id_azure_scope            = @IdAzureScope,
                    ds_sharepoint_hostname    = @DsSharepointHostname,
                    ds_sharepoint_site        = @DsSharepointSite,
                    ds_sharepoint_drive_id    = @DsSharepointDriveId,
                    ds_sharepoint_folder_id   = @DsSharepointFolderId,
                    ds_sharepoint_folder_path = @DsSharepointFolderPath,
                    id_dify_knowledge         = @IdDifyKnowledge,
                    is_ativo                  = @IsAtivo,
                    dt_atualizacao            = now()
                WHERE id_configuracao_repositorio = @Id
                  AND id_empresa = @IdEmpresa
                RETURNING
                    id_configuracao_repositorio AS IdConfiguracaoRepositorio,
                    id_empresa                  AS IdEmpresa,
                    nm_repositorio              AS NmRepositorio,
                    cd_azure_tenant_id          AS CdAzureTenantId,
                    id_azure_client             AS IdAzureClient,
                    id_azure_client_secret      AS IdAzureClientSecretProtected,
                    id_azure_scope              AS IdAzureScope,
                    ds_sharepoint_hostname      AS DsSharepointHostname,
                    ds_sharepoint_site          AS DsSharepointSite,
                    ds_sharepoint_drive_id      AS DsSharepointDriveId,
                    ds_sharepoint_folder_id     AS DsSharepointFolderId,
                    ds_sharepoint_folder_path   AS DsSharepointFolderPath,
                    id_dify_knowledge           AS IdDifyKnowledge,
                    is_ativo                    AS IsAtivo,
                    dt_criacao                  AS DtCriacao,
                    dt_atualizacao              AS DtAtualizacao;
                """;

            try
            {
                var updatedRow = await conn.QuerySingleOrDefaultAsync<RepositorioDbRow>(
                    new CommandDefinition(
                        updateSql,
                        new
                        {
                            Id = id,
                            IdEmpresa = idEmpresa,
                            CdAzureTenantId = payload.TenantId,
                            IdAzureClient = payload.AzureClientId,
                            IdAzureClientSecret = protectedSecretToSave,
                            IdAzureScope = payload.AzureScope,
                            DsSharepointHostname = payload.SharepointHostname,
                            DsSharepointSite = payload.SharepointSite,
                            DsSharepointDriveId = payload.SharepointDriveId,
                            DsSharepointFolderId = payload.SharepointFolderId,
                            DsSharepointFolderPath = payload.SharepointFolderPath,
                            IdDifyKnowledge = difyKnowledgeId,
                            IsAtivo = payload.IsAtivo
                        },
                        cancellationToken: ct));

                return updatedRow is null
                    ? Results.NotFound(new { error = "Repositório não encontrado para esta empresa." })
                    : Results.Ok(MapToResponse(updatedRow));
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
                    title: "Erro ao atualizar configuração de repositório",
                    detail: $"Falha ao atualizar o repositório: {ex.Message}",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithSummary("Atualiza um repositório específico da empresa sem alterar o nome nem o Knowledge existente")
        .Produces<ConfiguracaoRepositorioResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/repositorio/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] DifyKnowledgeService difyService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            var resultado = await conn.QuerySingleOrDefaultAsync<(bool Found, string? DifyId)>(
                new CommandDefinition(
                    """
                    WITH deleted AS (
                        DELETE FROM tb_configuracoes_repositorio
                        WHERE id_configuracao_repositorio = @Id
                          AND id_empresa = @IdEmpresa
                        RETURNING id_dify_knowledge
                    )
                    SELECT EXISTS(SELECT 1 FROM deleted) AS Found,
                           (SELECT id_dify_knowledge FROM deleted LIMIT 1) AS DifyId;
                    """,
                    new { Id = id, IdEmpresa = idEmpresa },
                    cancellationToken: ct));

            if (!resultado.Found)
                return Results.NotFound(new { error = "Repositório não encontrado para esta empresa." });

            var difyKnowledgeIdRemovido = resultado.DifyId?.Trim();
            string? avisoDify = null;

            if (!string.IsNullOrWhiteSpace(difyKnowledgeIdRemovido))
            {
                var difyApiKey = await difyService.ObterApiKeyGlobalAsync(db, ct);
                avisoDify = await difyService.ExcluirKnowledgeAsync(
                    difyApiKey,
                    difyKnowledgeIdRemovido,
                    ct);
            }

            return Results.Ok(new
            {
                id_configuracao_repositorio = id,
                id_empresa = idEmpresa,
                removido = true,
                id_dify_knowledge_removido = difyKnowledgeIdRemovido,
                aviso_dify = avisoDify
            });
        })
        .WithSummary("Exclui um repositório específico da empresa e seu Knowledge no Dify")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<EmpresaRepositorioTargetRow?> ObterEmpresaAlvoAsync(
        System.Data.Common.DbConnection conn,
        Guid idEmpresa,
        CancellationToken ct)
    {
        const string selectEmpresaSql = """
            SELECT
                id_empresa,
                nm_apelido_empresa,
                is_active_empresa
            FROM tb_empresas
            WHERE id_empresa = @IdEmpresa
            LIMIT 1;
            """;

        return await conn.QuerySingleOrDefaultAsync<EmpresaRepositorioTargetRow>(
            new CommandDefinition(selectEmpresaSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));
    }

    private static async Task<RepositorioPayload> ReadPayloadAsync(
        HttpContext httpContext,
        bool defaultIsAtivo,
        CancellationToken ct)
    {
        string? nmRepositorio = null;
        string? tenantId = null;
        string? azureClientId = null;
        string? azureClientSecretPlain = null;
        string? azureScope = null;
        string? sharepointHostname = null;
        string? sharepointSite = null;
        string? sharepointDriveId = null;
        string? sharepointFolderId = null;
        string? sharepointFolderPath = null;
        bool isAtivo = defaultIsAtivo;

        if (httpContext.Request.ContentLength is > 0)
        {
            using var doc = await JsonDocument.ParseAsync(httpContext.Request.Body, cancellationToken: ct);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                nmRepositorio = ReadOptionalString(root, "nm_repositorio", "nmRepositorio");
                tenantId = ReadOptionalString(root, "cd_azure_tenant_id", "cdAzureTenantId");
                azureClientId = ReadOptionalString(root, "id_azure_client", "idAzureClient");
                azureClientSecretPlain = ReadOptionalString(root, "id_azure_client_secret", "idAzureClientSecret");
                azureScope = ReadOptionalString(root, "id_azure_scope", "idAzureScope");
                sharepointHostname = ReadOptionalString(root, "ds_sharepoint_hostname", "dsSharepointHostname");
                sharepointSite = ReadOptionalString(root, "ds_sharepoint_site", "dsSharepointSite");
                sharepointDriveId = ReadOptionalString(root, "ds_sharepoint_drive_id", "dsSharepointDriveId");
                sharepointFolderId = ReadOptionalString(root, "ds_sharepoint_folder_id", "dsSharepointFolderId");
                sharepointFolderPath = ReadOptionalString(root, "ds_sharepoint_folder_path", "dsSharepointFolderPath");

                if (root.TryGetProperty("is_ativo", out var activeSnake) &&
                    (activeSnake.ValueKind == JsonValueKind.True || activeSnake.ValueKind == JsonValueKind.False))
                {
                    isAtivo = activeSnake.GetBoolean();
                }
                else if (root.TryGetProperty("isAtivo", out var activeCamel) &&
                         (activeCamel.ValueKind == JsonValueKind.True || activeCamel.ValueKind == JsonValueKind.False))
                {
                    isAtivo = activeCamel.GetBoolean();
                }
            }
        }

        return new RepositorioPayload(
            NmRepositorio: nmRepositorio,
            TenantId: tenantId,
            AzureClientId: azureClientId,
            AzureClientSecretPlain: azureClientSecretPlain,
            AzureScope: azureScope,
            SharepointHostname: sharepointHostname,
            SharepointSite: sharepointSite,
            SharepointDriveId: sharepointDriveId,
            SharepointFolderId: sharepointFolderId,
            SharepointFolderPath: sharepointFolderPath,
            IsAtivo: isAtivo
        );
    }

    private static ConfiguracaoRepositorioResponse MapToResponse(RepositorioDbRow row)
    {
        return new ConfiguracaoRepositorioResponse(
            IdConfiguracaoRepositorio: row.IdConfiguracaoRepositorio,
            IdEmpresa: row.IdEmpresa,
            NmRepositorio: row.NmRepositorio,
            CdAzureTenantId: row.CdAzureTenantId,
            IdAzureClient: row.IdAzureClient,
            IdAzureScope: row.IdAzureScope,
            HasAzureClientSecret: !string.IsNullOrWhiteSpace(row.IdAzureClientSecretProtected),
            DsSharepointHostname: row.DsSharepointHostname,
            DsSharepointSite: row.DsSharepointSite,
            DsSharepointDriveId: row.DsSharepointDriveId,
            DsSharepointFolderId: row.DsSharepointFolderId,
            DsSharepointFolderPath: row.DsSharepointFolderPath,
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