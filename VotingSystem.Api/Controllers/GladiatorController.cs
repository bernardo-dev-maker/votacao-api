using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class GladiatorController : ControllerBase
{
    private readonly IGladiatorRepository _gladiatorRepository;

    public GladiatorController(IGladiatorRepository gladiatorRepository)
    {
        _gladiatorRepository = gladiatorRepository;
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create([FromBody] CreateGladiatorDto dto)
    {
        // Chma o repositório desacoplacodo para persistir no SQL Server e retornar o Id recém-gerado
        int id = await _gladiatorRepository.CreateAsync(dto);

        //Retorna HTTP 201 Created apontando o ID gerado (padrão RESTful)
        return CreatedAtAction(nameof(Create), new { id }, dto);
    }

    // Obtém a lista completa de gladiadores cadastrados no sistema
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        //Executa a leitura otimizada com WITH (NOLOCK) através do repositório
        var gladiators = await _gladiatorRepository.GetAllAsync();

        // Retorna HTTP 200 OK com a lista de gladiadores no corpo da resposta
        return Ok(gladiators);
    }


    // Obtém apenas os gladiadores de um evento/batalha específico
    [HttpGet("event/{eventId:guid}")] // Vai fazer o Get na tela da Urna de votação
    public async Task<IActionResult> GetByEventId(Guid eventId)
    {
        var gladiators = await _gladiatorRepository.GetByEventIdAsync(eventId);
        return Ok(gladiators);
    }


    // Atualiza um gladiador existente com base no ID informado
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateGladiatorDto dto)
    {
        bool updated = await _gladiatorRepository.UpdateAsync(id, dto);

        if (!updated)
        {
            // Se o ID não for encontrado no banco, retorna HTTP 404 Not Found
            return NotFound(new { message = "Gladiador não encontrado." });
        }

        // Retorna HTTP 204 No Content indicando alteração concluída
        return NoContent();
    }


    // Deleta um gladiador existente (só permitido se o evento estiver em rascunho)
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _gladiatorRepository.DeleteAsync(id);

        return result switch
        {
            // Gladiador não encontrado
            DeleteGladiatorResult.NotFound =>
                NotFound(new { message = "Gladiador não encontrado." }),

            // Evento já ativado/encerrado → lista congelada
            DeleteGladiatorResult.EventNotDraft =>
                BadRequest(new { message = "Não é possível excluir gladiadores de um evento já ativado. Desative ou apague o evento se ele ainda for um rascunho." }),

            // Sucesso
            DeleteGladiatorResult.Success =>
                NoContent(),

            // Fallback (nunca deve cair aqui)
            _ => StatusCode(500, new { message = "Erro inesperado ao deletar gladiador." })
        };
    }


}
