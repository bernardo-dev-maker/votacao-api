using System;
using System.Threading.Tasks;
using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces
{
    public interface IFinanceRepository
    {
        // Obtém o preço unitário do voto mais recente registrado
        Task<PricingResponse?> GetCurrentPricingAsync();

        // Salva uma nova alteração de preço para manter o histórico
        Task<bool> UpdatePricingAsync(decimal newPrice, Guid updatedByUserId);

        // Método que pega o resumo diário do Caixa vendendo voto
        Task<DailyFinanceSummaryDto> GetDailySummaryAsync(DateTime date, Guid? operatorUserId = null);
    }
}
