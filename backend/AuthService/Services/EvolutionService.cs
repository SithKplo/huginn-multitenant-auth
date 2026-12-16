using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AuthService.Data;
using AuthService.Models;
using Dapper;

namespace AuthService.Services;

public sealed record EvolutionConnectResult(
    string? QrcodeBase64,
    string? PairingCode
);

public sealed record RemocaoInstanciaResultado(
    bool Sucesso,
    string? NmInstanciaEvolution,
    bool ConfiguracaoRemovida,
    string? AvisoEvolution
);

public sealed record CriacaoInstanciaResult(
    bool Ok,
    int StatusCode,
    ConfiguracaoEvolutionResponse? Configuracao,
    string? Error,
    object? Details
);

public sealed record RefreshQrCodeResult(
    bool Ok,
    int StatusCode,
    ConfiguracaoEvolutionResponse? Configuracao,
    string? Error,
    string? ProblemTitle,
    string? ProblemDetail
);

/// <summary>
/// Serviço responsável pela integração com a Evolution API e persistência em tb_configuracoes_evolution.
/// </summary>
public sealed class EvolutionService(IHttpClientFactory httpClientFactory)
{
    private const string EvolutionCreateUrl = "http://evolution.huginn.tec.br/instance/create";
    private const string EvolutionConnectState = "http://evolution.huginn.tec.br/instance/connectionState";
    private const string EvolutionConnect = "http://evolution.huginn.tec.br/instance/connect";
    private const string EvolutionDeleteUrl = "http://evolution.huginn.tec.br/instance/delete";

    private sealed record EmpresaApelidoRow(
        string nm_apelido_empresa,
        bool is_active_empresa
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

    public async Task<string?> ObterApiKeyGlobalAsync(DbConnection conn, CancellationToken ct)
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

    public async Task<object> ConsultarConfiguracaoESincronizarAsync(
        DbConnection conn,
        Guid idEmpresa,
        CancellationToken ct)
    {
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
            return new
            {
                id_empresa = idEmpresa,
                ds_status_conexao = "Aguardando criação"
            };
        }

        var statusConexao = string.IsNullOrWhiteSpace(configRow.DsStatusConexao)
            ? "Aguardando criação"
            : configRow.DsStatusConexao.Trim();

        if (!string.IsNullOrWhiteSpace(configRow.NmInstanciaEvolution) && !string.IsNullOrWhiteSpace(cleanApiKey))
        {
            var liveState = await ConsultarEstadoInstanciaAsync(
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

        return configRow with { DsStatusConexao = statusConexao };
    }

    public async Task<RefreshQrCodeResult> AtualizarQrCodeAsync(
        DbConnection conn,
        Guid idEmpresa,
        CancellationToken ct)
    {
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
            return new RefreshQrCodeResult(
                Ok: false,
                StatusCode: StatusCodes.Status404NotFound,
                Configuracao: null,
                Error: "Nenhuma instância Evolution configurada para esta empresa.",
                ProblemTitle: null,
                ProblemDetail: null);
        }

        var cleanApiKey = await ObterApiKeyGlobalAsync(conn, ct);
        if (string.IsNullOrWhiteSpace(cleanApiKey))
        {
            return new RefreshQrCodeResult(
                Ok: false,
                StatusCode: StatusCodes.Status500InternalServerError,
                Configuracao: null,
                Error: null,
                ProblemTitle: "Configuração global ausente",
                ProblemDetail: "Chave ds_evolution_apikey não encontrada em tb_configuracoes_globais.");
        }

        var connectResult = await ConsultarConnectAsync(
            cleanApiKey,
            configRow.NmInstanciaEvolution,
            ct);

        if (connectResult is null || string.IsNullOrWhiteSpace(connectResult.QrcodeBase64))
        {
            return new RefreshQrCodeResult(
                Ok: false,
                StatusCode: StatusCodes.Status400BadRequest,
                Configuracao: null,
                Error: "Não foi possível obter um novo QR Code na Evolution API no momento.",
                ProblemTitle: null,
                ProblemDetail: null);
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

        var finalRow = updatedRow ?? configRow with
        {
            DsQrcodeBase64 = connectResult.QrcodeBase64.Trim(),
            DsPairingCode = string.IsNullOrWhiteSpace(connectResult.PairingCode)
                ? configRow.DsPairingCode
                : connectResult.PairingCode.Trim()
        };

        return new RefreshQrCodeResult(
            Ok: true,
            StatusCode: StatusCodes.Status200OK,
            Configuracao: finalRow,
            Error: null,
            ProblemTitle: null,
            ProblemDetail: null);
    }

    public async Task<CriacaoInstanciaResult> CriarInstanciaESalvarAsync(
        DbConnection conn,
        Guid idEmpresa,
        string integration,
        bool qrcode,
        CancellationToken ct)
    {
        var evolutionApiKey = await ObterApiKeyGlobalAsync(conn, ct);
        if (string.IsNullOrWhiteSpace(evolutionApiKey))
        {
            return new CriacaoInstanciaResult(
                Ok: false,
                StatusCode: StatusCodes.Status500InternalServerError,
                Configuracao: null,
                Error: "Chave ds_evolution_apikey não encontrada em tb_configuracoes_globais.",
                Details: null);
        }

        const string empresaSql = """
            SELECT nm_apelido_empresa, is_active_empresa
            FROM tb_empresas
            WHERE id_empresa = @IdEmpresa
            LIMIT 1;
            """;

        var empresa = await conn.QuerySingleOrDefaultAsync<EmpresaApelidoRow>(
            new CommandDefinition(empresaSql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

        if (empresa is null)
        {
            return new CriacaoInstanciaResult(
                Ok: false,
                StatusCode: StatusCodes.Status404NotFound,
                Configuracao: null,
                Error: "Empresa do usuário autenticado não encontrada.",
                Details: null);
        }

        if (!empresa.is_active_empresa)
        {
            return new CriacaoInstanciaResult(
                Ok: false,
                StatusCode: StatusCodes.Status400BadRequest,
                Configuracao: null,
                Error: "Empresa inativa. Não é possível criar instância na Evolution API.",
                Details: null);
        }

        var instanceName = empresa.nm_apelido_empresa?.Trim();
        if (string.IsNullOrWhiteSpace(instanceName))
        {
            return new CriacaoInstanciaResult(
                Ok: false,
                StatusCode: StatusCodes.Status400BadRequest,
                Configuracao: null,
                Error: "A empresa não possui nm_apelido_empresa configurado para nomear a instância.",
                Details: null);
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
            return new CriacaoInstanciaResult(
                Ok: false,
                StatusCode: StatusCodes.Status400BadRequest,
                Configuracao: null,
                Error: $"Falha ao criar instância na Evolution API ({(int)httpResponse.StatusCode}).",
                Details: IsValidJson(responseBody) ? JsonSerializer.Deserialize<object>(responseBody) : responseBody);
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
            new CommandDefinition(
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
                },
                cancellationToken: ct));

        return new CriacaoInstanciaResult(
            Ok: true,
            StatusCode: StatusCodes.Status200OK,
            Configuracao: saved,
            Error: null,
            Details: null);
    }

    /// <summary>
    /// Remove a instância na Evolution API (registrando aviso sem abortar em falhas) e apaga o registro da empresa em tb_configuracoes_evolution.
    /// </summary>
    public async Task<RemocaoInstanciaResultado> ExcluirInstanciaEConfiguracaoAsync(
        DbConnection conn,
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

    private async Task<EvolutionConnectResult?> ConsultarConnectAsync(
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

    private async Task<string?> ConsultarEstadoInstanciaAsync(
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