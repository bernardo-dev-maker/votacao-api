// ============================================================
// HUB: Placar
// ------------------------------------------------------------
// Ponto de conexão em tempo real (SignalR) para os eleitores.
// Cada eleitor conecta-se e entra no grupo do evento ativo.
// Quando há um voto novo, o OutboxProcessor envia um sinal
// "PlacarAtualizado" para todos os eleitores desse evento.
//
// Endpoint: /hubs/placar
// ============================================================

using Microsoft.AspNetCore.SignalR;

namespace VotingSystem.Api.Hubs;

public class PlacarHub : Hub
{
    /// <summary>
    /// O eleitor chama este método ao entrar na tela do evento.
    /// Entra no grupo específico desse evento.
    /// </summary>
    public async Task EntrarNoEvento(string eventId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"evento_{eventId}");
    }

    /// <summary>
    /// O eleitor chama este método ao sair da tela (ou trocar de evento).
    /// Sai do grupo antigo.
    /// </summary>
    public async Task SairDoEvento(string eventId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"evento_{eventId}");
    }

    /// <summary>
    /// Chamado automaticamente quando o cliente se desconecta
    /// (fecha a aba, perde internet, etc.). O SignalR limpa
    /// os grupos sozinho, mas é bom ter o hook para logs futuros.
    /// </summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await base.OnDisconnectedAsync(exception);
    }
}