using System;
using System.Collections.Generic;

namespace VotingSystem.Application.DTOs
{
    public class FinanceReportDto
    {
        public PeriodoDto Periodo { get; set; } = new();
        public TotaisDto Totais { get; set; } = new();
        public List<PorCaixaDto> PorCaixa { get; set; } = new();
        public List<PorDiaDto> PorDia { get; set; } = new();
        public List<PorEventoDto> PorEvento { get; set; } = new();
    }

    public class PeriodoDto
    {
        public DateTime Inicio { get; set; }
        public DateTime Fim { get; set; }
    }

    public class TotaisDto
    {
        public decimal VendasKz { get; set; }
        public int TokensEmitidos { get; set; }
        public int VotosVendidos { get; set; }
        public int CaixasAtivos { get; set; }
    }

    public class PorCaixaDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = "";
        public decimal VendasKz { get; set; }
        public int Tokens { get; set; }
        public int Votos { get; set; }
    }

    public class PorDiaDto
    {
        public DateTime Data { get; set; }
        public decimal VendasKz { get; set; }
        public int Tokens { get; set; }
        public int Votos { get; set; }
    }

    public class PorEventoDto
    {
        public Guid EventId { get; set; }
        public string Name { get; set; } = "";
        public decimal VendasKz { get; set; }
        public int Tokens { get; set; }
        public int Votos { get; set; }
    }
}