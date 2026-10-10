using System.Reflection.Metadata.Ecma335;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EventsController : ControllerBase
{
    //  Injeção da interface do repositório de eventos
    private readonly IEventRepository _eventRepository;

    // O construtor recebe  a dependência que configuramos no Program.cs
    public EventsController(IEventRepository eventRepository)
    {
        _eventRepository = eventRepository;
    }

    // POST: api/Events - Cria um novo evento/batalha
    [HttpPost]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Create([FromBody] CreateEventDto dto)
    {
        //  Chama o repositório para criar o evento no banco de dados
        var eventId = await _eventRepository.CreateAsync(dto);


        // Retorna HTTP 201 Created com o ID gerado no corpo da resposta
        return CreatedAtAction(nameof(GetActive), new { id = eventId }, new { id = eventId });
    }

    // GET: api/Events/active - Consulta o evento que está ativo no momento (usado pela urna)
    [HttpGet("active")]
    [AllowAnonymous]
    public async Task<IActionResult> GetActive()
    {
        // Procura o banco o evento que possui Status = 'ACTIVE'
        var activeEvent = await _eventRepository.GetActiveEventAsync();

        if (activeEvent == null)
        {
            // Se nenhum evento estiver ativo, retorna 404 para o front-end saber que não há votação aberta
            return NotFound(new { message = "Nenhum evento ativo no momento." });
        }

        // Retorna HTTP 200 Ok com os dados do evento ativo
        return Ok(activeEvent);
    }

    // PATCH: api/Events/{id:guid}/status- Altera o status do evento (ex: "ACTIVE", "FINISHED")
    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] string status) 
    {
        //  Garante que o status seja enviado em letras maiúsculas para manter o padrão no banco
        var updated = await _eventRepository.UpdateStatusAsync(id, status.ToUpper());

        if (!updated)
        {
            // Se o ID não for encontrado, retorna HTTP 404
            return NotFound(new { message = "Evento não encontrado." });
        }

        // Retorna HTTP 204 No Content indicando atualização bem sucedida
        return NoContent();
    }


    // GET: api/Events/finished - Lista eventos encerrados com dados do vencedor
    [HttpGet("finished")]
    [AllowAnonymous]
    public async Task<IActionResult> GetFinished()
    {
        var events = await _eventRepository.GetFinishedEventsAsync();
        return Ok(events);
    }


    // GET: api/Events - Lista todos os eventos (com filtro opcional por status)
    // Exemplo: GET /api/Events            → todos
    // Exemplo: GET /api/Events?status=ACTIVE → só ativos
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll([FromQuery] string? status)
    {
        var events = await _eventRepository.GetAllEventsAsync(status);
        return Ok(events);
    }


    // DELETE: api/Events/{id:guid} - Deleta um evento em rascunho
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _eventRepository.DeleteAsync(id);

        return result switch
        {
            // Evento não encontrado
            DeleteEventResult.NotFound =>
                NotFound(new { message = "Evento não encontrado." }),

            // Evento já ativado ou encerrado → histórico protegido
            DeleteEventResult.EventNotDraft =>
                BadRequest(new { message = "Não é possível excluir um evento já ativado ou encerrado. Eventos finalizados são registros históricos permanentes." }),

            // Sucesso
            DeleteEventResult.Success =>
                NoContent(),

            _ => StatusCode(500, new { message = "Erro inesperado ao deletar evento." })
        };
    }

}
