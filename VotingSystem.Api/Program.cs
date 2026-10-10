using Microsoft.OpenApi;
using VotingSystem.Application.Interfaces;
using VotingSystem.Infraestructure.Repositories;
using VotingSystem.Infraestructure.Repositories.Services;
using VotingSystem.Infraestructure.Security;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Text;
using VotingSystem.Api.Middlewares;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// 1. REGISTRO DE SERVIÇOS (Injeção de Dependência)
//builder.Services.AddControllers();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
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
builder.Services.AddTransient(provider =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    return new CaixaLimitRepository(connectionString!);
});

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
        policy.WithOrigins(
            "http://localhost:5173",  // eleitor
            "http://localhost:5174", // caixa
            "http://localhost:5175",    // urna
            "http://localhost:5176"    // admin
            )
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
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

app.UseHttpsRedirection();

app.UseCors("VitePolicy");

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
