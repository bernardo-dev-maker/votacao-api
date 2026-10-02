using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Api.DTOs;
using VotingSystem.Infraestructure.Repositories;
using System.Security.Claims;


namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/controller")]
[Authorize]
public class CaixaLimitController : ControllerBase
{
    private readonly CaixaLimitRepository _limitRepository;

    public CaixaLimitController(CaixaLimitRepository limitRepository)
    {
        _limitRepository = limitRepository;
    }

    [HttpPost("DefinirLimite")]
    public async Task<IActionResult> SetLimit([FromBody] SetCaixaLimitRequest request)
    {
        await _limitRepository.UpsertLimitAsync(
            request.UserId,
            System.DateTime.Now,
            request.MaxVotesAllowed,
            request.AdminUserId
        );

        return Ok(new { message = $"Limite de {request.MaxVotesAllowed} votos definido com sucesso para o caixa!" });
    }

    [HttpGet("meu-saldo")]
    public async Task<IActionResult> GetMeuSaldo()
    {
        // 1. Pega o userId do token JWT (nameid)
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new { message = "Token inválido ou sem identidade de usuário." });
        }

        // 2. Calcula o dia atual (hora local do servidor)
        var hoje = System.DateTime.Now.Date;

        // 3. Busca o limite do dia (pode ser null se o admin não definiu)
        var limiteHoje = await _limitRepository.GetMaxVotesAllowedAsync(userId, hoje) ?? 0;

        // 4. Busca quantos votos já foram emitidos hoje por esse caixa
        var emitidoshoje = await _limitRepository.GetTotalVotesGeneratedTodayAsync(userId, hoje);

        // 5. Calcula o saldo disponível
        var saldoDisponivel = limiteHoje - emitidoshoje;
        if (saldoDisponivel < 0) saldoDisponivel = 0; // nunca negativo

        // 6. Retorna
        return Ok(new
        {
            date = hoje,
            limiteHoje,
            emitidoshoje,
            saldoDisponivel
        });
    }
}
