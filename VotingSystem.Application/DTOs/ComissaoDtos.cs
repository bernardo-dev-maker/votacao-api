// ============================================================
// ComissaoDtos.cs
// ------------------------------------------------------------
// DTOs do novo modelo de comissão por CICLO ROLANTE.
//
// Ciclo = período entre "última data paga + 1" e "data de fechamento".
// Não existe mês civil. Cada ciclo é independente.
// ============================================================

namespace VotingSystem.Application.DTOs;

// ─── Acumulados gerais (KPIs do topo) ───
public class ComissaoAcumuladosDto
{
    // Bruto: tudo que o sistema já vendeu (histórico completo)
    public decimal TotalBruto { get; set; }

    // Total que ficou pra plataforma (pago + pendente atual)
    public decimal TotalPlataforma { get; set; }

    // Total que ficou pra liga (bruto - plataforma)
    public decimal TotalLiga { get; set; }

    // Só o que já foi efetivamente pago
    public decimal TotalPago { get; set; }

    // Só o que está no ciclo em curso (a receber)
    public decimal TotalPendente { get; set; }

    // Percentual aplicado agora
    public decimal PercentualAtual { get; set; }
}

// ─── Ciclo atual (card principal) ───
public class CicloAtualDto
{
    // Início do ciclo (= UltimaDataPaga + 1, ou hoje se nunca pagou)
    public DateTime DataInicio { get; set; }

    // Fim do ciclo (agora)
    public DateTime DataFim { get; set; }

    // Vendas acumuladas no ciclo
    public decimal TotalVendido { get; set; }
    public int TotalTokens { get; set; }
    public int TotalVotos { get; set; }

    // Percentual vigente e valor calculado
    public decimal PercentualAtual { get; set; }
    public decimal ValorComissao { get; set; }
}

// ─── Item do histórico de ciclos fechados ───
public class HistoricoCicloDto
{
    public int Id { get; set; }
    public DateTime DataInicio { get; set; }
    public DateTime DataFim { get; set; }
    public decimal TotalVendido { get; set; }
    public decimal Percentual { get; set; }
    public decimal ValorComissao { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? PaidAt { get; set; }
}

// ─── Request: fechar ciclo ───
public class FecharCicloRequestDto
{
    // Data de corte (último dia incluído no ciclo)
    // Se null → usa hoje
    public DateTime? DataCorte { get; set; }
}

// ─── Response: ciclo fechado ───
public class FecharCicloResponseDto
{
    public int Id { get; set; }
    public DateTime DataInicio { get; set; }
    public DateTime DataFim { get; set; }
    public decimal TotalVendido { get; set; }
    public decimal Percentual { get; set; }
    public decimal ValorComissao { get; set; }
    public DateTime PaidAt { get; set; }
}