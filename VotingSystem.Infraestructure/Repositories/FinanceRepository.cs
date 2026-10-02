using System;
using System.Data;
using System.Numerics;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Repositories
{
    public class FinanceRepository : IFinanceRepository
    {
        private readonly string _connectionString;

        // Injetando IConfiguration para pegar a ConnectionString do appsettings.json (Boa Prática!)
        public FinanceRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? "Server=BERNARDO-BALANG;Database=LigaRompimento;Integrated Security=True;TrustServerCertificate=True;";
        }


        // Busca o último preço inserido na tabela PricingSettings
        public async Task<PricingResponse?> GetCurrentPricingAsync()
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            string query = @"
                SELECT TOP 1 UnitPricePerVote, UpdatedAt
                FROM PricingSettings
                ORDER BY Id DESC;";

            return await db.QueryFirstOrDefaultAsync<PricingResponse>(query);

        }


        //Insere uma nova linha sempre que o Admin muda o preço
        public async Task<bool> UpdatePricingAsync(decimal newPrice, Guid updatedByUserId)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            string query = @"
                INSERT INTO PricingSettings (UnitPricePerVote, UpdatedAt, UpdatedByUserId)
                VALUES (@UnitPricePerVote, GETDATE(), @UpdatedByUserId);";

            int rowsAffected = await db.ExecuteAsync(query, new { UnitPricePerVote = newPrice, UpdatedByUserId = updatedByUserId });
            return rowsAffected > 0;
        }

        // Método que ajuda a filtrar as vendas diárias do caixa
        public async Task<DailyFinanceSummaryDto> GetDailySummaryAsync(DateTime date, Guid? operatorUserId = null)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            // O filtro CAST(CreatedAt AS DATE) garante que buscamos APENAS as vendas da data informada,
            // isolando completamente o histórico de outros dias.
            string query = @"
                SELECT
                    @Date AS Date,
                    @OperatorUserId AS OperatorUserId,
                    COUNT(Id) AS TotalTokensIssued,
                    ISNULL(SUM(Quantity), 0) AS TotalVotesIssued,
                    ISNULL(SUM(TotalPrice), 0) AS TotalRevenue
                FROM VotingTokens
                WHERE CAST(CreatedAt AS DATE) = CAST(@Date AS DATE)
                    AND (@OperatorUserId IS NULL OR CreatedByUserId = @OperatorUserId);";

            var result = await db.QueryFirstOrDefaultAsync<DailyFinanceSummaryDto>(query, new
            {
                Date = date,
                operatorUserId = operatorUserId
            });

            return result ?? new DailyFinanceSummaryDto
            {
                Date = date,
                OperatorUserId = operatorUserId,
                TotalTokensIssued = 0,
                TotalVotesIssued = 0,
                TotalRevenue = 0
            };
        }
    }
}
