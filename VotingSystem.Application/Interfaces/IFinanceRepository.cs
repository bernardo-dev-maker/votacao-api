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

        // Gera um relatório financeiro agregado para um período,
        // com filtros opcionais por caixa e por evento.
        Task<FinanceReportDto> GetReportAsync(
            DateTime start,
            DateTime end,
            Guid? userId = null,
            Guid? eventId = null);


        // Retorna o relatório de comissão da plataforma pra um mês específico,
        // com o histórico dos meses anteriores já registrados.
        Task<CommissionReportDto> GetCommissionReportAsync(int ano, int mes);


        // Atualiza a % da comissão da plataforma.
        // Insere um novo registro em CommissionSettings (histórico preservado).
        // Retorna o valor atualizado.
        Task<decimal> UpdateCommissionAsync(decimal newPercentual, Guid updatedByUserId);



        // Marca um mês específico como pago.
        // Só funciona se o mês já foi registrado em Comissoes.
        // Retorna true se atualizou, false se não encontrou ou se já estava pago.
        Task<bool> MarkCommissionPaidAsync(int ano, int mes);

    }
}
