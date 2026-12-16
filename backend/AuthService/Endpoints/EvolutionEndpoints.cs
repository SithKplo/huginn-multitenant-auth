using System.Security.Claims;
using System.Text.Json;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using AuthService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

/// <summary>
/// Endpoints de configuração e integração com a Evolution API por empresa.
/// </summary>
public static class EvolutionEndpoints
{
    public static IEndpointRouteBuilder MapEvolutionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/configuracao/evolution")
            .WithTags("Configuração")
            .RequireAuthorization("AdminPolicy");

        group.MapGet("/", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] EvolutionService evolutionService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);
            var payload = await evolutionService.ConsultarConfiguracaoESincronizarAsync(conn, idEmpresa, ct);
            return Results.Ok(payload);
        })
        .WithSummary("Consulta a configuração da empresa e sincroniza o status da instância na Evolution API")
        .Produces<ConfiguracaoEvolutionResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/qrcode/refresh", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] EvolutionService evolutionService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);
            var result = await evolutionService.AtualizarQrCodeAsync(conn, idEmpresa, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status400BadRequest => Results.BadRequest(new { error = result.Error }),
                    _ => Results.Problem(
                        title: result.ProblemTitle ?? "Erro interno",
                        detail: result.ProblemDetail,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Configuracao);
        })
        .WithSummary("Consulta o endpoint connect da Evolution API e atualiza o QR Code no banco")
        .Produces<ConfiguracaoEvolutionResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/instancia", async (
            HttpContext httpContext,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] EvolutionService evolutionService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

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

            await using var conn = await db.OpenConnectionAsync(ct);
            var result = await evolutionService.CriarInstanciaESalvarAsync(conn, idEmpresa, integration, qrcode, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status400BadRequest => Results.BadRequest(new
                    {
                        error = result.Error,
                        details = result.Details
                    }),
                    _ => Results.Problem(
                        title: "Configuração global ausente",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Configuracao);
        })
        .WithSummary("Cria uma instância na Evolution API usando o apelido da empresa e salva em tb_configuracoes_evolution")
        .Produces<ConfiguracaoEvolutionResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/instancia", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] EvolutionService evolutionService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);
            var resultado = await evolutionService.ExcluirInstanciaEConfiguracaoAsync(conn, idEmpresa, ct);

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
}