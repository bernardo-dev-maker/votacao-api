using System;
using System.Collections.Generic;

namespace VotingSystem.Application.DTOs
{
    public class CommissionReportDto
    {
        // ─── Período consultado ───
        public int Ano { get; set; }
        public int Mes { get; set; }

        // ─── Dados do mês (do snapshot ou calculado) ───
        public decimal PercentualAtual { get; set; }
        public decimal TotalVendido { get; set; }
        public decimal ValorComissao { get; set; }
        public string Status { get; set; } = "PENDING";
        public DateTime? PaidAt { get; set; }

        // ─── Histórico (mais recentes primeiro) ───
        public List<CommissionHistoryItemDto> Historico { get; set; } = new();
    }

    public class CommissionHistoryItemDto
    {
        public int Ano { get; set; }
        public int Mes { get; set; }
        public decimal TotalVendido { get; set; }
        public decimal Percentual { get; set; }
        public decimal ValorComissao { get; set; }
        public string Status { get; set; } = "PENDING";
        public DateTime? PaidAt { get; set; }
    }
}