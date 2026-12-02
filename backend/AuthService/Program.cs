using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyHeader()
              .AllowAnyMethod()
              .SetIsOriginAllowed(_ => true);
    });
});

var jwtKey = builder.Configuration["Jwt:Key"] ?? "4bdd79e63c5333ea52980b68f9149eee233554c72af1a9eb05d60819a284c09d";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "huginn-auth-service";

var app = builder.Build();
app.UseCors();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "huginn-auth-service" }));

// Rota auxiliar para gerar hash BCrypt durante a configuração inicial
app.MapPost("/api/auth/dev-hash", ([FromBody] HashRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Password))
        return Results.BadRequest(new { error = "Password é obrigatório." });

    var hash = BCrypt.Net.BCrypt.HashPassword(req.Password, workFactor: 11);
    return Results.Ok(new { hash });
});

app.MapPost("/api/auth/login", async ([FromBody] LoginRequest req, IConfiguration config) =>
{
    var connString = config.GetConnectionString("HuginnBotDb")
        ?? throw new InvalidOperationException("ConnectionStrings:HuginnBotDb não configurada.");

    await using var conn = new NpgsqlConnection(connString);

    const string sql = """
        SELECT
            u.id_usuario AS IdUsuario,
            u.id_empresa AS IdEmpresa,
            e.nm_empresa AS NmEmpresa,
            e.nm_apelido_empresa AS NmApelidoEmpresa,
            e.nm_cnpj_empresa AS NmCnpjEmpresa,
            u.nm_usuario AS NmUsuario,
            u.ds_email_usuario AS DsEmailUsuario,
            u.ds_password_usuario AS DsPasswordUsuario,
            u.ds_role_usuario AS DsRoleUsuario
        FROM tb_usuarios u
        INNER JOIN tb_empresas e ON e.id_empresa = u.id_empresa
        WHERE LOWER(e.nm_apelido_empresa) = LOWER(@NmApelidoEmpresa)
          AND LOWER(u.ds_email_usuario) = LOWER(@DsEmailUsuario)
          AND u.is_active_usuario = TRUE
          AND e.is_active_empresa = TRUE
        LIMIT 1;
        """;

    var row = await conn.QueryFirstOrDefaultAsync<UsuarioAuthRow>(sql, new
    {
        NmApelidoEmpresa = (req.NmApelidoEmpresa ?? string.Empty).Trim(),
        DsEmailUsuario = (req.DsEmailUsuario ?? string.Empty).Trim()
    });

    if (row is null ||
        string.IsNullOrWhiteSpace(row.DsPasswordUsuario) ||
        string.IsNullOrEmpty(req.DsPasswordUsuario) ||
        !BCrypt.Net.BCrypt.Verify(req.DsPasswordUsuario, row.DsPasswordUsuario))
    {
        return Results.Unauthorized();
    }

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
            nm_cnpj_empresa = row.NmCnpjEmpresa
        },
        usuario = new
        {
            id_usuario = row.IdUsuario,
            nm_usuario = row.NmUsuario,
            ds_email_usuario = row.DsEmailUsuario,
            ds_role_usuario = row.DsRoleUsuario
        }
    });
});

app.Run("http://0.0.0.0:5080");

record HashRequest(string Password);
record LoginRequest(string NmApelidoEmpresa, string DsEmailUsuario, string DsPasswordUsuario);

record UsuarioAuthRow(
    Guid IdUsuario,
    Guid IdEmpresa,
    string NmEmpresa,
    string NmApelidoEmpresa,
    string NmCnpjEmpresa,
    string NmUsuario,
    string DsEmailUsuario,
    string DsPasswordUsuario,
    string DsRoleUsuario
);