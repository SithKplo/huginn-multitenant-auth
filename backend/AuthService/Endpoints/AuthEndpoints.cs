using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AuthService.Data;
using AuthService.Extensions;
using AuthService.Models;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.Endpoints;

/// <summary>
/// Endpoints de autenticação e consulta da sessão atual (/api/auth/login, /api/auth/me e /api/auth/dev-hash).
/// </summary>
public static class AuthEndpoints
{
    /// <summary>
    /// Registra as rotas de autenticação e sessão do serviço.
    /// </summary>
    public static IEndpointRouteBuilder MapAuthEndpoints(
        this IEndpointRouteBuilder app,
        bool isDevelopment,
        string jwtKey,
        string jwtIssuer)
    {
        // Endpoint auxiliar apenas para ambiente de desenvolvimento gerar hashes BCrypt.
        if (isDevelopment)
        {
            app.MapPost("/api/auth/dev-hash", ([FromBody] HashRequest req) =>
            {
                if (string.IsNullOrWhiteSpace(req.Password))
                    return Results.BadRequest(new { error = "Password é obrigatório." });

                var hash = BCrypt.Net.BCrypt.HashPassword(req.Password, workFactor: 11);
                return Results.Ok(new { hash });
            })
            .WithTags("Autenticação")
            .WithSummary("Gera hash BCrypt (apenas Development)")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);
        }

        // Autentica usuário ativo em empresa ativa, valida senha com BCrypt e emite o token JWT.
        app.MapPost("/api/auth/login", async (
            [FromBody] LoginRequest req,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.DsEmailUsuario) || string.IsNullOrEmpty(req.DsPasswordUsuario))
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    u.id_usuario                      AS IdUsuario,
                    u.id_empresa                      AS IdEmpresa,
                    e.nm_empresa                      AS NmEmpresa,
                    e.nm_apelido_empresa              AS NmApelidoEmpresa,
                    COALESCE(e.nm_cnpj_empresa, '')   AS NmCnpjEmpresa,
                    u.nm_usuario                      AS NmUsuario,
                    u.ds_email_usuario                AS DsEmailUsuario,
                    COALESCE(u.nr_ddi_usuario, '')    AS NrDdiUsuario,
                    COALESCE(u.nr_ddd_usuario, '')    AS NrDddUsuario,
                    COALESCE(u.nr_telefone_movel_usuario, '') AS NrTelefoneMovelUsuario,
                    u.ds_password_usuario             AS DsPasswordUsuario,
                    u.ds_role_usuario                 AS DsRoleUsuario,
                    e.ds_repositorio_arquivos         AS DsRepositorioArquivos
                FROM tb_usuarios u
                INNER JOIN tb_empresas e ON e.id_empresa = u.id_empresa
                WHERE LOWER(u.ds_email_usuario) = LOWER(@DsEmailUsuario)
                  AND u.is_active_usuario = TRUE
                  AND e.is_active_empresa = TRUE
                LIMIT 1;
                """;

            var row = await conn.QueryFirstOrDefaultAsync<UsuarioAuthRow>(sql, new
            {
                DsEmailUsuario = req.DsEmailUsuario.Trim()
            });

            if (row is null ||
                string.IsNullOrWhiteSpace(row.DsPasswordUsuario) ||
                !BCrypt.Net.BCrypt.Verify(req.DsPasswordUsuario, row.DsPasswordUsuario))
            {
                return Results.Unauthorized();
            }

            // Claims essenciais para autenticação, identificação do tenant e autorização por role.
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, row.IdUsuario.ToString()),
                new Claim("id_empresa", row.IdEmpresa.ToString()),
                new Claim("nm_apelido_empresa", row.NmApelidoEmpresa),
                new Claim(ClaimTypes.Email, row.DsEmailUsuario),
                new Claim(ClaimTypes.Name, row.NmUsuario),
                new Claim(ClaimTypes.Role, row.DsRoleUsuario)
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: jwtIssuer,
                audience: jwtIssuer,
                claims: claims,
                expires: DateTime.UtcNow.AddHours(8),
                signingCredentials: creds
            );

            var jwt = new JwtSecurityTokenHandler().WriteToken(token);

            return Results.Ok(new
            {
                token = jwt,
                expiresInHours = 8,
                empresa = new
                {
                    id_empresa = row.IdEmpresa,
                    nm_empresa = row.NmEmpresa,
                    nm_apelido_empresa = row.NmApelidoEmpresa,
                    nm_cnpj_empresa = row.NmCnpjEmpresa,
                    ds_repositorio_arquivos = row.DsRepositorioArquivos
                },
                usuario = new
                {
                    id_usuario = row.IdUsuario,
                    nm_usuario = row.NmUsuario,
                    ds_email_usuario = row.DsEmailUsuario,
                    nr_ddi_usuario = row.NrDdiUsuario,
                    nr_ddd_usuario = row.NrDddUsuario,
                    nr_telefone_movel_usuario = row.NrTelefoneMovelUsuario,
                    ds_role_usuario = row.DsRoleUsuario
                }
            });
        })
        .WithTags("Autenticação")
        .WithSummary("Autentica usuário por e-mail e senha e gera token JWT")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        // Consulta os dados atualizados da empresa e do usuário da sessão JWT ativa.
        app.MapGet("/api/auth/me", async (
            ClaimsPrincipal user,
            DbConnectionFactory db,
            CancellationToken ct) =>
        {
            if (!user.TryGetUsuarioId(out var idUsuario) || !user.TryGetEmpresaId(out var idEmpresa))
                return Results.Unauthorized();

            await using var conn = await db.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    u.id_usuario                      AS IdUsuario,
                    u.id_empresa                      AS IdEmpresa,
                    e.nm_empresa                      AS NmEmpresa,
                    e.nm_apelido_empresa              AS NmApelidoEmpresa,
                    COALESCE(e.nm_cnpj_empresa, '')   AS NmCnpjEmpresa,
                    u.nm_usuario                      AS NmUsuario,
                    u.ds_email_usuario                AS DsEmailUsuario,
                    COALESCE(u.nr_ddi_usuario, '')    AS NrDdiUsuario,
                    COALESCE(u.nr_ddd_usuario, '')    AS NrDddUsuario,
                    COALESCE(u.nr_telefone_movel_usuario, '') AS NrTelefoneMovelUsuario,
                    ''                                AS DsPasswordUsuario,
                    u.ds_role_usuario                 AS DsRoleUsuario,
                    e.ds_repositorio_arquivos         AS DsRepositorioArquivos
                FROM tb_usuarios u
                INNER JOIN tb_empresas e ON e.id_empresa = u.id_empresa
                WHERE u.id_usuario = @IdUsuario
                  AND u.id_empresa = @IdEmpresa
                  AND u.is_active_usuario = TRUE
                  AND e.is_active_empresa = TRUE
                LIMIT 1;
                """;

            var row = await conn.QueryFirstOrDefaultAsync<UsuarioAuthRow>(sql, new
            {
                IdUsuario = idUsuario,
                IdEmpresa = idEmpresa
            });

            if (row is null)
                return Results.Unauthorized();

            return Results.Ok(new
            {
                empresa = new
                {
                    id_empresa = row.IdEmpresa,
                    nm_empresa = row.NmEmpresa,
                    nm_apelido_empresa = row.NmApelidoEmpresa,
                    nm_cnpj_empresa = row.NmCnpjEmpresa,
                    ds_repositorio_arquivos = row.DsRepositorioArquivos
                },
                usuario = new
                {
                    id_usuario = row.IdUsuario,
                    nm_usuario = row.NmUsuario,
                    ds_email_usuario = row.DsEmailUsuario,
                    nr_ddi_usuario = row.NrDdiUsuario,
                    nr_ddd_usuario = row.NrDddUsuario,
                    nr_telefone_movel_usuario = row.NrTelefoneMovelUsuario,
                    ds_role_usuario = row.DsRoleUsuario
                }
            });
        })
        .RequireAuthorization()
        .WithTags("Autenticação")
        .WithSummary("Retorna os dados da sessão JWT atual")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }
}