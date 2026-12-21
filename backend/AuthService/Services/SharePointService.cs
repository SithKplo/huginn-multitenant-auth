using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using AuthService.Data;
using AuthService.Models;
using Dapper;

namespace AuthService.Services;

/// <summary>
/// Obtém o token OAuth2 do Microsoft Entra ID / SharePoint e consulta recursos no Microsoft Graph.
/// </summary>
public sealed class SharePointService
{
    private const string DefaultScope = "https://graph.microsoft.com/.default";
    private const string GraphSitesSearchUrl = "https://graph.microsoft.com/v1.0/sites?search=*";

    private readonly DbConnectionFactory _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AzureSecretProtector _secretProtector;

    private sealed record RepositorioAzureConfigRow(
        string? CdAzureTenantId,
        string? IdAzureClient,
        string? IdAzureClientSecret,
        string? IdAzureScope,
        bool IsAtivo
    );

    public sealed record SharePointSiteDto(
        string Id,
        string DisplayName,
        string Hostname,
        string WebUrl,
        string Site
    );

    public sealed record SharePointDriveDto(
        string Id,
        string Name,
        string DriveType,
        string WebUrl
    );

    public sealed record SharePointFolderDto(
        string Id,
        string Name,
        int ChildCount,
        string WebUrl
    );

    public SharePointService(
        DbConnectionFactory db,
        IHttpClientFactory httpClientFactory,
        AzureSecretProtector secretProtector)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _secretProtector = secretProtector;
    }

    /// <summary>
    /// Solicita um novo access_token ao Entra ID usando client_credentials (sem gravar em banco).
    /// </summary>
    public async Task<(bool Ok, string? Error, int StatusCode, object? Payload)> ObterTokenPorEmpresaAsync(
        Guid idEmpresa,
        CancellationToken ct)
    {
        await using var conn = await _db.OpenConnectionAsync(ct);

        const string sql = """
            SELECT
                cd_azure_tenant_id     AS CdAzureTenantId,
                id_azure_client        AS IdAzureClient,
                id_azure_client_secret AS IdAzureClientSecret,
                id_azure_scope         AS IdAzureScope,
                COALESCE(is_ativo, true) AS IsAtivo
            FROM tb_configuracoes_repositorio
            WHERE id_empresa = @IdEmpresa
            LIMIT 1;
            """;

        var cfg = await conn.QuerySingleOrDefaultAsync<RepositorioAzureConfigRow>(
            new CommandDefinition(sql, new { IdEmpresa = idEmpresa }, cancellationToken: ct));

        if (cfg is null || string.IsNullOrWhiteSpace(cfg.CdAzureTenantId))
        {
            return (
                false,
                "Configuração de repositório não encontrada ou cd_azure_tenant_id não informado.",
                StatusCodes.Status404NotFound,
                null
            );
        }

        if (!cfg.IsAtivo)
        {
            return (
                false,
                "A configuração de repositório da empresa está inativa.",
                StatusCodes.Status400BadRequest,
                null
            );
        }

        if (string.IsNullOrWhiteSpace(cfg.IdAzureClient) || string.IsNullOrWhiteSpace(cfg.IdAzureClientSecret))
        {
            return (
                false,
                "id_azure_client ou id_azure_client_secret não configurado para a empresa.",
                StatusCodes.Status400BadRequest,
                null
            );
        }

        string? clientSecret;
        try
        {
            clientSecret = _secretProtector.Unprotect(cfg.IdAzureClientSecret);
        }
        catch (CryptographicException)
        {
            return (
                false,
                "Não foi possível descriptografar id_azure_client_secret (verifique as chaves do Data Protection).",
                StatusCodes.Status500InternalServerError,
                null
            );
        }

        if (string.IsNullOrWhiteSpace(clientSecret))
        {
            return (
                false,
                "Client Secret inválido após descriptografia.",
                StatusCodes.Status500InternalServerError,
                null
            );
        }

        var tenantId = cfg.CdAzureTenantId.Trim();
        var clientId = cfg.IdAzureClient.Trim();
        var scope = string.IsNullOrWhiteSpace(cfg.IdAzureScope)
            ? DefaultScope
            : cfg.IdAzureScope.Trim();

        var tokenUrl = $"https://login.microsoftonline.com/{Uri.EscapeDataString(tenantId)}/oauth2/v2.0/token";

        var formData = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret.Trim(),
            ["scope"] = scope,
            ["grant_type"] = "client_credentials"
        };

        var client = _httpClientFactory.CreateClient();
        using var content = new FormUrlEncodedContent(formData);
        using var response = await client.PostAsync(tokenUrl, content, ct);
        var rawBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            return (
                false,
                $"Falha ao obter token no Microsoft Entra ID (HTTP {(int)response.StatusCode}).",
                StatusCodes.Status400BadRequest,
                new { details = TryParseJson(rawBody) }
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;

            var accessToken = root.TryGetProperty("access_token", out var tokEl) && tokEl.ValueKind == JsonValueKind.String
                ? tokEl.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return (
                    false,
                    "Resposta do Microsoft Entra ID não contém access_token.",
                    StatusCodes.Status502BadGateway,
                    null
                );
            }

            var tokenType = root.TryGetProperty("token_type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String
                ? typeEl.GetString() ?? "Bearer"
                : "Bearer";

            var expiresIn = root.TryGetProperty("expires_in", out var expEl) && expEl.TryGetInt32(out var expSec)
                ? expSec
                : 3600;

            return (
                true,
                null,
                StatusCodes.Status200OK,
                new SharePointTokenResponse(
                    AccessToken: accessToken,
                    TokenType: tokenType,
                    ExpiresIn: expiresIn,
                    TenantId: tenantId,
                    Scope: scope
                )
            );
        }
        catch (JsonException)
        {
            return (
                false,
                "Resposta JSON inválida ao solicitar o token no Entra ID.",
                StatusCodes.Status502BadGateway,
                null
            );
        }
    }

    public async Task<(bool Ok, string? Error, int StatusCode, object? Payload)> ObterTokenComCredenciaisAsync(
        Guid idEmpresa,
        SharePointTokenRequest? req,
        CancellationToken ct)
    {
        string? tenantId = req?.CdAzureTenantId?.Trim();
        string? clientId = req?.IdAzureClient?.Trim();
        string? clientSecret = req?.IdAzureClientSecret?.Trim();
        string? scope = req?.IdAzureScope?.Trim();

        if (req?.IdConfiguracaoRepositorio is Guid repoId && repoId != Guid.Empty &&
            (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret)))
        {
            await using var conn = await _db.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    cd_azure_tenant_id     AS CdAzureTenantId,
                    id_azure_client        AS IdAzureClient,
                    id_azure_client_secret AS IdAzureClientSecret,
                    id_azure_scope         AS IdAzureScope,
                    COALESCE(is_ativo, true) AS IsAtivo
                FROM tb_configuracoes_repositorio
                WHERE id_configuracao_repositorio = @IdRepo
                AND id_empresa = @IdEmpresa
                LIMIT 1;
                """;

            var cfg = await conn.QuerySingleOrDefaultAsync<RepositorioAzureConfigRow>(
                new CommandDefinition(sql, new { IdRepo = repoId, IdEmpresa = idEmpresa }, cancellationToken: ct));

            if (cfg is not null)
            {
                tenantId ??= cfg.CdAzureTenantId?.Trim();
                clientId ??= cfg.IdAzureClient?.Trim();
                scope = string.IsNullOrWhiteSpace(scope) ? cfg.IdAzureScope?.Trim() : scope;

                if (string.IsNullOrWhiteSpace(clientSecret) && !string.IsNullOrWhiteSpace(cfg.IdAzureClientSecret))
                {
                    try
                    {
                        clientSecret = _secretProtector.Unprotect(cfg.IdAzureClientSecret)?.Trim();
                    }
                    catch (CryptographicException)
                    {
                        return (
                            false,
                            "Não foi possível descriptografar id_azure_client_secret salvo.",
                            StatusCodes.Status500InternalServerError,
                            null
                        );
                    }
                }
            }
        }

        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            return (
                false,
                "Informe cd_azure_tenant_id, id_azure_client e id_azure_client_secret para obter o token.",
                StatusCodes.Status400BadRequest,
                null
            );
        }

        var effectiveScope = string.IsNullOrWhiteSpace(scope) ? DefaultScope : scope;
        var tokenUrl = $"https://login.microsoftonline.com/{Uri.EscapeDataString(tenantId)}/oauth2/v2.0/token";

        var formData = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["scope"] = effectiveScope,
            ["grant_type"] = "client_credentials"
        };

        var client = _httpClientFactory.CreateClient();
        using var content = new FormUrlEncodedContent(formData);
        using var response = await client.PostAsync(tokenUrl, content, ct);
        var rawBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            return (
                false,
                $"Falha ao obter token no Microsoft Entra ID (HTTP {(int)response.StatusCode}).",
                StatusCodes.Status400BadRequest,
                new { details = TryParseJson(rawBody) }
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            var root = doc.RootElement;

            var accessToken = root.TryGetProperty("access_token", out var tokEl) && tokEl.ValueKind == JsonValueKind.String
                ? tokEl.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return (
                    false,
                    "Resposta do Microsoft Entra ID não contém access_token.",
                    StatusCodes.Status502BadGateway,
                    null
                );
            }

            var tokenType = root.TryGetProperty("token_type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String
                ? typeEl.GetString() ?? "Bearer"
                : "Bearer";

            var expiresIn = root.TryGetProperty("expires_in", out var expEl) && expEl.TryGetInt32(out var expSec)
                ? expSec
                : 3600;

            return (
                true,
                null,
                StatusCodes.Status200OK,
                new SharePointTokenResponse(
                    AccessToken: accessToken,
                    TokenType: tokenType,
                    ExpiresIn: expiresIn,
                    TenantId: tenantId,
                    Scope: effectiveScope
                )
            );
        }
        catch (JsonException)
        {
            return (
                false,
                "Resposta JSON inválida ao solicitar o token no Entra ID.",
                StatusCodes.Status502BadGateway,
                null
            );
        }
    }

    /// <summary>
    /// Lista os sites do SharePoint via Microsoft Graph, excluindo sites pessoais/privados
    /// (isPersonalSite = true) e normalizando o Site para /sites/&lt;nome-do-site&gt;.
    /// </summary>
    public async Task<(bool Ok, string? Error, int StatusCode, object? Payload)> ListarSitesAsync(
        string accessToken,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return (
                false,
                "Token de acesso do SharePoint não informado.",
                StatusCodes.Status400BadRequest,
                null
            );
        }

        var client = _httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, GraphSitesSearchUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, ct);
        var rawBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            var statusCode = response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
                ? StatusCodes.Status400BadRequest
                : StatusCodes.Status502BadGateway;

            return (
                false,
                $"Falha ao listar sites no Microsoft Graph (HTTP {(int)response.StatusCode}).",
                statusCode,
                new { details = TryParseJson(rawBody) }
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (!doc.RootElement.TryGetProperty("value", out var valueEl) || valueEl.ValueKind != JsonValueKind.Array)
            {
                return (true, null, StatusCodes.Status200OK, new { value = Array.Empty<SharePointSiteDto>() });
            }

            var sites = new List<SharePointSiteDto>();

            foreach (var item in valueEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;

                if (item.TryGetProperty("isPersonalSite", out var personalEl) &&
                    personalEl.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                var id = item.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String
                    ? idEl.GetString() ?? string.Empty
                    : string.Empty;

                var displayName = item.TryGetProperty("displayName", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
                    ? nameEl.GetString() ?? string.Empty
                    : string.Empty;

                var webUrl = item.TryGetProperty("webUrl", out var urlEl) && urlEl.ValueKind == JsonValueKind.String
                    ? urlEl.GetString() ?? string.Empty
                    : string.Empty;

                var hostname = ExtractHostname(item, webUrl);
                var sitePath = ExtractSiteRootSite(webUrl);

                if (string.IsNullOrWhiteSpace(sitePath))
                    continue;

                sites.Add(new SharePointSiteDto(
                    Id: id,
                    DisplayName: displayName,
                    Hostname: hostname,
                    WebUrl: webUrl,
                    Site: sitePath
                ));
            }

            return (true, null, StatusCodes.Status200OK, new { value = sites });
        }
        catch (JsonException)
        {
            return (
                false,
                "Resposta JSON inválida ao listar sites no Microsoft Graph.",
                StatusCodes.Status502BadGateway,
                null
            );
        }
    }

    /// <summary>
    /// Lista as bibliotecas de documentos (drives) de um site do SharePoint via Microsoft Graph.
    /// </summary>
    public async Task<(bool Ok, string? Error, int StatusCode, object? Payload)> ListarDrivesAsync(
        string accessToken,
        string siteId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            return (false, "Token de acesso do SharePoint não informado.", StatusCodes.Status400BadRequest, null);

        if (string.IsNullOrWhiteSpace(siteId))
            return (false, "siteId não informado.", StatusCodes.Status400BadRequest, null);

        var url = $"https://graph.microsoft.com/v1.0/sites/{Uri.EscapeDataString(siteId.Trim())}/drives?$select=id,name,driveType,webUrl";
        var client = _httpClientFactory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, ct);
        var rawBody = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            var statusCode = response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
                ? StatusCodes.Status400BadRequest
                : response.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? StatusCodes.Status404NotFound
                    : StatusCodes.Status502BadGateway;

            return (
                false,
                $"Falha ao listar bibliotecas no Microsoft Graph (HTTP {(int)response.StatusCode}).",
                statusCode,
                new { details = TryParseJson(rawBody) }
            );
        }

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (!doc.RootElement.TryGetProperty("value", out var valueEl) || valueEl.ValueKind != JsonValueKind.Array)
                return (true, null, StatusCodes.Status200OK, new { value = Array.Empty<SharePointDriveDto>() });

            var drives = new List<SharePointDriveDto>();
            foreach (var item in valueEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;

                var id = item.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String ? idEl.GetString() ?? "" : "";
                var name = item.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String ? nameEl.GetString() ?? "" : "";
                var driveType = item.TryGetProperty("driveType", out var dtEl) && dtEl.ValueKind == JsonValueKind.String ? dtEl.GetString() ?? "" : "";
                var webUrl = item.TryGetProperty("webUrl", out var urlEl) && urlEl.ValueKind == JsonValueKind.String ? urlEl.GetString() ?? "" : "";

                if (!string.IsNullOrWhiteSpace(id))
                    drives.Add(new SharePointDriveDto(id, name, driveType, webUrl));
            }

            return (true, null, StatusCodes.Status200OK, new { value = drives });
        }
        catch (JsonException)
        {
            return (false, "Resposta JSON inválida ao listar bibliotecas no Microsoft Graph.", StatusCodes.Status502BadGateway, null);
        }
    }

    /// <summary>
    /// Lista as pastas de um drive (raiz ou subpasta via itemId), seguindo paginação (@odata.nextLink).
    /// </summary>
    public async Task<(bool Ok, string? Error, int StatusCode, object? Payload)> ListarPastasAsync(
        string accessToken,
        string driveId,
        string? itemId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            return (false, "Token de acesso do SharePoint não informado.", StatusCodes.Status400BadRequest, null);

        if (string.IsNullOrWhiteSpace(driveId))
            return (false, "driveId não informado.", StatusCodes.Status400BadRequest, null);

        var encodedDriveId = Uri.EscapeDataString(driveId.Trim());
        var nextUrl = string.IsNullOrWhiteSpace(itemId)
            ? $"https://graph.microsoft.com/v1.0/drives/{encodedDriveId}/root/children?$select=id,name,folder,webUrl&$top=200"
            : $"https://graph.microsoft.com/v1.0/drives/{encodedDriveId}/items/{Uri.EscapeDataString(itemId.Trim())}/children?$select=id,name,folder,webUrl&$top=200";

        var client = _httpClientFactory.CreateClient();
        var folders = new List<SharePointFolderDto>();

        while (!string.IsNullOrWhiteSpace(nextUrl))
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, nextUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await client.SendAsync(request, ct);
            var rawBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                var statusCode = response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
                    ? StatusCodes.Status400BadRequest
                    : response.StatusCode == System.Net.HttpStatusCode.NotFound
                        ? StatusCodes.Status404NotFound
                        : StatusCodes.Status502BadGateway;

                return (
                    false,
                    $"Falha ao listar pastas no Microsoft Graph (HTTP {(int)response.StatusCode}).",
                    statusCode,
                    new { details = TryParseJson(rawBody) }
                );
            }

            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                var root = doc.RootElement;

                if (root.TryGetProperty("value", out var valueEl) && valueEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in valueEl.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object) continue;
                        if (!item.TryGetProperty("folder", out var folderEl) || folderEl.ValueKind != JsonValueKind.Object)
                            continue;

                        var id = item.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String ? idEl.GetString() ?? "" : "";
                        var name = item.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String ? nameEl.GetString() ?? "" : "";
                        var webUrl = item.TryGetProperty("webUrl", out var urlEl) && urlEl.ValueKind == JsonValueKind.String ? urlEl.GetString() ?? "" : "";
                        var childCount = folderEl.TryGetProperty("childCount", out var ccEl) && ccEl.TryGetInt32(out var cc) ? cc : 0;

                        if (!string.IsNullOrWhiteSpace(id))
                            folders.Add(new SharePointFolderDto(id, name, childCount, webUrl));
                    }
                }

                nextUrl = root.TryGetProperty("@odata.nextLink", out var nextEl) && nextEl.ValueKind == JsonValueKind.String
                    ? nextEl.GetString()
                    : null;
            }
            catch (JsonException)
            {
                return (false, "Resposta JSON inválida ao listar pastas no Microsoft Graph.", StatusCodes.Status502BadGateway, null);
            }
        }

        folders.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return (true, null, StatusCodes.Status200OK, new { value = folders });
    }

    private static string ExtractHostname(JsonElement siteItem, string webUrl)
    {
        if (siteItem.TryGetProperty("siteCollection", out var colEl) &&
            colEl.ValueKind == JsonValueKind.Object &&
            colEl.TryGetProperty("hostname", out var hostEl) &&
            hostEl.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(hostEl.GetString()))
        {
            return hostEl.GetString()!.Trim();
        }

        if (Uri.TryCreate(webUrl, UriKind.Absolute, out var uri))
            return uri.Host;

        return string.Empty;
    }

    private static string ExtractSiteRootSite(string webUrl)
    {
        if (!Uri.TryCreate(webUrl, UriKind.Absolute, out var uri))
            return string.Empty;

        var segments = uri.AbsolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length >= 2 &&
            string.Equals(segments[0], "sites", StringComparison.OrdinalIgnoreCase))
        {
            return $"/sites/{segments[1]}";
        }

        return string.Empty;
    }

    private static object TryParseJson(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        try
        {
            return JsonSerializer.Deserialize<object>(raw) ?? raw;
        }
        catch
        {
            return raw;
        }
    }
}