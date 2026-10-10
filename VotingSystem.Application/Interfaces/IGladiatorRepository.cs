using System;
using System.Collections.Generic;
using System.Text;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Application.Interfaces;



// Resultado possível ao tentar deletar um gladiador
public enum DeleteGladiatorResult
{
    Success,       // Deletado com sucesso
    NotFound,      // Gladiador não existe
    EventNotDraft  // Evento não está em rascunho (bloqueado)
}

public interface IGladiatorRepository
{
    //Cadastra um novo gladiador e devolve o ID gerado
    Task<int> CreateAsync(CreateGladiatorDto dto);

    // Retorna a lista de todos os gladiadores ativos cadastrados no sistema
    Task<IEnumerable<GladiatorResultDto>> GetAllAsync();

    // Filtra e retorna apenas os gladiadores vinculados a um evento específico
    Task<IEnumerable<GladiatorResultDto>> GetByEventIdAsync(Guid eventId);

    // Atualiza os dados de um gladiador e retorna true se o registro foi alterado
    Task<bool> UpdateAsync(int id, UpdateGladiatorDto dto);

    // Deleta um gladiador (só permitido se o evento estiver em rascunho)
    Task<DeleteGladiatorResult> DeleteAsync(int id);

}
