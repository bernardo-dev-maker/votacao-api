using System;
using System.Collections.Generic;
using System.Text;

// ============================================================
// DailyFinanceSummaryDto.cs
// ------------------------------------------------------------
// Resumo financeiro de um dia + comparação com ontem + por hora.
//
// Usado por:
//   - Tela do Caixa (usa só os campos antigos)
//   - Dashboard admin (usa os campos novos: Comparison, Hourly)
//
// Todos os campos novos são OPCIONAIS — quem não usa, ignora.
// ============================================================

namespace VotingSystem.Application.DTOs;

public class DailyFinanceSummaryDto
{
    // ─── Campos originais (mantidos pra não quebrar ninguém) ───
    public DateTime Date { get; set; }
    public Guid? OperatorUserId { get; set; }
    public int TotalTokensIssued { get; set; }
    public int TotalVotesIssued { get; set; }
    public decimal TotalRevenue { get; set; }

    // ─── NOVO: comparação com o dia anterior ───
    // Só vem preenchido quando o parâmetro includeComparison=true
    public DailyComparisonDto? Comparison { get; set; }

    // ─── NOVO: distribuição por hora (pro gráfico) ───
    public List<HourlyFinanceDto> Hourly { get; set; } = new();
}

// Comparação do dia atual com o dia anterior
public class DailyComparisonDto
{
    // Valores de ontem
    public int TotalTokensIssued { get; set; }
    public int TotalVotesIssued { get; set; }
    public decimal TotalRevenue { get; set; }

    // Percentuais de variação (ex: 22.8 = +22,8%)
    // Negativo = caiu; Positivo = subiu; 0 = estável
    public double TokensDeltaPct { get; set; }
    public double VotesDeltaPct { get; set; }
    public double RevenueDeltaPct { get; set; }
}

// Distribuição de vendas por hora (usado no gráfico)
public class HourlyFinanceDto
{
    public int Hour { get; set; }           // 0-23
    public int TotalTokens { get; set; }
    public int TotalVotes { get; set; }
    public decimal TotalRevenue { get; set; }
}
