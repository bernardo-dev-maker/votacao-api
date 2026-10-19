using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using VotingSystem.Api.Middlewares;
using VotingSystem.Api.Hubs;
using VotingSystem.Api.Services;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using VotingSystem.Infraestructure.Repositories;
using VotingSystem.Infraestructure.Repositories.Services;
using VotingSystem.Infraestructure.Security;
using VotingSystem.Infraestructure.Services;


// Força o .NET a usar o TLS do próprio sistema
AppContext.SetSwitch("Switch.Microsoft.Data.SqlClient.UseSystemDefaultSecureProtocols", true);


var secret = Environment.GetEnvironmentVariable("JwtSettings__Secret");
Console.WriteLine($"DEBUG: Secret lido = {(string.IsNullOrEmpty(secret) ? "VAZIO" : "OK")}");

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

// ============================================================
// SERILOG — Logging estruturado (arquivo + console)
// ============================================================
builder.Host.UseSerilog((context, services,  configuration) => configuration

    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        "logs/log-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7
    )
);


// Add services to the container.

// 1. REGISTRO DE SERVIÇOS (Injeção de Dependência)
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    });

// ── Limite de upload de formulários (fotos) ──
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 10 * 1024 * 1024; // 10 MB
});


// Define o tempo de vida como Transient (uma nova instância criada a cada requisição HTTP)
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IVoteRepository, VoteRepository>();
builder.Services.AddScoped<ITokenRepository, TokenRepository>();
builder.Services.AddScoped<IGladiatorRepository, GladiatorRepository>();
builder.Services.AddScoped<IEventRepository, EventRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IFinanceRepository, FinanceRepository>();
builder.Services.AddScoped<IActivityRepository, ActivityRepository>();

// ============================================================
// CONSTRUÇÃO MANUAL DA STRING DE CONEXÃO (Para Railway)
// ============================================================
var connBuilder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder();
connBuilder.DataSource = "interchange.proxy.rlwy.net,36595";
connBuilder.InitialCatalog = "LigaRompimento";
connBuilder.UserID = "sa";
connBuilder.Password = "Ms7!6ouqw5d98uiccn410wrvr83"; // Senha exata
connBuilder.Encrypt = false;
connBuilder.TrustServerCertificate = true;
string finalConnectionString = connBuilder.ConnectionString;

builder.Services.AddTransient(provider =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    return new CaixaLimitRepository(connectionString!);
});
builder.Services.AddMemoryCache();


// ── SignalR: comunicação em tempo real (placar) ──
builder.Services.AddSignalR();


// ── Background service: lê OutboxMessages e notifica eleitores ──
builder.Services.AddHostedService<OutboxProcessor>();

// ── Configurações de email ──
builder.Services.Configure<EmailSettings>(
    builder.Configuration.GetSection("EmailSettings"));

// ── Serviço de envio de email ──
builder.Services.AddScoped<IEmailService, GmailEmailService>();


// ── Configurações da Cloudinary (armazenamento de imagens) ──
builder.Services.Configure<CloudinarySettings>(
    builder.Configuration.GetSection("CloudinarySettings"));

// ── Serviço de upload de imagens ──
builder.Services.AddScoped<IImageService, CloudinaryImageService>();

// Configura o Swagger para podermos testar os endpoints visualmente no navegador
builder.Services.AddEndpointsApiExplorer();

// Registra a autenticação definindo o JwtBearer como esquema padrão
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var jwtKey = builder.Configuration["JwtSettings:Secret"]
        ?? throw new InvalidOperationException("A chave 'JwtSettings:Secret' não foi configurada no appsettings.json!");

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer =  false,
        ValidateAudience = false,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
        ValidAudience = builder.Configuration["JwtSettings:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtKey))
    };
});

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo 
    { 
        Title = "VotingSystem API", 
        Version = "v1" 
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Digite 'Bearer' seguido do seu token JWT. Exemplo: Bearer eyjhbGci0i...",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT"
    });

    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
    });
});


builder.Services.AddCors(options =>
{
    options.AddPolicy("VitePolicy", policy =>
    {
        // Lê a lista de origens permitidas do appsettings.js
        var origins = builder.Configuration
            .GetSection("AllowedOrigins")
            .Get<string[]>() ?? Array.Empty<string>();

        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});


// ============================================================
// RATE LIMITING — Proteção contra abuso por IP
// ============================================================
builder.Services.AddRateLimiter(options =>
{
    // ────────────────────────────────────────────────────────
    // Helper: decide a chave do rate limit
    //   - Se logado → usa o ID do usuário (isolado por conta)
    //   - Se anônimo → usa o IP (fallback)
    // ────────────────────────────────────────────────────────
    static string GetRateLimitKey(HttpContext context)
    {
        var userId = context.User?.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        if (!string.IsNullOrEmpty(userId))
            return $"user_{userId}";

        return $"ip_{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }

    // ── Política "auth" — 5/min (por IP, é anônimo) ──
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GetRateLimitKey(httpContext),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // ── Política "votos" — 20/min (por usuário) ──
    options.AddPolicy("votos", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GetRateLimitKey(httpContext),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // ── Política "default" — 200/min (por usuário) ──
    options.AddPolicy("default", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GetRateLimitKey(httpContext),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 200,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // ── Resposta quando o limite é excedido ──
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = 429;
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            "{\"message\":\"Muitas requisições. Tente novamente em alguns segundos.\"}",
            cancellationToken);
    };
});


var app = builder.Build();


// 1. O middleware entra logo AQUI, no início do pipeline
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}


app.UseHsts();

// Só redireciona HTTPS em desenvolvimento local.
// Em produção (Railway), o SSL é terminado antes de chegar à API.

if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseSerilogRequestLogging();

app.UseCors("VitePolicy");

app.UseAuthentication();

app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();


// ── SignalR: endpoint do hub do placar ──
app.MapHub<PlacarHub>("/hubs/placar");

app.Run();
