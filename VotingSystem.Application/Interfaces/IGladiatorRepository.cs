using System;
using System.Collections.Generic;
using System.Text;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Application.Interfaces;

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
}
