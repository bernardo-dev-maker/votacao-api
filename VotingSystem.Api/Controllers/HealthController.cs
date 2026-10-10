// ============================================================
// HealthController.cs
// ------------------------------------------------------------
// O "check-up" do sistema. Quando chamado, responde:
//   1. A API está viva? (sempre sim, se chegou até aqui)
//   2. O banco de dados está respondendo?
//
// Retorna 200 se tudo ok, 503 se algo falhou.
//
// Endpoint: GET /api/Health
// Público (sem login) — pra monitores externos poderem chamar.
//
// Usado por:
//   - Dashboard admin (bloco "ATENÇÃO")
//   - Monitor externo (UptimeRobot, etc.) em produção
//   - Load balancer (se um dia escalar)
// ============================================================

// Stopwatch = cronômetro. Vamos usá-lo pra medir quanto tempo o banco leva.
using System.Diagnostics;

// [AllowAnonymous] vem daqui
using Microsoft.AspNetCore.Authorization;

// ControllerBase, [ApiController], [HttpGet], IActionResult vêm daqui
using Microsoft.AspNetCore.Mvc;

// SqlConnection, SqlCommand — pra testar a conexão com o SQL Server
using Microsoft.Data.SqlClient;

// O namespace do projeto. O .NET usa isso pra organizar as classes.
namespace VotingSystem.Api.Controllers;

// [ApiController] = "essa classe é um controller HTTP"
// [Route("api/[controller]")] = "a URL base é /api/Health"
//   (o [controller] pega o nome da classe sem "Controller" → "Health")
[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    // Guarda a connection string pra usar em qualquer método
    private readonly string _connectionString;

    // Construtor — o .NET injeta IConfiguration automaticamente
    // (é o mecanismo de injeção de dependência)
    public HealthController(IConfiguration configuration)
    {
        // Pega a string "DefaultConnection" do appsettings.json
        // Se não existir, joga exceção (melhor falhar cedo do que depois)
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "A ConnectionString 'DefaultConnection' não foi configurada.");
    }

    // GET: api/Health
    // [HttpGet] = responde a requisições GET
    // [AllowAnonymous] = NÃO exige login (qualquer um pode chamar)
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get()
    {
        // ─── Variáveis de saída ───
        bool dbOk = false;              // banco respondeu?
        int latencyMs = 0;              // quanto tempo levou (ms)
        string? dbError = null;         // mensagem de erro (se falhar)

        // ─── Tenta conectar no banco ───
        // try/catch: se der erro, captura em vez de explodir
        try
        {
            // Stopwatch = cronômetro ligado
            var sw = Stopwatch.StartNew();

            // using var = "abre, usa, e fecha automaticamente no fim do bloco"
            // Isso garante que a conexão NÃO fica pendurada se der erro.
            using var connection = new SqlConnection(_connectionString);

            // Abre conexão de forma assíncrona (não trava a thread)
            await connection.OpenAsync();

            // Query mais barata possível: "SELECT 1"
            // Se o banco responder isso, ele tá vivo.
            using var cmd = new SqlCommand("SELECT 1", connection);
            await cmd.ExecuteScalarAsync();

            // Para o cronômetro e guarda a duração
            sw.Stop();
            latencyMs = (int)sw.ElapsedMilliseconds;
            dbOk = true;
        }
        catch (Exception ex)
        {
            // Se falhou, guarda o motivo (ex: "timeout", "login failed")
            dbError = ex.Message;
        }

        // ─── Monta a resposta ───
        var status = dbOk ? "healthy" : "unhealthy";

        // 200 = OK; 503 = Service Unavailable
        // Por que 503? Padrão HTTP. Monitores externos entendem automaticamente.
        var statusCode = dbOk ? 200 : 503;

        // O objeto que vira JSON na resposta
        var payload = new
        {
            status,
            checks = new
            {
                // A API sempre tá ok se chegou até aqui
                api = new
                {
                    ok = true,
                    // TickCount64 = milissegundos desde o boot do processo
                    // Divide por 1000 → segundos
                    uptimeSeconds = Environment.TickCount64 / 1000
                },
                // Objeto condicional: se dbOk → { ok: true, latencyMs }
                //                    senão  → { ok: false, error }
                // O (object) força o C# a aceitar dois tipos diferentes
                database = dbOk
                    ? (object)new { ok = true, latencyMs }
                    : new { ok = false, error = dbError }
            },
            // Data/hora em UTC (padrão internacional)
            timestamp = DateTime.UtcNow
        };

        // Devolve o JSON com o status HTTP calculado
        return StatusCode(statusCode, payload);
    }
}