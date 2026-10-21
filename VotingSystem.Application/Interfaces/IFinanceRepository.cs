using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces
{
    public interface IFinanceRepository
    {
        // ─── Preços (mantidos) ───
        Task<PricingResponse?> GetCurrentPricingAsync();
        Task<bool> UpdatePricingAsync(decimal newPrice, Guid updatedByUserId);

        // ─── Resumos diários e relatórios (mantidos) ───
        Task<DailyFinanceSummaryDto> GetDailySummaryAsync(DateTime date, string timeZoneId, Guid? operatorUserId = null);
        Task<FinanceReportDto> GetReportAsync(
            DateTime start,
            DateTime end,
            Guid? userId = null,
            Guid? eventId = null);

        // ─── Configuração de % (mantido) ───
        Task<decimal> UpdateCommissionAsync(decimal newPercentual, Guid updatedByUserId);

        // ─── NOVO: modelo de ciclo rolante ───
        // Acumulados gerais (bruto / plataforma / liga)
        Task<ComissaoAcumuladosDto> GetComissaoAcumuladosAsync();

        // Ciclo atual (desde UltimaDataPaga até agora)
        Task<CicloAtualDto> GetCicloAtualAsync();

        // Simulação: quanto seria o ciclo se fechasse em "ate"
        Task<CicloAtualDto> GetCicloAteAsync(DateTime ate);

        // Histórico dos últimos N ciclos fechados
        Task<IEnumerable<HistoricoCicloDto>> GetHistoricoCiclosAsync(int limit = 12);

        // Fecha o ciclo atual: marca como pago + inicia novo
        Task<FecharCicloResponseDto> FecharCicloAsync(DateTime dataCorte, Guid userId);

        // ─── LEGADO (mantidos na interface pra compatibilidade) ───
        // Não use em código novo. Endpoints que os chamam estão comentados.
        Task<CommissionReportDto> GetCommissionReportAsync(int ano, int mes);
        Task<bool> MarkCommissionPaidAsync(int ano, int mes);
    }
}