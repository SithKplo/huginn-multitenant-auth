using System.Data;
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
    private const string EvolutionDeleteUrl = "http://evolution.huginn.tec.br/instance/delete";
    private const string DefaultIntegration = "WHATSAPP-BAILEYS";

    public sealed record ExclusaoConfiguracaoResultado(
        Guid IdEmpresa,
        string? NmInstanciaEvolution,
        bool ConfiguracaoRemovida,
        string? AvisoEvolution
    );

    public static async Task<ExclusaoConfiguracaoResultado> ExcluirInstanciaEConfiguracaoAsync(
        IDbConnection conn,
        IHttpClientFactory httpClientFactory,
        Guid idEmpresa,
        CancellationToken ct)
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

        const string selectInstanciaSql = """
            SELECT nm_instancia_evolution
            FROM tb_configuracoes
            WHERE id_empresa = @IdEmpresa
            LIMIT 1;
            """;

        var instanceName = (await conn.ExecuteScalarAsync<string?>(
            new CommandDefinition(selectInstanciaSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct)))?.Trim();

        string? avisoEvolution = null;

        if (!string.IsNullOrWhiteSpace(instanceName))
        {
            if (string.IsNullOrWhiteSpace(cleanApiKey))
            {
                avisoEvolution = "Não foi possível excluir a instância no Evolution: chave ds_evolution_apikey não configurada.";
            }
            else
            {
                var deleteUrl = $"{EvolutionDeleteUrl.TrimEnd('/')}/{Uri.EscapeDataString(instanceName)}";
                var client = httpClientFactory.CreateClient();

                using var httpRequest = new HttpRequestMessage(HttpMethod.Delete, deleteUrl);
                httpRequest.Headers.TryAddWithoutValidation("apikey", cleanApiKey);
                httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                try
                {
                    using var httpResponse = await client.SendAsync(httpRequest, ct);
                    var responseBody = await httpResponse.Content.ReadAsStringAsync(ct);

                    if (!httpResponse.IsSuccessStatusCode && httpResponse.StatusCode != System.Net.HttpStatusCode.NotFound)
                    {
                        avisoEvolution =
                            $"Não foi possível excluir a instância '{instanceName}' no Evolution (HTTP {(int)httpResponse.StatusCode}): {responseBody}";
                    }
                }
                catch (Exception ex)
                {
                    avisoEvolution =
                        $"Não foi possível excluir a instância '{instanceName}' no Evolution: {ex.Message}";
                }
            }
        }

        const string deleteConfigSql = """
            DELETE FROM tb_configuracoes
            WHERE id_empresa = @IdEmpresa;
            """;

        var deletedRows = await conn.ExecuteAsync(
            new CommandDefinition(deleteConfigSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

        return new ExclusaoConfiguracaoResultado(
            IdEmpresa: idEmpresa,
            NmInstanciaEvolution: instanceName,
            ConfiguracaoRemovida: deletedRows > 0,
            AvisoEvolution: avisoEvolution
        );
    }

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

        try
        {
            var client = httpClientFactory.CreateClient();
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("instance", out var instanceEl) &&
                instanceEl.ValueKind == JsonValueKind.Object &&
                instanceEl.TryGetProperty("state", out var stateEl) &&
                stateEl.ValueKind == JsonValueKind.String)
            {
                return stateEl.GetString();
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    public static IEndpointRouteBuilder MapConfiguracaoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/configuracao")
            .WithTags("Configuração")
            .RequireAuthorization("AdminPolicy");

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

            var evolutionApiKey = await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(apiKeySql, cancellationToken: ct));
            var cleanApiKey = evolutionApiKey?.Trim();

            const string selectConfigSql = """
                SELECT
                    id_configuracao        AS IdConfiguracao,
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
                FROM tb_configuracoes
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
                        UPDATE tb_configuracoes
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

        group.MapPost("/evolution/instancia", async (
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

            var cleanApiKey = evolutionApiKey?.Trim();
            if (string.IsNullOrWhiteSpace(cleanApiKey))
            {
                return Results.Problem(
                    title: "Configuração global ausente",
                    detail: "Chave ds_evolution_apikey não encontrada em tb_configuracoes_globais.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            const string empresaSql = """
                SELECT nm_apelido_empresa AS NmApelidoEmpresa,
                    is_active_empresa  AS IsActiveEmpresa
                FROM tb_empresas
                WHERE id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var empresaRow = await conn.QueryFirstOrDefaultAsync<EmpresaApelidoRow>(
                empresaSql,
                new { IdEmpresa = idEmpresa });

            if (empresaRow is null || string.IsNullOrWhiteSpace(empresaRow.NmApelidoEmpresa))
                return Results.NotFound(new { error = "Empresa não encontrada ou sem apelido configurado." });

            if (!empresaRow.IsActiveEmpresa)
                return Results.BadRequest(new { error = "Empresa inativa para criação de instância." });

            var instanceName = empresaRow.NmApelidoEmpresa.Trim().ToLowerInvariant();

            var requestPayload = new
            {
                instanceName,
                qrcode = true,
                integration = DefaultIntegration
            };

            var client = httpClientFactory.CreateClient();
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, EvolutionCreateUrl)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(requestPayload),
                    Encoding.UTF8,
                    "application/json")
            };

            httpRequest.Headers.TryAddWithoutValidation("apikey", cleanApiKey);
            httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var httpResponse = await client.SendAsync(httpRequest, ct);
            var responseBody = await httpResponse.Content.ReadAsStringAsync(ct);

            if (!httpResponse.IsSuccessStatusCode)
            {
                return Results.BadRequest(new
                {
                    error = $"Falha ao criar instância na Evolution API ({(int)httpResponse.StatusCode}).",
                    details = responseBody
                });
            }

            var parsed = ParseEvolutionResponse(responseBody, instanceName);
            var jsonbValue = IsValidJson(responseBody)
                ? responseBody
                : JsonSerializer.Serialize(new { raw = responseBody });

            const string upsertSql = """
                INSERT INTO tb_configuracoes (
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
                    ds_instance_id         = COALESCE(EXCLUDED.ds_instance_id, tb_configuracoes.ds_instance_id),
                    ds_integracao          = EXCLUDED.ds_integracao,
                    ds_status_conexao      = COALESCE(EXCLUDED.ds_status_conexao, tb_configuracoes.ds_status_conexao),
                    ds_token_instancia     = COALESCE(EXCLUDED.ds_token_instancia, tb_configuracoes.ds_token_instancia),
                    ds_qrcode_base64       = COALESCE(EXCLUDED.ds_qrcode_base64, tb_configuracoes.ds_qrcode_base64),
                    ds_pairing_code        = COALESCE(EXCLUDED.ds_pairing_code, tb_configuracoes.ds_pairing_code),
                    ds_resposta_json       = EXCLUDED.ds_resposta_json,
                    nr_tentativas_sync     = tb_configuracoes.nr_tentativas_sync + 1,
                    is_ativo               = true,
                    dt_atualizacao         = now()
                RETURNING
                    id_configuracao        AS IdConfiguracao,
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
            var saved = await conn.QuerySingleAsync<ConfiguracaoEvolutionResponse>(upsertSql, new
            {
                IdEmpresa = idEmpresa,
                NmInstanciaEvolution = parsed.InstanceName,
                DsInstanceId = parsed.InstanceId,
                DsIntegracao = parsed.Integration,
                DsStatusConexao = parsed.Status,
                DsTokenInstancia = parsed.Token,
                DsQrcodeBase64 = parsed.QrcodeBase64,
                DsPairingCode = parsed.PairingCode,
                DsRespostaJson = jsonbValue
            });

            return Results.Ok(saved);
        })
        .WithSummary("Cria instância na Evolution API usando o apelido da empresa e salva em tb_configuracoes")
        .Produces<ConfiguracaoEvolutionResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/evolution/instancia", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] IHttpClientFactory httpClientFactory,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            var resultado = await ExcluirInstanciaEConfiguracaoAsync(
                conn,
                httpClientFactory,
                idEmpresa,
                ct);

            return Results.Ok(new
            {
                id_empresa = resultado.IdEmpresa,
                nm_instancia_evolution = resultado.NmInstanciaEvolution,
                removido = resultado.ConfiguracaoRemovida,
                ds_status_conexao = "Aguardando criação",
                aviso_evolution = resultado.AvisoEvolution
            });
        })
        .WithSummary("Exclui a instância na Evolution API e remove o registro da empresa em tb_configuracoes")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        return app;
    }

    private sealed record EmpresaApelidoRow(
        string NmApelidoEmpresa,
        bool IsActiveEmpresa
    );

    private sealed record ParsedEvolutionPayload(
        string InstanceName,
        string? InstanceId,
        string Integration,
        string? Status,
        string? Token,
        string? QrcodeBase64,
        string? PairingCode
    );

    private static bool IsValidJson(string raw)
    {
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

    private static ParsedEvolutionPayload ParseEvolutionResponse(string rawJson, string fallbackInstanceName)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new ParsedEvolutionPayload(
                    fallbackInstanceName, null, DefaultIntegration, null, null, null, null);
            }

            var instanceObj = root.TryGetProperty("instance", out var instEl) && instEl.ValueKind == JsonValueKind.Object
                ? instEl
                : root;

            var qrcodeObj = root.TryGetProperty("qrcode", out var qrEl) && qrEl.ValueKind == JsonValueKind.Object
                ? qrEl
                : root;

            var name = GetString(instanceObj, "instanceName")
                ?? GetString(instanceObj, "name")
                ?? fallbackInstanceName;

            var instanceId = GetString(instanceObj, "instanceId")
                ?? GetString(instanceObj, "id")
                ?? GetString(root, "instanceId");

            var integration = GetString(instanceObj, "integration")
                ?? GetString(root, "integration")
                ?? DefaultIntegration;

            var status = GetString(instanceObj, "status")
                ?? GetString(instanceObj, "state")
                ?? GetString(root, "status");

            var token = GetString(root, "hash")
                ?? GetString(root, "token")
                ?? GetString(instanceObj, "token")
                ?? GetString(instanceObj, "apikey");

            var qrcodeBase64 = GetString(qrcodeObj, "base64")
                ?? GetString(qrcodeObj, "code")
                ?? GetString(root, "base64");

            var pairingCode = GetString(qrcodeObj, "pairingCode")
                ?? GetString(root, "pairingCode");

            return new ParsedEvolutionPayload(
                name, instanceId, integration, status, token, qrcodeBase64, pairingCode);
        }
        catch
        {
            return new ParsedEvolutionPayload(
                fallbackInstanceName, null, DefaultIntegration, null, null, null, null);
        }
    }

    private static string? GetString(JsonElement obj, string propName)
    {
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