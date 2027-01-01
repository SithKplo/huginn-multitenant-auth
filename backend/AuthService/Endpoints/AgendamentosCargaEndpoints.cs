using System.Security.Claims;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using AuthService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Endpoints;

/// <summary>
/// Endpoints de gestão de agendamentos de carga por empresa.
/// </summary>
public static class AgendamentosCargaEndpoints
{
    public static IEndpointRouteBuilder MapAgendamentosCargaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/configuracao/agendamentos")
            .WithTags("Configuração")
            .RequireAuthorization("AdminPolicy");

        group.MapGet("/", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] AgendamentoCargaService service,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);
            var items = await service.ListAsync(conn, idEmpresa, ct);
            return Results.Ok(items);
        })
        .WithSummary("Lista os agendamentos de carga da empresa ativa")
        .Produces<IReadOnlyList<AgendamentoCargaResponse>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/", async (
            ClaimsPrincipal user,
            AgendamentoCargaUpsertRequest req,
            DbConnectionFactory db,
            [FromServices] AgendamentoCargaService service,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);
            var result = await service.CreateAsync(conn, idEmpresa, req, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status400BadRequest => Results.BadRequest(new { error = result.Error }),
                    StatusCodes.Status409Conflict => Results.Conflict(new { error = result.Error }),
                    _ => Results.Problem(
                        title: "Erro ao criar agendamento de carga",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Created(
                $"/api/configuracao/agendamentos/{result.Data!.IdAgendamentoCarga}",
                result.Data);
        })
        .WithSummary("Cria um novo agendamento de carga para a empresa ativa")
        .Produces<AgendamentoCargaResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status500InternalServerError);

        group.MapPut("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            AgendamentoCargaUpsertRequest req,
            DbConnectionFactory db,
            [FromServices] AgendamentoCargaService service,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);
            var result = await service.UpdateAsync(conn, idEmpresa, id, req, ct);

            if (!result.Ok)
            {
                return result.StatusCode switch
                {
                    StatusCodes.Status400BadRequest => Results.BadRequest(new { error = result.Error }),
                    StatusCodes.Status404NotFound => Results.NotFound(new { error = result.Error }),
                    StatusCodes.Status409Conflict => Results.Conflict(new { error = result.Error }),
                    _ => Results.Problem(
                        title: "Erro ao atualizar agendamento de carga",
                        detail: result.Error,
                        statusCode: result.StatusCode)
                };
            }

            return Results.Ok(result.Data);
        })
        .WithSummary("Atualiza um agendamento de carga existente da empresa ativa")
        .Produces<AgendamentoCargaResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status500InternalServerError);

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            DbConnectionFactory db,
            [FromServices] AgendamentoCargaService service,
            CancellationToken ct) =>
        {
            if (!user.TryGetEmpresaId(out var idEmpresa) || idEmpresa == Guid.Empty)
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);
            var deleted = await service.DeleteAsync(conn, idEmpresa, id, ct);

            return deleted
                ? Results.NoContent()
                : Results.NotFound(new { error = "Agendamento não encontrado." });
        })
        .WithSummary("Remove um agendamento de carga da empresa ativa")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}