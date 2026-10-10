// ============================================================
// ActivityRepository.cs
// ------------------------------------------------------------
// Timeline unificada de eventos recentes do sistema.
//
// Junta em uma lista só:
//   🎟️ Tokens emitidos   (VotingTokens)
//   🗳️ Votos registrados (Votes)
//   🎯 Limites alterados (CaixaLimites)
//
// Filtra só últimas 24h pra não varrer tabela toda.
// Ordena por data (mais recente primeiro).
// ============================================================

using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Repositories;

public class ActivityRepository : IActivityRepository
{
    private readonly string _connectionString;

    public ActivityRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "A ConnectionString 'DefaultConnection' não foi configurada.");
    }

    public async Task<IEnumerable<ActivityItemDto>> GetRecentAsync(int limit)
    {
        // ────────────────────────────────────────────────────
        // UNION ALL de 3 fontes de atividade.
        // Cada SELECT retorna as mesmas colunas, na mesma ordem:
        //   Id | Type | Icon | Description | Amount | AmountLabel | CreatedAt
        // ────────────────────────────────────────────────────
        const string sql = @"
            SELECT TOP (@Limit) *
            FROM (
                -- ─── 🎟️ Tokens emitidos ───
                -- Cada linha = uma emissão de tokens por um caixa
                SELECT
                    'TOKEN_' + CAST(vt.Id AS VARCHAR(50)) AS Id,
                    'TOKEN_CREATED' AS Type,
                    '🎟️' AS Icon,
                    u.Name + ' emitiu ' + CAST(vt.Quantity AS VARCHAR(10)) + ' tokens' AS Description,
                    vt.TotalPrice AS Amount,
                    FORMAT(vt.TotalPrice, 'N0') + ' Kz' AS AmountLabel,
                    vt.CreatedAt AS CreatedAt
                FROM VotingTokens vt WITH (NOLOCK)
                INNER JOIN Users u ON u.Id = vt.CreatedByUserId
                WHERE vt.CreatedAt >= DATEADD(HOUR, -24, GETDATE())

                UNION ALL

                -- ─── 🗳️ Votos registrados ───
                -- Cada linha = um voto individual numa urna
                SELECT
                    'VOTE_' + CAST(v.Id AS VARCHAR(50)) AS Id,
                    'VOTE_CAST' AS Type,
                    '🗳️' AS Icon,
                    'Voto para ' + g.StageName + ' (' + CAST(v.Quantity AS VARCHAR(10)) + ')' AS Description,
                    CAST(NULL AS DECIMAL(18, 2)) AS Amount,
                    CAST(NULL AS VARCHAR(50)) AS AmountLabel,
                    v.CreatedAt AS CreatedAt
                FROM Votes v WITH (NOLOCK)
                INNER JOIN Gladiators g ON g.Id = v.GladiatorId
                WHERE v.CreatedAt >= DATEADD(HOUR, -24, GETDATE())

                UNION ALL

                -- ─── 🎯 Limites alterados ───
                -- Cada linha = uma alteração de limite por um admin
                SELECT
                    'LIMIT_' + CAST(cl.Id AS VARCHAR(50)) AS Id,
                    'LIMIT_CHANGED' AS Type,
                    '🎯' AS Icon,
                    'Limite de ' + u.Name + ' alterado para ' + CAST(cl.MaxVotesAllowed AS VARCHAR(10)) AS Description,
                    CAST(NULL AS DECIMAL(18, 2)) AS Amount,
                    CAST(NULL AS VARCHAR(50)) AS AmountLabel,
                    cl.UpdatedAt AS CreatedAt
                FROM CaixaLimits cl WITH (NOLOCK)
                INNER JOIN Users u ON u.Id = cl.UserId
                WHERE cl.UpdatedAt >= DATEADD(HOUR, -24, GETDATE())
            ) AS Activity
            ORDER BY CreatedAt DESC;";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryAsync<ActivityItemDto>(sql, new { Limit = limit });
    }
}