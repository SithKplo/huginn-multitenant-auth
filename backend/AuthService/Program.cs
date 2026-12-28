using System.Security.Claims;
using System.Text;
using AuthService.Data;
using AuthService.Endpoints;
using AuthService.Extensions;
using AuthService.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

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

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Jwt:Key não configurada.");

    jwtKey = "4bdd79e63c5333ea52980b68f9149eee233554c72af1a9eb05d60819a284c09d";
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "huginn-auth-service";

builder.Services.AddSingleton<DbConnectionFactory>();
builder.Services.AddScoped<EvolutionService>();
builder.Services.AddScoped<DifyKnowledgeService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtIssuer,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminPolicy", policy =>
        policy.RequireAuthenticatedUser()
              .RequireAssertion(ctx => ctx.User.IsAdminOrMaster()));

    options.AddPolicy("SuperAdminPolicy", policy =>
        policy.RequireAuthenticatedUser()
              .RequireAssertion(ctx => ctx.User.IsSuperAdmin()));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Huginn AuthService API",
        Version = "v1",
        Description = "API de autenticação e gestão multi-tenant (Empresas e Usuários)."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Informe o token JWT obtido em POST /api/auth/login."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddHttpClient();
builder.Services.AddDataProtection();
builder.Services.AddSingleton<AzureSecretProtector>();

builder.Services.AddDataProtection();
builder.Services.AddSingleton<AzureSecretProtector>();
builder.Services.AddScoped<SharePointService>();

builder.Services.AddScoped<AgendamentoCargaService>();

var app = builder.Build();

var swaggerEnabled = app.Configuration.GetValue<bool?>("Swagger:Enabled") ?? true;
if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Huginn AuthService API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "huginn-auth-service" }))
   .WithTags("Health")
   .WithSummary("Verifica a saúde do serviço")
   .Produces(StatusCodes.Status200OK);

app.MapAuthEndpoints(app.Environment.IsDevelopment(), jwtKey, jwtIssuer);
app.MapEmpresaEndpoints();
app.MapUsuarioEndpoints();
app.MapConfiguracaoEndpoints();
app.MapEvolutionEndpoints();
app.MapSharePointEndpoints();
app.MapAgendamentosCargaEndpoints();

app.Run("http://0.0.0.0:5080");