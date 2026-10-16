using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using Microsoft.Extensions.Configuration;


namespace VotingSystem.Infraestructure.Repositories;

public class TokenRepository : ITokenRepository
{
    private readonly string _connectionString;

    public TokenRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")

            ?? throw new InvalidOperationException(
                "A ConnectionString 'DefaultConnection' não foi configurada."
            );
    }
    public async Task SaveTokenAsync(Guid id, Guid? eventId, string publicTokenHash, string publicTokenPlain, int quantity, decimal unitPriceAtEmission, decimal totalPrice, Guid createdByUserId)
    {
        using IDbConnection db = new SqlConnection(_connectionString);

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
        using IDbConnection db = new SqlConnection(_connectionString);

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


    // Busca tokens por: token, email, nome (caixa/eleitor), nome real do gladiador ou stage name
    // Retorna a cadeia de custódia completa pra auditoria
    public async Task<IEnumerable<TokenAuditItemDto>> SearchTokensAsync(string query)
    {
        using IDbConnection db = new SqlConnection(_connectionString);

        const string sql = @"
            SELECT TOP 50
                vt.Id,
                vt.PublicTokenPlain AS Token,
                vt.Status,
                vt.Quantity,
                vt.TotalPrice,
                vt.CreatedAt,
                vt.ExpiresAt,

                caixa.Name AS CreatedByName,
                caixa.Email AS CreatedByEmail,

                vt.UsedAt,
                eleitor.Name AS UsedByName,
                eleitor.Email AS UsedByEmail,

                vt.VotedGladiatorId AS VotedForId,
                gladiador.Name AS VotedForName,
                gladiador.StageName AS VotedForStageName
            FROM VotingTokens vt WITH (NOLOCK)
            LEFT JOIN Users caixa WITH (NOLOCK)
                ON caixa.Id = vt.CreatedByUserId
            LEFT JOIN Users eleitor WITH (NOLOCK)
                ON eleitor.Id = vt.UsedByVoterId
            LEFT JOIN Gladiators gladiador WITH (NOLOCK)
                ON gladiador.Id = vt.VotedGladiatorId
            WHERE 
                vt.PublicTokenPlain LIKE @Busca
                OR caixa.Email LIKE @Busca
                OR eleitor.Email LIKE @Busca
                OR caixa.Name LIKE @Busca
                OR eleitor.Name LIKE @Busca
                OR gladiador.Name LIKE @Busca
                OR gladiador.StageName LIKE @Busca
            ORDER BY vt.CreatedAt DESC;";

        return await db.QueryAsync<TokenAuditItemDto>(sql, new
        {
            Busca = $"%{query}%"
        });
    }
}