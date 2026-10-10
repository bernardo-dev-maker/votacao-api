// ============================================================
// ActivityItemDto.cs
// ------------------------------------------------------------
// Representa UM item da timeline de "Atividade Recente"
// do dashboard admin.
//
// Cada linha da timeline tem:
//   - Tipo (token? voto? limite?)
//   - Ícone (emoji que o front renderiza)
//   - Descrição pronta pra exibir
//   - Valor em Kz (opcional — só tokens têm)
//   - Quando aconteceu
// ============================================================

namespace VotingSystem.Application.DTOs;

public class ActivityItemDto
{
    // ID único do item (ex: "TOKEN_15", "VOTE_42")
    // Serve pro front usar como key de lista
    public string Id { get; set; } = string.Empty;

    // Tipo do evento em formato fixo:
    //   "TOKEN_CREATED"   → caixa emitiu tokens
    //   "VOTE_CAST"       → voto registrado
    //   "LIMIT_CHANGED"   → limite alterado
    // O front pode usar isso pra colorir/aplicar lógica
    public string Type { get; set; } = string.Empty;

    // Emoji que o front renderiza direto (🎟️, 🗳️, 🎯)
    public string Icon { get; set; } = string.Empty;

    // Texto pronto pra exibir na timeline
    // Ex: "funcionario1 emitiu 100 tokens"
    public string Description { get; set; } = string.Empty;

    // Valor em Kz (opcional). null = não se aplica
    // Ex: 8000 (num token emitido)
    public decimal? Amount { get; set; }

    // Valor formatado pra exibir direto
    // Ex: "8.000 Kz"
    public string? AmountLabel { get; set; }

    // Data/hora de quando aconteceu
    public DateTime CreatedAt { get; set; }
}