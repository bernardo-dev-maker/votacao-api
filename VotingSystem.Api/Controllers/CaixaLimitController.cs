using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Api.DTOs;
using VotingSystem.Infraestructure.Repositories;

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

    /// <summary>
    /// Helper privado que resolve a data "Hoje" no fuso horário operacional exato (igual ao FinanceController)
    /// </summary>
    private DateTime ObterHojeNoFusoLocal(string? timeZoneIdHeader = null)
    {
        var timeZoneId = timeZoneIdHeader
                         ?? Request.Query["timeZoneId"].FirstOrDefault()
                         ?? "Africa/Luanda"; // Fuso padrão da operação comercial

        TimeZoneInfo userTimeZone;
        try
        {
            userTimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch
        {
            try
            {
                string mappedZone = timeZoneId.Contains("Luanda", StringComparison.OrdinalIgnoreCase) ? "Africa/Luanda" : "UTC";
                userTimeZone = TimeZoneInfo.FindSystemTimeZoneById(mappedZone);
            }
            catch
            {
                userTimeZone = TimeZoneInfo.Utc;
            }
        }

        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, userTimeZone).Date;
    }

    [HttpPost("DefinirLimite")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> SetLimit([FromBody] SetCaixaLimitRequest request)
    {
        var hoje = ObterHojeNoFusoLocal();

        await _limitRepository.UpsertLimitAsync(
            request.UserId,
            hoje,
            request.MaxVotesAllowed,
            request.AdminUserId
        );

        return Ok(new { message = $"Limite de {request.MaxVotesAllowed} votos definido com sucesso para o caixa!" });
    }

    [HttpGet("meu-saldo")]
    [Authorize(Roles = "Admin, Plataforma, Caixa")]
    public async Task<IActionResult> GetMeuSaldo([FromQuery] string? timeZoneId)
    {
        // 1. Pega o userId do token JWT (nameid)
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new { message = "Token inválido ou sem identidade de usuário." });
        }

        // 2. Calcula o "hoje" real no fuso local da operação (exatamente igual ao Admin)
        var hoje = ObterHojeNoFusoLocal(timeZoneId);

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

    // GET: api/controller/limites - Lista os limites de todos os caixas ativos
    [HttpGet("limites")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> GetAllLimits([FromQuery] DateTime? date, [FromQuery] string? timeZoneId)
    {
        // Se não veio data, usa o "hoje" no fuso local
        var dia = date?.Date ?? ObterHojeNoFusoLocal(timeZoneId);

        var limites = await _limitRepository.GetAllLimitsAsync(dia);
        return Ok(limites);
    }
}