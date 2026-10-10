using System.Runtime.Intrinsics.X86;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Api.DTOs;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using VotingSystem.Infraestructure.Security;


namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TokenController : ControllerBase
{
    private readonly ITokenService _tokenService;
    private readonly ITokenRepository _tokenRepository;

    public TokenController(ITokenService tokenService, ITokenRepository tokenRepository)
    {
        _tokenService = tokenService;
        _tokenRepository = tokenRepository;
    }

    [HttpPost("GerarToken")]
    [Authorize(Roles = "Admin, Plataforma, Caixa")]
    public async Task<IActionResult> Generate([FromBody] GenerateTokenRequest request)
    {
        if (request.Quantity <= 0)
        {
            return BadRequest(new { message = "A quantidade de votos deve ser maior que zero." });
        }

        try
        {

            string rawToken = await _tokenService.GenerateTokenAsync(
                request.EventId,
                request.Quantity,
                request.CreatedByUserId
            );

            return Ok(new
            {
                message = "Token gerado com sucesso!",
                token = rawToken,
                quantity = request.Quantity
            });
        }
        catch (InvalidOperationException ex)
        {
            // Retorna 400 com a mensagem amigável contida na excessão
            return BadRequest(new { message = ex.Message });
        }
    }

    // Método que busca o tokens emitidos hoje
    [HttpGet("meus-tokens-hoje")]
    [Authorize(Roles = "Admin, Plataforma, Caixa")]
    public async Task<IActionResult> GetMeusTokensHoje()
    {
        // 1. Pega o userId do token JWT (nameid)
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new { message = "Token inválido ou sem identificação de usuário." });
        }

        // 2.Busca os tokens do dia pro esse caixa
        var tokens = await _tokenRepository.GetTokensTodayAsync(userId);

        // 3. Retorna a lista
        return Ok(tokens);
    }



    // GET: api/Token/buscar?q=termo
    // Busca tokens por: token, email ou nome (do caixa ou do eleitor)
    // Só admin pode usar.
    // Exemplo: /api/Token/buscar?q=LR-3FCD4E39
    // Exemplo: /api/Token/buscar?q=bernardo@gmail.com
    [HttpGet("buscar")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Buscar([FromQuery] string q)
    {
        // Se não veio termo de busca, retorna erro claro
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest(new { message = "Informe um termo de busca." });
        }

        // Busca no repositório
        var results = await _tokenRepository.SearchTokensAsync(q.Trim());
        return Ok(results);
    }

}

