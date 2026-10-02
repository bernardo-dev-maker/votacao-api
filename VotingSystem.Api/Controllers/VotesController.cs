using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Infraestructure.Repositories;
using VotingSystem.Infraestructure.Security;
using VotingSystem.Application.Interfaces;


namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")] //Define a rota da requisação HTTP para : api/votes
[Authorize]
public class VotesController : ControllerBase
{
    private readonly IVoteRepository _voteRepository;
    private readonly ITokenService _tokenService;

    //INJEÇÃO DE DEPENDÊNCIA: O .NET entrega o repositório e o serviço de hash prontos para o uso
    public VotesController(IVoteRepository voteRepository, ITokenService tokenService)
    {
        _voteRepository = voteRepository;
        _tokenService = tokenService;
    }

    [HttpPost] //Exige que o cliente envie os dados via método POST (segurança de formulários)
    public async Task<IActionResult> Vote([FromBody] VoteRequest request)
    {
        // CRÍTICO: Nunca enviamos o token digitado em texto puro para o banco.
        // O TokenService gera o Hash SHA-256 que corresponde à coluna PublicTokenHash do SQL Server.
        string tokenHash = _tokenService.GenerateTokenHash(request.PublicToken);

        Console.WriteLine("=========================");
        Console.WriteLine($"TOKEN ORIGINAL: {request.PublicToken}");
        Console.WriteLine($"TOKEN HASH: {tokenHash}");
        Console.WriteLine("============================");

        // ATÔMICO: Executa a Stored Procedure sp_RegisterVote no SQL Server com UPDLOCK/ROWLOCK.
        // O banco faz a trava de linha e a queima do token no mesmo milissegundo

        bool success = await _voteRepository.RegisterVoteAsync(
            tokenHash,
            request.EventId,
            request.GladiatorId,
            request.VoterId,
            request.UrnId
        );


        // Se a Stored Procedure recusar (token inexistente, já queimado ou que o evento já expirado)
        if (!success)
        {
            return BadRequest(new { message = "Não foi possível registar o voto. Token inválido ou expirado." });
        }

        //Voto confirmado no banco e mensagem enviada para a fila  do SSignalR (OutboxMessages)
        return Ok(new { message = "Voto registrado com sucesso!" });


    }

    //Ponto que busca o Placar de votos dos gladiadores
    [HttpGet("PlacarParcial")]
    public async Task<IActionResult> GetPartilResult(Guid eventId)
    {
        var result = await _voteRepository.GetPartialResultAsync(eventId);
        return Ok(result);
    }
}

// DTO (Data Transfer Object): Estrutura do JSON enviado pelo aplicativo/celular na hora de votar
public record VoteRequest(
    string PublicToken,
    Guid EventId,
    int GladiatorId,
    Guid VoterId,
    Guid? UrnId
);