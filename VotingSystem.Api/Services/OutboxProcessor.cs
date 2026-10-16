// ============================================================
// BACKGROUND SERVICE: Outbox Processor
// ------------------------------------------------------------
// Lê continuamente a tabela OutboxMessages à procura de votos
// novos (ProcessedAt = NULL). Quando encontra, avisa o
// PlacarHub para notificar os eleitores conectados.
//
// Também marca as linhas como processadas para não repetir.
//
// Roda em background enquanto o backend estiver ligado.
// ============================================================

using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using VotingSystem.Api.Hubs;

namespace VotingSystem.Api.Services;

public class OutboxProcessor : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly IHubContext<PlacarHub> _hubContext;
    private readonly ILogger<OutboxProcessor> _logger;
    private readonly TimeSpan _intervalo = TimeSpan.FromSeconds(2);

    public OutboxProcessor(
        IConfiguration configuration,
        IHubContext<PlacarHub> hubContext,
        ILogger<OutboxProcessor> logger)
    {
        _configuration = configuration;
        _hubContext = hubContext;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxProcessor iniciado. Intervalo: {Segundos}s", _intervalo.TotalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessarMensagensAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao processar OutboxMessages");
            }

            await Task.Delay(_intervalo, stoppingToken);
        }

        _logger.LogInformation("OutboxProcessor parado.");
    }

    private async Task ProcessarMensagensAsync(CancellationToken cancellationToken)
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrEmpty(connectionString))
            return;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        // ── 1. Buscar mensagens não processadas ──
        var selectSql = @"
            SELECT TOP 100
                Id,
                EventId,
                GladiatorId,
                TotalVotes
            FROM OutboxMessages WITH (UPDLOCK, ROWLOCK)
            WHERE ProcessedAt IS NULL
            ORDER BY CreatedAt ASC;";

        var mensagens = new List<(Guid Id, Guid EventId, int GladiatorId, int TotalVotes)>();

        await using (var cmd = new SqlCommand(selectSql, connection))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                mensagens.Add((
                    reader.GetGuid(0),
                    reader.GetGuid(1),
                    reader.GetInt32(2),
                    reader.GetInt32(3)
                ));
            }
        }

        if (mensagens.Count == 0)
            return;

        // ── 2. Notificar cada evento afetado ──
        // (agrupa por EventId para fazer 1 broadcast por evento)
        var eventosAfetados = mensagens
            .Select(m => m.EventId)
            .Distinct();

        foreach (var eventId in eventosAfetados)
        {
            await _hubContext.Clients
                .Group($"evento_{eventId}")
                .SendAsync("PlacarAtualizado", new
                {
                    eventId = eventId,
                    timestamp = DateTime.UtcNow
                }, cancellationToken);

            _logger.LogInformation(
                "Broadcast PlacarAtualizado enviado para evento {EventId}",
                eventId);
        }

        // ── 3. Marcar como processadas ──
        var ids = mensagens.Select(m => m.Id).ToList();

        var updateSql = @"
            UPDATE OutboxMessages
            SET ProcessedAt = GETDATE()
            WHERE Id IN @Ids;";

        await using (var cmd = new SqlCommand(updateSql, connection))
        {
            // SQL Server não aceita lista em parâmetro — usamos uma tabela temporária
            var parametros = string.Join(",", ids.Select((_, i) => $"@id{i}"));
            cmd.CommandText = $@"
                UPDATE OutboxMessages
                SET ProcessedAt = GETDATE()
                WHERE Id IN ({parametros});";

            for (int i = 0; i < ids.Count; i++)
            {
                cmd.Parameters.AddWithValue($"@id{i}", ids[i]);
            }

            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        _logger.LogInformation(
            "OutboxProcessor: {Count} mensagens processadas",
            mensagens.Count);
    }
}