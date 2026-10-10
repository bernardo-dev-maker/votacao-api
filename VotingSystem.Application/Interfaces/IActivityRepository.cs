// ============================================================
// IActivityRepository.cs
// ------------------------------------------------------------
// "Contrato" do repositório de atividades.
//
// Aqui eu só DIGO O QUE o repositório faz — não COMO ele faz.
// Quem implementa essa interface (ActivityRepository) é que
// decide se usa SQL, MongoDB, ou qualquer outra fonte.
//
// Isso permite:
//   - Trocar a fonte de dados sem quebrar o resto do código
//   - Criar versões "fake" pra testes automatizados
//   - Manter o padrão dos outros repositórios do projeto
//     (IEventRepository, IGladiatorRepository, etc.)
// ============================================================

using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces;

public interface IActivityRepository
{
    // Retorna as N atividades mais recentes do sistema.
    // Mistura tokens emitidos + votos registrados + limites alterados,
    // tudo numa lista só, ordenada por data (mais recente primeiro).
    //
    // Parâmetro:
    //   limit → quantos itens retornar (o controller limita entre 1 e 50)
    //
    // Retorno:
    //   IEnumerable<ActivityItemDto> → coleção pronta pra virar JSON
    Task<IEnumerable<ActivityItemDto>> GetRecentAsync(int limit);
}