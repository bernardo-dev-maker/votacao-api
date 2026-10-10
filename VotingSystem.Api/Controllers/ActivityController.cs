// ============================================================
// ActivityController.cs
// ------------------------------------------------------------
// Expõe o endpoint que retorna a timeline de "Atividade Recente".
//
// Endpoint: GET /api/Activity/recent?limit=10
//
// Protegido: só Admin e Plataforma podem ver.
// (Eleitor/Caixa/Urna não têm acesso ao dashboard admin.)
//
// Padrão de arquitetura:
//   Controller (aqui)     → escuta HTTP, valida input
//   Repository (já feito) → faz o SQL e devolve dados
// ============================================================

// [Authorize], [AllowAnonymous] vêm daqui
using Microsoft.AspNetCore.Authorization;

// ControllerBase, [ApiController], [HttpGet], IActionResult, [FromQuery]
using Microsoft.AspNetCore.Mvc;

// A interface do repositório que vamos usar
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Api.Controllers;

// [ApiController] = "essa classe é um controller HTTP"
// [Route("api/[controller]")] = "URL base é /api/Activity"
// [Authorize(Roles = "Admin,Plataforma")] = "só logados com essas roles"
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin,Plataforma")]
public class ActivityController : ControllerBase
{
    // Interface injetada pelo .NET no construtor
    // (o .NET sabe qual implementação usar por causa do Program.cs)
    private readonly IActivityRepository _activityRepository;

    public ActivityController(IActivityRepository activityRepository)
    {
        _activityRepository = activityRepository;
    }

    // GET: api/Activity/recent?limit=10
    // [HttpGet("recent")] = a URL completa vira /api/Activity/recent
    // [FromQuery] = "o parâmetro `limit` vem da query string (?limit=10)"
    [HttpGet("recent")]
    public async Task<IActionResult> GetRecent([FromQuery] int limit = 10)
    {
        // ─── Sanitização de input ───
        // Nunca confie no cliente. Se ele mandar limit=-5 ou limit=99999,
        // a gente corrige pra faixa segura.
        if (limit < 1) limit = 1;
        if (limit > 50) limit = 50;

        // ─── Chama o repositório ───
        var items = await _activityRepository.GetRecentAsync(limit);

        // ─── Retorna 200 OK com o JSON ───
        // O ASP.NET converte automaticamente a lista em JSON.
        return Ok(items);
    }
}