using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Repositories;

public class TokenRepository : ITokenRepository
{
    private const string ConnectionString = "Server=BERNARDO-BALANG;Database=LigaRompimento;Integrated Security=True;TrustServerCertificate=True;";

    public async Task SaveTokenAsync(Guid id, Guid? eventId, string publicTokenHash, string publicTokenPlain, int quantity, decimal unitPriceAtEmission, decimal totalPrice, Guid createdByUserId)
    {
        using IDbConnection db = new SqlConnection(ConnectionString);

        const string sql = @"
            INSERT INTO VotingTokens (
                Id, 
                EventId,
                PublicTokenHash,
                PublicTokenPlain,
                Quantity,
                UnitPriceAtEmission,
                TotalPrice,
                Status,
                CreatedByUserId,
                CreatedAt,
                ExpiresAt
            ) VALUES (
                @Id,
                @EventId,
                @PublicTokenHash, 
                @PublicTokenPlain, 
                @Quantity,
                @UnitPriceAtEmission,
                @TotalPrice,
                'AVAILABLE',
                @CreatedByUserId,   
                GETDATE(),
                DATEADD(DAY, 14, GETDATE())
            );";
        await db.ExecuteAsync(sql, new
        {
            Id = id,
            EventId = eventId,
            PublicTokenHash = publicTokenHash,
            PublicTokenPlain = publicTokenPlain,
            Quantity = quantity,
            UnitPriceAtEmission = unitPriceAtEmission,
            TotalPrice = totalPrice,
            CreatedByUserId = createdByUserId
        });
    }

    public async Task<IEnumerable<TokenListItem>> GetTokensTodayAsync(Guid createdByUserId)
    {
        using IDbConnection db = new SqlConnection(ConnectionString);

        const string sql = @"
            SELECT 
                Id,
                PublicTokenPlain AS Token,
                Quantity,
                TotalPrice,
                Status,
                CreatedAt
            FROM VotingTokens
            WHERE CreatedByUserId = @CreatedByUserId
              AND CAST(CreatedAt AS DATE) = CAST(GETDATE() AS DATE)
            ORDER BY CreatedAt DESC;";

        return await db.QueryAsync<TokenListItem>(sql, new
        {
            createdByUserId = createdByUserId
        });
    }
}
