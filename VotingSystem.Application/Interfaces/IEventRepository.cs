using System;
using System.Collections.Generic;
using System.Text;
using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces
{

    // Resultado possível ao tentar deletar um evento
    public enum DeleteEventResult
    {
        Success,        // Deletado com sucesso
        NotFound,       // Evento não existe
        EventNotDraft   // ACTIVE ou FINISHED = bloqueado
    }

    public interface IEventRepository
    {
        // Cria um novo evento no banco e retorna o GUID gerado
        Task<Guid> CreateAsync(CreateEventDto dto);

        // Retorna o evento que está ativo no momento para a urna carregar os gladiadores
        Task<EventResultDto?>
            GetActiveEventAsync();

        // Alterna qual evento está ativo, desativando os anteriores
        Task<bool> UpdateStatusAsync(Guid eventId, string status);

        // Consulta o evento finalizado
        Task<IEnumerable<FinishedEventDto>> GetFinishedEventsAsync();


        // Lista todos os eventos, com filtro opcional por status
        Task<IEnumerable<EventListItemDto>> GetAllEventsAsync(string? status);

        // Deleta um evento em rascunho (junto com seus gladiadores, se houver)
        Task<DeleteEventResult> DeleteAsync(Guid id);
    }
}
