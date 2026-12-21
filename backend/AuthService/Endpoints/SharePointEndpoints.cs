using System.Security.Claims;
using AuthService.Extensions;
using AuthService.Models;
using AuthService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

public static class SharePointEndpoints
{
    public static IEndpointRouteBuilder MapSharePointEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sharepoint")
            .WithTags("SharePoint")
            .RequireAuthorization("AdminPolicy");

        // GET /api/sharepoint/token
        group.MapGet("/token", async (
            ClaimsPrincipal user,
            [FromServices] SharePointService sharePointService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var result = await sharePointService.ObterTokenPorEmpresaAsync(idEmpresa, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status400BadRequest => Results.BadRequest(new
                    {
                        error = result.Error,
                        details = result.Payload
                    }),
                    _ => Results.Problem(
                        title: "Erro ao obter token do SharePoint",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Payload);
        })
        .WithSummary("Retorna o token OAuth2 do Azure/Entra ID para a empresa autenticada")
        .Produces<SharePointTokenResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // POST /api/sharepoint/token
        group.MapPost("/token", async (
            [FromBody] SharePointTokenRequest? req,
            ClaimsPrincipal user,
            [FromServices] SharePointService sharePointService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var result = await sharePointService.ObterTokenComCredenciaisAsync(idEmpresa, req, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status400BadRequest => Results.BadRequest(new
                    {
                        error = result.Error,
                        details = result.Payload
                    }),
                    _ => Results.Problem(
                        title: "Erro ao obter token do SharePoint",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Payload);
        })
        .WithSummary("Obtém o token OAuth2 usando credenciais informadas no modal (com fallback ao banco na edição)")
        .Produces<SharePointTokenResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // GET /api/sharepoint/sites
        group.MapGet("/sites", async (
            HttpRequest httpRequest,
            ClaimsPrincipal user,
            [FromServices] SharePointService sharePointService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var accessToken = httpRequest.Headers["X-SharePoint-Token"].FirstOrDefault()?.Trim();

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return Results.BadRequest(new
                {
                    error = "Header 'X-SharePoint-Token' não informado."
                });
            }

            var result = await sharePointService.ListarSitesAsync(accessToken, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status400BadRequest => Results.BadRequest(new
                    {
                        error = result.Error,
                        details = result.Payload
                    }),
                    _ => Results.Problem(
                        title: "Erro ao listar sites do SharePoint",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Payload);
        })
        .WithSummary("Lista os sites do SharePoint usando o token OAuth2 informado no header X-SharePoint-Token")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // GET /api/sharepoint/sites/{siteId}/drives
        group.MapGet("/sites/{siteId}/drives", async (
            string siteId,
            HttpRequest httpRequest,
            ClaimsPrincipal user,
            [FromServices] SharePointService sharePointService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var accessToken = httpRequest.Headers["X-SharePoint-Token"].FirstOrDefault()?.Trim();

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return Results.BadRequest(new
                {
                    error = "Header 'X-SharePoint-Token' não informado."
                });
            }

            var result = await sharePointService.ListarDrivesAsync(accessToken, siteId, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status400BadRequest => Results.BadRequest(new
                    {
                        error = result.Error,
                        details = result.Payload
                    }),
                    _ => Results.Problem(
                        title: "Erro ao listar bibliotecas (drives) do SharePoint",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Payload);
        })
        .WithSummary("Lista as bibliotecas de documentos (drives) de um site do SharePoint")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // GET /api/sharepoint/drives/{driveId}/folders?itemId=...
        group.MapGet("/drives/{driveId}/folders", async (
            string driveId,
            [FromQuery] string? itemId,
            HttpRequest httpRequest,
            ClaimsPrincipal user,
            [FromServices] SharePointService sharePointService,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            var accessToken = httpRequest.Headers["X-SharePoint-Token"].FirstOrDefault()?.Trim();

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return Results.BadRequest(new
                {
                    error = "Header 'X-SharePoint-Token' não informado."
                });
            }

            var result = await sharePointService.ListarPastasAsync(accessToken, driveId, itemId, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status400BadRequest => Results.BadRequest(new
                    {
                        error = result.Error,
                        details = result.Payload
                    }),
                    _ => Results.Problem(
                        title: "Erro ao listar pastas do SharePoint",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Payload);
        })
        .WithSummary("Lista as pastas de uma biblioteca (raiz ou subpasta via itemId) no SharePoint")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}