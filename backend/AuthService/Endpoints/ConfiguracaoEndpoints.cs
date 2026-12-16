using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

/// <summary>
/// Endpoints de configuração da Evolution API e de repositórios/Dify Knowledge por empresa.
/// </summary>
public static class ConfiguracaoEndpoints
{
    private const string EvolutionCreateUrl = "http://evolution.huginn.tec.br/instance/create";
    private const string EvolutionConnectState = "http://evolution.huginn.tec.br/instance/connectionState";
    private const string EvolutionConnect = "http://evolution.huginn.tec.br/instance/connect";
    private const string EvolutionDeleteUrl = "http://evolution.huginn.tec.br/instance/delete";
    private const string DifyCreateDatasetUrl = "https://api-dify.huginn.tec.br/service/api/v1/datasets";

    private sealed record EmpresaApelidoRow(
        string nm_apelido_empresa,
        bool is_active_empresa
    );

    private sealed record EvolutionConnectResult(
        string? QrcodeBase64,
        string? PairingCode
    );

    public sealed record RemocaoInstanciaResultado(
        bool Sucesso,
        string? NmInstanciaEvolution,
        bool ConfiguracaoRemovida,
        string? AvisoEvolution
    );

    private sealed record DifyGlobalConfigRow(
        string? ds_dify_apikey,
        string? ds_embedding_model,
        string? ds_embedding_model_provider
    );

    private sealed record ParsedEvolutionPayload(
        string InstanceName,
        string? InstanceId,
        string Integration,
        string Status,
        string? Token,
        string? QrcodeBase64,
        string? PairingCode
    );

    private sealed record EmpresaRepositorioTargetRow(
        Guid id_empresa,
        string? nm_apelido_empresa,
        bool is_active_empresa,
        string? id_dify_knowledge
    );

    /// <summary>
    /// Mapeia os endpoints de configuração e integração com a Evolution API e repositórios sob /api/configuracao.
    /// </summary>
    public static IEndpointRouteBuilder MapConfiguracaoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/configuracao")
            .WithTags("Configuração")
            .RequireAuthorization("AdminPolicy");

        // Consulta a configuração da empresa e sincroniza o status da instância na Evolution API.
        group.MapGet("/evolution", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] IHttpClientFactory httpClientFactory,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            var cleanApiKey = await ObterApiKeyGlobalAsync(conn, ct);

            const string selectConfigSql = """
                SELECT
                    id_configuracao_evolution AS IdConfiguracaoEvolution,
                    id_empresa                AS IdEmpresa,
                    nm_instancia_evolution    AS NmInstanciaEvolution,
                    ds_instance_id            AS DsInstanceId,
                    ds_integracao             AS DsIntegracao,
                    ds_status_conexao         AS DsStatusConexao,
                    ds_token_instancia        AS DsTokenInstancia,
                    ds_qrcode_base64          AS DsQrcodeBase64,
                    ds_pairing_code           AS DsPairingCode,
                    nr_tentativas_sync        AS NrTentativasSync,
                    is_ativo                  AS IsAtivo,
                    dt_criacao                AS DtCriacao,
                    dt_atualizacao            AS DtAtualizacao
                FROM tb_configuracoes_evolution
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var configRow = await conn.QuerySingleOrDefaultAsync<ConfiguracaoEvolutionResponse>(
                new CommandDefinition(selectConfigSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            if (configRow is null)
            {
                return Results.Ok(new
                {
                    id_empresa = idEmpresa,
                    ds_status_conexao = "Aguardando criação"
                });
            }

            var statusConexao = string.IsNullOrWhiteSpace(configRow.DsStatusConexao)
                ? "Aguardando criação"
                : configRow.DsStatusConexao.Trim();

            if (!string.IsNullOrWhiteSpace(configRow.NmInstanciaEvolution) && !string.IsNullOrWhiteSpace(cleanApiKey))
            {
                var liveState = await ConsultarEstadoInstanciaEvolutionAsync(
                    httpClientFactory,
                    cleanApiKey,
                    configRow.NmInstanciaEvolution,
                    ct);

                if (!string.IsNullOrWhiteSpace(liveState))
                {
                    const string updateStatusSql = """
                        UPDATE tb_configuracoes_evolution
                        SET ds_status_conexao = @StatusConexao,
                            dt_atualizacao = now()
                        WHERE id_empresa = @IdEmpresa;
                        """;

                    await conn.ExecuteAsync(
                        new CommandDefinition(
                            updateStatusSql,
                            new { StatusConexao = liveState.Trim(), IdEmpresa = idEmpresa },
                            cancellationToken: ct));

                    statusConexao = liveState.Trim();
                }
            }

            return Results.Ok(configRow with { DsStatusConexao = statusConexao });
        })
        .WithSummary("Consulta a configuração da empresa e sincroniza o status da instância na Evolution API")
        .Produces<ConfiguracaoEvolutionResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        // Solicita um novo QR Code no endpoint connect da Evolution API e atualiza o banco de dados.
        group.MapPost("/evolution/qrcode/refresh", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] IHttpClientFactory httpClientFactory,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string selectConfigSql = """
                SELECT
                    id_configuracao_evolution AS IdConfiguracaoEvolution,
                    id_empresa                AS IdEmpresa,
                    nm_instancia_evolution    AS NmInstanciaEvolution,
                    ds_instance_id            AS DsInstanceId,
                    ds_integracao             AS DsIntegracao,
                    ds_status_conexao         AS DsStatusConexao,
                    ds_token_instancia        AS DsTokenInstancia,
                    ds_qrcode_base64          AS DsQrcodeBase64,
                    ds_pairing_code           AS DsPairingCode,
                    nr_tentativas_sync        AS NrTentativasSync,
                    is_ativo                  AS IsAtivo,
                    dt_criacao                AS DtCriacao,
                    dt_atualizacao            AS DtAtualizacao
                FROM tb_configuracoes_evolution
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var configRow = await conn.QuerySingleOrDefaultAsync<ConfiguracaoEvolutionResponse>(
                new CommandDefinition(selectConfigSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            if (configRow is null || string.IsNullOrWhiteSpace(configRow.NmInstanciaEvolution))
            {
                return Results.NotFound(new
                {
                    error = "Nenhuma instância Evolution configurada para esta empresa."
                });
            }

            var cleanApiKey = await ObterApiKeyGlobalAsync(conn, ct);
            if (string.IsNullOrWhiteSpace(cleanApiKey))
            {
                return Results.Problem(
                    title: "Configuração global ausente",
                    detail: "Chave ds_evolution_apikey não encontrada em tb_configuracoes_globais.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            var connectResult = await ConsultarConnectEvolutionAsync(
                httpClientFactory,
                cleanApiKey,
                configRow.NmInstanciaEvolution,
                ct);

            if (connectResult is null || string.IsNullOrWhiteSpace(connectResult.QrcodeBase64))
            {
                return Results.BadRequest(new
                {
                    error = "Não foi possível obter um novo QR Code na Evolution API no momento."
                });
            }

            const string updateQrSql = """
                UPDATE tb_configuracoes_evolution
                SET ds_qrcode_base64 = @DsQrcodeBase64,
                    ds_pairing_code  = COALESCE(@DsPairingCode, ds_pairing_code),
                    dt_atualizacao   = now()
                WHERE id_empresa = @IdEmpresa
                RETURNING
                    id_configuracao_evolution AS IdConfiguracaoEvolution,
                    id_empresa                AS IdEmpresa,
                    nm_instancia_evolution    AS NmInstanciaEvolution,
                    ds_instance_id            AS DsInstanceId,
                    ds_integracao             AS DsIntegracao,
                    ds_status_conexao         AS DsStatusConexao,
                    ds_token_instancia        AS DsTokenInstancia,
                    ds_qrcode_base64          AS DsQrcodeBase64,
                    ds_pairing_code           AS DsPairingCode,
                    nr_tentativas_sync        AS NrTentativasSync,
                    is_ativo                  AS IsAtivo,
                    dt_criacao                AS DtCriacao,
                    dt_atualizacao            AS DtAtualizacao;
                """;

            var updatedRow = await conn.QuerySingleOrDefaultAsync<ConfiguracaoEvolutionResponse>(
                new CommandDefinition(
                    updateQrSql,
                    new
                    {
                        IdEmpresa = idEmpresa,
                        DsQrcodeBase64 = connectResult.QrcodeBase64.Trim(),
                        DsPairingCode = string.IsNullOrWhiteSpace(connectResult.PairingCode)
                            ? null
                            : connectResult.PairingCode.Trim()
                    },
                    cancellationToken: ct));

            return Results.Ok(updatedRow ?? configRow with
            {
                DsQrcodeBase64 = connectResult.QrcodeBase64.Trim(),
                DsPairingCode = string.IsNullOrWhiteSpace(connectResult.PairingCode)
                    ? configRow.DsPairingCode
                    : connectResult.PairingCode.Trim()
            });
        })
        .WithSummary("Consulta o endpoint connect da Evolution API e atualiza o QR Code no banco")
        .Produces<ConfiguracaoEvolutionResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // Cria a instância na Evolution API com base no apelido da empresa e salva/atualiza a configuração.
        group.MapPost("/evolution/instancia", async (
            HttpContext httpContext,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] IHttpClientFactory httpClientFactory,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            var evolutionApiKey = await ObterApiKeyGlobalAsync(conn, ct);
            if (string.IsNullOrWhiteSpace(evolutionApiKey))
            {
                return Results.Problem(
                    title: "Configuração global ausente",
                    detail: "Chave ds_evolution_apikey não encontrada em tb_configuracoes_globais.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            const string empresaSql = """
                SELECT nm_apelido_empresa, is_active_empresa
                FROM tb_empresas
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var empresa = await conn.QuerySingleOrDefaultAsync<EmpresaApelidoRow>(
                empresaSql,
                new { IdEmpresa = idEmpresa });

            if (empresa is null)
                return Results.NotFound(new { error = "Empresa do usuário autenticado não encontrada." });

            if (!empresa.is_active_empresa)
                return Results.BadRequest(new { error = "Empresa inativa. Não é possível criar instância na Evolution API." });

            var instanceName = empresa.nm_apelido_empresa?.Trim();
            if (string.IsNullOrWhiteSpace(instanceName))
                return Results.BadRequest(new { error = "A empresa não possui nm_apelido_empresa configurado para nomear a instância." });

            var integration = "WHATSAPP-BAILEYS";
            var qrcode = true;

            if (httpContext.Request.ContentLength is > 0)
            {
                try
                {
                    using var doc = await JsonDocument.ParseAsync(httpContext.Request.Body, cancellationToken: ct);
                    var root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Object)
                    {
                        if (root.TryGetProperty("ds_integracao", out var intSnake) && intSnake.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(intSnake.GetString()))
                            integration = intSnake.GetString()!.Trim();
                        else if (root.TryGetProperty("dsIntegracao", out var intCamel) && intCamel.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(intCamel.GetString()))
                            integration = intCamel.GetString()!.Trim();
                        else if (root.TryGetProperty("integration", out var intEvo) && intEvo.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(intEvo.GetString()))
                            integration = intEvo.GetString()!.Trim();

                        if (root.TryGetProperty("qrcode", out var qrEl) && (qrEl.ValueKind == JsonValueKind.True || qrEl.ValueKind == JsonValueKind.False))
                            qrcode = qrEl.GetBoolean();
                    }
                }
                catch (JsonException)
                {
                    return Results.BadRequest(new { error = "JSON inválido no corpo da requisição." });
                }
            }

            var payloadObj = new
            {
                instanceName,
                qrcode,
                integration
            };

            var payloadJson = JsonSerializer.Serialize(payloadObj);
            var client = httpClientFactory.CreateClient();

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, EvolutionCreateUrl);
            httpRequest.Headers.TryAddWithoutValidation("apikey", evolutionApiKey.Trim());
            httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            httpRequest.Content = new StringContent(payloadJson, Encoding.UTF8, "application/json");

            using var httpResponse = await client.SendAsync(httpRequest, ct);
            var responseBody = await httpResponse.Content.ReadAsStringAsync(ct);

            if (!httpResponse.IsSuccessStatusCode)
            {
                return Results.BadRequest(new
                {
                    error = $"Falha ao criar instância na Evolution API ({(int)httpResponse.StatusCode}).",
                    details = IsValidJson(responseBody) ? JsonSerializer.Deserialize<object>(responseBody) : responseBody
                });
            }

            var parsed = ParseEvolutionResponse(responseBody, instanceName, integration);

            const string upsertSql = """
                INSERT INTO tb_configuracoes_evolution (
                    id_empresa,
                    nm_instancia_evolution,
                    ds_instance_id,
                    ds_integracao,
                    ds_status_conexao,
                    ds_token_instancia,
                    ds_qrcode_base64,
                    ds_pairing_code,
                    ds_resposta_json,
                    nr_tentativas_sync,
                    is_ativo,
                    dt_criacao,
                    dt_atualizacao
                )
                VALUES (
                    @IdEmpresa,
                    @NmInstanciaEvolution,
                    @DsInstanceId,
                    @DsIntegracao,
                    @DsStatusConexao,
                    @DsTokenInstancia,
                    @DsQrcodeBase64,
                    @DsPairingCode,
                    CAST(@DsRespostaJson AS jsonb),
                    1,
                    true,
                    now(),
                    now()
                )
                ON CONFLICT (id_empresa)
                DO UPDATE SET
                    nm_instancia_evolution = EXCLUDED.nm_instancia_evolution,
                    ds_instance_id         = COALESCE(EXCLUDED.ds_instance_id, tb_configuracoes_evolution.ds_instance_id),
                    ds_integracao          = EXCLUDED.ds_integracao,
                    ds_status_conexao      = COALESCE(EXCLUDED.ds_status_conexao, tb_configuracoes_evolution.ds_status_conexao),
                    ds_token_instancia     = COALESCE(EXCLUDED.ds_token_instancia, tb_configuracoes_evolution.ds_token_instancia),
                    ds_qrcode_base64       = COALESCE(EXCLUDED.ds_qrcode_base64, tb_configuracoes_evolution.ds_qrcode_base64),
                    ds_pairing_code        = COALESCE(EXCLUDED.ds_pairing_code, tb_configuracoes_evolution.ds_pairing_code),
                    ds_resposta_json       = EXCLUDED.ds_resposta_json,
                    nr_tentativas_sync     = tb_configuracoes_evolution.nr_tentativas_sync + 1,
                    is_ativo               = true,
                    dt_atualizacao         = now()
                RETURNING
                    id_configuracao_evolution AS IdConfiguracaoEvolution,
                    id_empresa                AS IdEmpresa,
                    nm_instancia_evolution    AS NmInstanciaEvolution,
                    ds_instance_id            AS DsInstanceId,
                    ds_integracao             AS DsIntegracao,
                    ds_status_conexao         AS DsStatusConexao,
                    ds_token_instancia        AS DsTokenInstancia,
                    ds_qrcode_base64          AS DsQrcodeBase64,
                    ds_pairing_code           AS DsPairingCode,
                    nr_tentativas_sync        AS NrTentativasSync,
                    is_ativo                  AS IsAtivo,
                    dt_criacao                AS DtCriacao,
                    dt_atualizacao            AS DtAtualizacao;
                """;

            var saved = await conn.QuerySingleAsync<ConfiguracaoEvolutionResponse>(
                upsertSql,
                new
                {
                    IdEmpresa = idEmpresa,
                    NmInstanciaEvolution = parsed.InstanceName,
                    DsInstanceId = parsed.InstanceId,
                    DsIntegracao = parsed.Integration,
                    DsStatusConexao = parsed.Status,
                    DsTokenInstancia = parsed.Token,
                    DsQrcodeBase64 = parsed.QrcodeBase64,
                    DsPairingCode = parsed.PairingCode,
                    DsRespostaJson = IsValidJson(responseBody) ? responseBody : JsonSerializer.Serialize(new { raw = responseBody })
                });

            return Results.Ok(saved);
        })
        .WithSummary("Cria uma instância na Evolution API usando o apelido da empresa e salva em tb_configuracoes_evolution")
        .Produces<ConfiguracaoEvolutionResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // Exclui a instância na Evolution API e remove o registro da empresa na tabela de configuração.
        group.MapDelete("/evolution/instancia", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] IHttpClientFactory httpClientFactory,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            var resultado = await ExcluirInstanciaEConfiguracaoAsync(conn, httpClientFactory, idEmpresa, ct);

            return Results.Ok(new
            {
                id_empresa = idEmpresa,
                nm_instancia_evolution = resultado.NmInstanciaEvolution,
                configuracao_removida = resultado.ConfiguracaoRemovida,
                ds_status_conexao = "Aguardando criação",
                aviso_evolution = resultado.AvisoEvolution
            });
        })
        .WithSummary("Exclui a instância na Evolution API e remove o registro da empresa em tb_configuracoes_evolution")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        // Consulta a configuração de repositório (Azure Tenant ID, SharePoint path) e Dify Knowledge da empresa.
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

            var row = await conn.QuerySingleOrDefaultAsync<ConfiguracaoRepositorioResponse>(
                new CommandDefinition(sql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

            return row is null
                ? Results.NotFound(new { error = "Empresa não encontrada." })
                : Results.Ok(row);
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
            [FromServices] IHttpClientFactory httpClientFactory,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            string? tenantId = null;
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
                const string difyConfigSql = """
                    SELECT
                        ds_dify_apikey,
                        ds_embedding_model,
                        ds_embedding_model_provider
                    FROM tb_configuracoes_globais
                    WHERE ds_dify_apikey IS NOT NULL
                      AND BTRIM(ds_dify_apikey) <> ''
                    LIMIT 1;
                    """;

                var difyCfg = await conn.QuerySingleOrDefaultAsync<DifyGlobalConfigRow>(
                    new CommandDefinition(difyConfigSql, cancellationToken: ct));

                if (difyCfg is null || string.IsNullOrWhiteSpace(difyCfg.ds_dify_apikey))
                {
                    return Results.Problem(
                        title: "Configuração global ausente",
                        detail: "Chave ds_dify_apikey não encontrada em tb_configuracoes_globais.",
                        statusCode: StatusCodes.Status500InternalServerError);
                }

                difyApiKeyUsada = difyCfg.ds_dify_apikey.Trim();

                try
                {
                    difyKnowledgeId = await CriarKnowledgeDifyAsync(
                        httpClientFactory,
                        difyApiKeyUsada,
                        apelidoEmpresa,
                        difyCfg.ds_embedding_model,
                        difyCfg.ds_embedding_model_provider,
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

                // Persiste o id_dify_knowledge na respectiva empresa em tb_empresas.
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
                            ds_sharepoint_path,
                            is_ativo,
                            dt_criacao,
                            dt_atualizacao
                        )
                        VALUES (
                            @IdEmpresa,
                            @CdAzureTenantId,
                            @DsSharepointPath,
                            @IsAtivo,
                            now(),
                            now()
                        )
                        ON CONFLICT (id_empresa)
                        DO UPDATE SET
                            cd_azure_tenant_id = EXCLUDED.cd_azure_tenant_id,
                            ds_sharepoint_path = EXCLUDED.ds_sharepoint_path,
                            is_ativo           = EXCLUDED.is_ativo,
                            dt_atualizacao     = now()
                        RETURNING
                            id_configuracao_repositorio,
                            id_empresa,
                            cd_azure_tenant_id,
                            ds_sharepoint_path,
                            is_ativo,
                            dt_criacao,
                            dt_atualizacao
                    )
                    SELECT
                        u.id_configuracao_repositorio AS IdConfiguracaoRepositorio,
                        u.id_empresa                  AS IdEmpresa,
                        u.cd_azure_tenant_id          AS CdAzureTenantId,
                        u.ds_sharepoint_path          AS DsSharepointPath,
                        e.id_dify_knowledge           AS IdDifyKnowledge,
                        u.is_ativo                    AS IsAtivo,
                        u.dt_criacao                  AS DtCriacao,
                        u.dt_atualizacao              AS DtAtualizacao
                    FROM upserted u
                    INNER JOIN tb_empresas e ON e.id_empresa = u.id_empresa;
                    """;

                var repoRow = await conn.QuerySingleAsync<ConfiguracaoRepositorioResponse>(
                    new CommandDefinition(
                        upsertRepoSql,
                        new
                        {
                            IdEmpresa = idEmpresa,
                            CdAzureTenantId = tenantId,
                            DsSharepointPath = sharepointPath,
                            IsAtivo = isAtivo
                        },
                        transaction: tx,
                        cancellationToken: ct));

                await tx.CommitAsync(ct);

                return Results.Ok(repoRow);
            }
            catch (Exception ex)
            {
                // Se o Knowledge acabou de ser criado no Dify nesta requisição e a persistência falhou,
                // tenta remover o dataset recém-criado para evitar deixar recurso órfão no Dify.
                if (knowledgeCriadoNestaChamada && !string.IsNullOrWhiteSpace(difyKnowledgeId))
                {
                    _ = await ExcluirKnowledgeDifyAsync(
                        httpClientFactory,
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
            [FromServices] IHttpClientFactory httpClientFactory,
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
                const string difyApiKeySql = """
                    SELECT ds_dify_apikey
                    FROM tb_configuracoes_globais
                    WHERE ds_dify_apikey IS NOT NULL
                      AND BTRIM(ds_dify_apikey) <> ''
                    LIMIT 1;
                    """;

                var difyApiKey = (await conn.ExecuteScalarAsync<string?>(
                    new CommandDefinition(difyApiKeySql, cancellationToken: ct)))?.Trim();

                avisoDify = await ExcluirKnowledgeDifyAsync(
                    httpClientFactory,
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
                ds_sharepoint_path = (string?)null,
                id_dify_knowledge = (string?)null
            });
        })
        .WithSummary("Exclui o Knowledge no Dify, remove a configuração de repositório e limpa o Dify Knowledge")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    /// <summary>
    /// Busca a chave global da Evolution API em tb_configuracoes_globais.
    /// </summary>
    private static async Task<string?> ObterApiKeyGlobalAsync(DbConnection conn, CancellationToken ct)
    {
        const string apiKeySql = """
            SELECT ds_evolution_apikey
            FROM tb_configuracoes_globais
            WHERE ds_evolution_apikey IS NOT NULL
              AND BTRIM(ds_evolution_apikey) <> ''
            LIMIT 1;
            """;

        var apiKey = await conn.ExecuteScalarAsync<string?>(
            new CommandDefinition(apiKeySql, cancellationToken: ct));

        return apiKey?.Trim();
    }

    /// <summary>
    /// Remove a instância na Evolution API (registrando aviso sem abortar em falhas) e apaga o registro da empresa em tb_configuracoes_evolution.
    /// </summary>
    public static async Task<RemocaoInstanciaResultado> ExcluirInstanciaEConfiguracaoAsync(
        DbConnection conn,
        IHttpClientFactory httpClientFactory,
        Guid idEmpresa,
        CancellationToken ct)
    {
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        const string selectInstanciaSql = """
            SELECT nm_instancia_evolution
            FROM tb_configuracoes_evolution
            WHERE id_empresa = @IdEmpresa
            LIMIT 1;
            """;

        var instanceName = (await conn.ExecuteScalarAsync<string?>(
            new CommandDefinition(selectInstanciaSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct)))?.Trim();

        string? avisoEvolution = null;

        if (!string.IsNullOrWhiteSpace(instanceName))
        {
            var cleanApiKey = await ObterApiKeyGlobalAsync(conn, ct);

            if (string.IsNullOrWhiteSpace(cleanApiKey))
            {
                avisoEvolution = "Não foi possível excluir a instância no Evolution: chave ds_evolution_apikey não configurada em tb_configuracoes_globais.";
            }
            else
            {
                var deleteUrl = $"{EvolutionDeleteUrl.TrimEnd('/')}/{Uri.EscapeDataString(instanceName)}";
                var client = httpClientFactory.CreateClient();

                try
                {
                    using var httpRequest = new HttpRequestMessage(HttpMethod.Delete, deleteUrl);
                    httpRequest.Headers.TryAddWithoutValidation("apikey", cleanApiKey);
                    httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                    using var httpResponse = await client.SendAsync(httpRequest, ct);
                    if (!httpResponse.IsSuccessStatusCode && httpResponse.StatusCode != HttpStatusCode.NotFound)
                    {
                        var details = await httpResponse.Content.ReadAsStringAsync(ct);
                        avisoEvolution = $"Não foi possível excluir a instância '{instanceName}' no Evolution (HTTP {(int)httpResponse.StatusCode}): {details}";
                    }
                }
                catch (Exception ex)
                {
                    avisoEvolution = $"Não foi possível excluir a instância '{instanceName}' no Evolution: {ex.Message}";
                }
            }
        }

        const string deleteConfigSql = """
            DELETE FROM tb_configuracoes_evolution
            WHERE id_empresa = @IdEmpresa;
            """;

        var deletedRows = await conn.ExecuteAsync(
            new CommandDefinition(deleteConfigSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

        return new RemocaoInstanciaResultado(
            Sucesso: true,
            NmInstanciaEvolution: instanceName,
            ConfiguracaoRemovida: deletedRows > 0,
            AvisoEvolution: avisoEvolution
        );
    }

    /// <summary>
    /// Consulta GET /instance/connect/{nomeInstancia} na Evolution API para obter o QR Code e o pairing code mais recentes.
    /// </summary>
    private static async Task<EvolutionConnectResult?> ConsultarConnectEvolutionAsync(
        IHttpClientFactory httpClientFactory,
        string apiKey,
        string nomeInstancia,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(nomeInstancia))
            return null;

        var url = $"{EvolutionConnect.TrimEnd('/')}/{Uri.EscapeDataString(nomeInstancia.Trim())}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("apikey", apiKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            var client = httpClientFactory.CreateClient();
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var qrcodeObj = root.TryGetProperty("qrcode", out var qrEl) && qrEl.ValueKind == JsonValueKind.Object
                ? qrEl
                : root;

            var qrcodeBase64 = GetString(qrcodeObj, "base64")
                ?? GetString(qrcodeObj, "code")
                ?? GetString(root, "base64")
                ?? GetString(root, "code");

            var pairingCode = GetString(qrcodeObj, "pairingCode")
                ?? GetString(root, "pairingCode");

            if (string.IsNullOrWhiteSpace(qrcodeBase64) && string.IsNullOrWhiteSpace(pairingCode))
                return null;

            return new EvolutionConnectResult(qrcodeBase64, pairingCode);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Consulta GET /instance/connectionState/{nomeInstancia} na Evolution API e retorna o estado da instância.
    /// </summary>
    private static async Task<string?> ConsultarEstadoInstanciaEvolutionAsync(
        IHttpClientFactory httpClientFactory,
        string apiKey,
        string nomeInstancia,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(nomeInstancia))
            return null;

        var url = $"{EvolutionConnectState.TrimEnd('/')}/{Uri.EscapeDataString(nomeInstancia.Trim())}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("apikey", apiKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            var client = httpClientFactory.CreateClient();
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            if (root.TryGetProperty("instance", out var instanceEl) && instanceEl.ValueKind == JsonValueKind.Object)
            {
                return GetString(instanceEl, "state") ?? GetString(instanceEl, "status");
            }

            return GetString(root, "state") ?? GetString(root, "status");
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Lê uma propriedade string opcional (em snake_case ou camelCase) de um objeto JSON, normalizando vazios para null.
    /// </summary>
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

    /// <summary>
    /// Verifica se uma string contém um JSON válido.
    /// </summary>
    private static bool IsValidJson(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(raw);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Extrai os campos da resposta de criação da instância na Evolution API com valores de fallback.
    /// </summary>
    private static ParsedEvolutionPayload ParseEvolutionResponse(string rawJson, string fallbackInstanceName, string fallbackIntegration)
    {
        string instanceName = fallbackInstanceName;
        string? instanceId = null;
        string integration = fallbackIntegration;
        string status = "created";
        string? token = null;
        string? qrcodeBase64 = null;
        string? pairingCode = null;

        if (!string.IsNullOrWhiteSpace(rawJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    var instObj = root.TryGetProperty("instance", out var instEl) && instEl.ValueKind == JsonValueKind.Object
                        ? instEl
                        : root;

                    instanceName = GetString(instObj, "instanceName")
                        ?? GetString(instObj, "name")
                        ?? GetString(root, "instanceName")
                        ?? fallbackInstanceName;

                    instanceId = GetString(instObj, "instanceId")
                        ?? GetString(instObj, "id")
                        ?? GetString(root, "instanceId");

                    integration = GetString(instObj, "integration")
                        ?? GetString(root, "integration")
                        ?? fallbackIntegration;

                    status = GetString(instObj, "status")
                        ?? GetString(instObj, "state")
                        ?? GetString(root, "status")
                        ?? "created";

                    token = GetString(root, "hash")
                        ?? GetString(instObj, "token")
                        ?? GetString(instObj, "apikey");

                    if (root.TryGetProperty("hash", out var hashEl) && hashEl.ValueKind == JsonValueKind.Object)
                    {
                        token = GetString(hashEl, "apikey") ?? GetString(hashEl, "token") ?? token;
                    }

                    var qrcodeObj = root.TryGetProperty("qrcode", out var qrEl) && qrEl.ValueKind == JsonValueKind.Object
                        ? qrEl
                        : root;

                    qrcodeBase64 = GetString(qrcodeObj, "base64")
                        ?? GetString(qrcodeObj, "code")
                        ?? GetString(root, "base64")
                        ?? GetString(root, "code");

                    pairingCode = GetString(qrcodeObj, "pairingCode")
                        ?? GetString(root, "pairingCode");
                }
            }
            catch
            {
                // Mantém fallbacks caso o corpo não seja um JSON estruturado
            }
        }

        return new ParsedEvolutionPayload(
            InstanceName: instanceName,
            InstanceId: instanceId,
            Integration: integration,
            Status: status,
            Token: token,
            QrcodeBase64: qrcodeBase64,
            PairingCode: pairingCode
        );
    }

    /// <summary>
    /// Obtém o valor de uma propriedade JSON como string ou número bruto, retornando null se não existir.
    /// </summary>
    private static string? GetString(JsonElement obj, string propName)
    {
        if (obj.ValueKind != JsonValueKind.Object)
            return null;

        if (!obj.TryGetProperty(propName, out var el))
            return null;

        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.GetRawText(),
            _ => null
        };
    }

    /// <summary>
    /// Cria um dataset (Knowledge) no Dify usando o apelido da empresa e as configurações globais de embedding.
    /// Retorna o ID do Knowledge criado ou lança uma exceção descritiva em caso de falha.
    /// </summary>
    private static async Task<string> CriarKnowledgeDifyAsync(
        IHttpClientFactory httpClientFactory,
        string apiKey,
        string apelidoEmpresa,
        string? embeddingModel,
        string? embeddingModelProvider,
        CancellationToken ct)
    {
        var cleanApelido = apelidoEmpresa.Trim();
        var payload = new
        {
            name = cleanApelido,
            description = $"Base de Dados da Empresa {cleanApelido}",
            embedding_model = (embeddingModel ?? string.Empty).Trim(),
            embedding_model_provider = (embeddingModelProvider ?? string.Empty).Trim(),
            permission = "only_me",
            provider = "vendor",
            summary_index_setting = new
            {
                enable = true,
                model_name = "",
                model_provider_name = ""
            }
        };

        var jsonPayload = JsonSerializer.Serialize(payload);
        var client = httpClientFactory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, DifyCreateDatasetUrl)
        {
            Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, ct);
        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Falha ao criar Knowledge no Dify (HTTP {(int)response.StatusCode}): {responseBody}");
        }

        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            var root = doc.RootElement;

            // O Dify costuma retornar o objeto dataset na raiz ("id") ou aninhado em "data.id" / "dataset.id"
            var datasetId = GetString(root, "id");

            if (string.IsNullOrWhiteSpace(datasetId) &&
                root.TryGetProperty("data", out var dataEl) &&
                dataEl.ValueKind == JsonValueKind.Object)
            {
                datasetId = GetString(dataEl, "id");
            }

            if (string.IsNullOrWhiteSpace(datasetId) &&
                root.TryGetProperty("dataset", out var datasetEl) &&
                datasetEl.ValueKind == JsonValueKind.Object)
            {
                datasetId = GetString(datasetEl, "id");
            }

            if (string.IsNullOrWhiteSpace(datasetId))
            {
                throw new InvalidOperationException(
                    "Dify respondeu com sucesso, mas não retornou o ID do Knowledge criado.");
            }

            return datasetId.Trim();
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Resposta JSON inválida ao criar Knowledge no Dify: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Exclui o dataset (Knowledge) no Dify correspondente ao id_dify_knowledge informado.
    /// Retorna null se a exclusão ocorreu ou o dataset não existia (404), ou uma mensagem de aviso em caso de falha.
    /// </summary>
    private static async Task<string?> ExcluirKnowledgeDifyAsync(
        IHttpClientFactory httpClientFactory,
        string? apiKey,
        string? difyKnowledgeId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(difyKnowledgeId))
            return null;

        var cleanId = difyKnowledgeId.Trim();

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return $"Não foi possível excluir o Knowledge '{cleanId}' no Dify: chave ds_dify_apikey não encontrada em tb_configuracoes_globais.";
        }

        var deleteUrl = $"{DifyCreateDatasetUrl.TrimEnd('/')}/{Uri.EscapeDataString(cleanId)}";
        var client = httpClientFactory.CreateClient();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, deleteUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await client.SendAsync(request, ct);
            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound)
                return null;

            var details = await response.Content.ReadAsStringAsync(ct);
            return $"Não foi possível excluir o Knowledge '{cleanId}' no Dify (HTTP {(int)response.StatusCode}): {details}";
        }
        catch (Exception ex)
        {
            return $"Erro ao comunicar com o Dify ao excluir o Knowledge '{cleanId}': {ex.Message}";
        }
    }
}