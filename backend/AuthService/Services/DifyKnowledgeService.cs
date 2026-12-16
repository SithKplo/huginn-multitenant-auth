using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AuthService.Data;
using Dapper;

namespace AuthService.Services;

public sealed record DifyGlobalConfig(
    string ApiKey,
    string? EmbeddingModel,
    string? EmbeddingModelProvider
);

/// <summary>
/// Serviço responsável pela integração com a API de Knowledge (Datasets) do Dify.
/// </summary>
public sealed class DifyKnowledgeService(IHttpClientFactory httpClientFactory)
{
    private const string DifyDatasetsUrl = "https://api-dify.huginn.tec.br/service/api/v1/datasets";

    private sealed record DifyGlobalConfigRow(
        string? ds_dify_apikey,
        string? ds_embedding_model,
        string? ds_embedding_model_provider
    );

    public async Task<DifyGlobalConfig?> ObterConfiguracaoGlobalAsync(DbConnectionFactory db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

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

        var row = await conn.QuerySingleOrDefaultAsync<DifyGlobalConfigRow>(
            new CommandDefinition(difyConfigSql, cancellationToken: ct));

        if (row is null || string.IsNullOrWhiteSpace(row.ds_dify_apikey))
            return null;

        return new DifyGlobalConfig(
            ApiKey: row.ds_dify_apikey.Trim(),
            EmbeddingModel: string.IsNullOrWhiteSpace(row.ds_embedding_model) ? null : row.ds_embedding_model.Trim(),
            EmbeddingModelProvider: string.IsNullOrWhiteSpace(row.ds_embedding_model_provider)
                ? null
                : row.ds_embedding_model_provider.Trim()
        );
    }

    public async Task<string?> ObterApiKeyGlobalAsync(DbConnectionFactory db, CancellationToken ct)
    {
        var cfg = await ObterConfiguracaoGlobalAsync(db, ct);
        return cfg?.ApiKey;
    }

    /// <summary>
    /// Cria um dataset (Knowledge) no Dify usando o apelido da empresa e as configurações globais de embedding.
    /// </summary>
    public async Task<string> CriarKnowledgeAsync(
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

        using var request = new HttpRequestMessage(HttpMethod.Post, DifyDatasetsUrl)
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
    /// Retorna null se excluído ou inexistente (404), ou uma mensagem de aviso em caso de falha.
    /// </summary>
    public async Task<string?> ExcluirKnowledgeAsync(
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

        var deleteUrl = $"{DifyDatasetsUrl.TrimEnd('/')}/{Uri.EscapeDataString(cleanId)}";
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