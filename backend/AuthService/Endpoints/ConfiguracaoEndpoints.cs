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

public static class ConfiguracaoEndpoints
{
    private const string EvolutionCreateUrl = "http://evolution.huginn.tec.br/instance/create";
    private const string EvolutionConnectState = "http://evolution.huginn.tec.br/instance/connectionState";
    private const string EvolutionConnect = "http://evolution.huginn.tec.br/instance/connect";
    private const string EvolutionDeleteUrl = "http://evolution.huginn.tec.br/instance/delete";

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

    /// <summary>
    /// Mapeia os endpoints de configuração e integração com a Evolution API sob /api/configuracao.
    /// </summary>
    public static IEndpointRouteBuilder MapConfiguracaoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/configuracao")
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

            const string apiKeySql = """
                SELECT ds_evolution_apikey
                FROM tb_configuracoes_globais
                WHERE ds_evolution_apikey IS NOT NULL
                  AND BTRIM(ds_evolution_apikey) <> ''
                LIMIT 1;
                """;

            var cleanApiKey = (await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(apiKeySql, cancellationToken: ct)))?.Trim();

            const string selectConfigSql = """
                SELECT
                    id_configuracao_evolution        AS IdConfiguracaoEvolution,
                    id_empresa             AS IdEmpresa,
                    nm_instancia_evolution AS NmInstanciaEvolution,
                    ds_instance_id         AS DsInstanceId,
                    ds_integracao          AS DsIntegracao,
                    ds_status_conexao      AS DsStatusConexao,
                    ds_token_instancia     AS DsTokenInstancia,
                    ds_qrcode_base64       AS DsQrcodeBase64,
                    ds_pairing_code        AS DsPairingCode,
                    nr_tentativas_sync     AS NrTentativasSync,
                    is_ativo               AS IsAtivo,
                    dt_criacao             AS DtCriacao,
                    dt_atualizacao         AS DtAtualizacao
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
                    id_configuracao_evolution        AS IdConfiguracaoEvolution,
                    id_empresa             AS IdEmpresa,
                    nm_instancia_evolution AS NmInstanciaEvolution,
                    ds_instance_id         AS DsInstanceId,
                    ds_integracao          AS DsIntegracao,
                    ds_status_conexao      AS DsStatusConexao,
                    ds_token_instancia     AS DsTokenInstancia,
                    ds_qrcode_base64       AS DsQrcodeBase64,
                    ds_pairing_code        AS DsPairingCode,
                    nr_tentativas_sync     AS NrTentativasSync,
                    is_ativo               AS IsAtivo,
                    dt_criacao             AS DtCriacao,
                    dt_atualizacao         AS DtAtualizacao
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

            const string apiKeySql = """
                SELECT ds_evolution_apikey
                FROM tb_configuracoes_globais
                WHERE ds_evolution_apikey IS NOT NULL
                  AND BTRIM(ds_evolution_apikey) <> ''
                LIMIT 1;
                """;

            var cleanApiKey = (await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(apiKeySql, cancellationToken: ct)))?.Trim();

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
                    id_configuracao_evolution        AS IdConfiguracaoEvolution,
                    id_empresa             AS IdEmpresa,
                    nm_instancia_evolution AS NmInstanciaEvolution,
                    ds_instance_id         AS DsInstanceId,
                    ds_integracao          AS DsIntegracao,
                    ds_status_conexao      AS DsStatusConexao,
                    ds_token_instancia     AS DsTokenInstancia,
                    ds_qrcode_base64       AS DsQrcodeBase64,
                    ds_pairing_code        AS DsPairingCode,
                    nr_tentativas_sync     AS NrTentativasSync,
                    is_ativo               AS IsAtivo,
                    dt_criacao             AS DtCriacao,
                    dt_atualizacao         AS DtAtualizacao;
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

            const string apiKeySql = """
                SELECT ds_evolution_apikey
                FROM tb_configuracoes_globais
                WHERE ds_evolution_apikey IS NOT NULL
                  AND BTRIM(ds_evolution_apikey) <> ''
                LIMIT 1;
                """;

            var evolutionApiKey = await conn.ExecuteScalarAsync<string?>(apiKeySql);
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
                    id_configuracao_evolution        AS IdConfiguracaoEvolution,
                    id_empresa             AS IdEmpresa,
                    nm_instancia_evolution AS NmInstanciaEvolution,
                    ds_instance_id         AS DsInstanceId,
                    ds_integracao          AS DsIntegracao,
                    ds_status_conexao      AS DsStatusConexao,
                    ds_token_instancia     AS DsTokenInstancia,
                    ds_qrcode_base64       AS DsQrcodeBase64,
                    ds_pairing_code        AS DsPairingCode,
                    nr_tentativas_sync     AS NrTentativasSync,
                    is_ativo               AS IsAtivo,
                    dt_criacao             AS DtCriacao,
                    dt_atualizacao         AS DtAtualizacao;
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

        return app;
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
            const string apiKeySql = """
                SELECT ds_evolution_apikey
                FROM tb_configuracoes_globais
                WHERE ds_evolution_apikey IS NOT NULL
                  AND BTRIM(ds_evolution_apikey) <> ''
                LIMIT 1;
                """;

            var cleanApiKey = (await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(apiKeySql, cancellationToken: ct)))?.Trim();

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

    private sealed record ParsedEvolutionPayload(
        string InstanceName,
        string? InstanceId,
        string Integration,
        string Status,
        string? Token,
        string? QrcodeBase64,
        string? PairingCode
    );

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
}