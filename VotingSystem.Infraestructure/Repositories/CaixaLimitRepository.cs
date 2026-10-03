using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Claims;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using VotingSystem.Application.DTOs;
namespace VotingSystem.Infraestructure.Repositories;

public class CaixaLimitRepository
{
    private readonly string _connectionString;

    // O construtor que recebe a  string de conexão configurada na aplicação
    public CaixaLimitRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    // 1. Linha que define ou atualiza o limite do caixa usando MERGE (UPsert)
    public async Task UpsertLimitAsync(Guid userId, DateTime limitDate, int maxVotesAllowed,Guid adminUserId)
    {
        using IDbConnection db = new SqlConnection(_connectionString);

        string sql = @"
            MERGE INTO CaixaLimits WITH (HOLDLOCK) AS Target
            USING (SELECT @UserId AS UserId, CAST(@LimitDate AS DATE) AS LimitDate) AS Source
            ON (Target.UserId = Source.UserId AND CAST(Target.LimitDate AS DATE) = Source.LimitDate)
            WHEN MATCHED THEN
                UPDATE SET
                    MaxVotesAllowed = Target.MaxVotesAllowed + @MaxVotesAllowed,
                    CreatedByAdminId = @AdminUserId,
                    UpdatedAt = GETUTCDATE()
            WHEN NOT MATCHED THEN
                INSERT (UserId, LimitDate, MaxVotesAllowed, CreatedByAdminId)
                VALUES (@UserId, CAST(@LimitDate AS DATE), @MaxVotesAllowed, @AdminUserId);";
        using var connection = new SqlConnection(_connectionString);
        await connection.ExecuteAsync(sql, new
        {
            UserId = userId,
            limitDate = limitDate.Date,
            MaxVotesAllowed = maxVotesAllowed,
            AdminUserId = adminUserId
        });
    }

    // 2. Consulta o limite estipulado para o caixa no dia
    public async Task<int?> GetMaxVotesAllowedAsync(Guid userId, DateTime limitDate)
    {
        using IDbConnection db = new SqlConnection(_connectionString);

        string sql = @"
            SELECT MaxVotesAllowed
            FROM CaixaLimits
            WHERE UserId = @UserId AND LimitDate = @LimitDate;";
        return await db.QueryFirstOrDefaultAsync<int?> (sql, new
        {
            UserId = userId,
            limitDate = limitDate.Date
        });
    } 
    
    // 3. Soma o totalde Votos (Quantity) que o caixa já gerou hoje
    public async Task<int> GetTotalVotesGeneratedTodayAsync(Guid userId, DateTime limitDate)
    {
        using IDbConnection db = new SqlConnection(_connectionString);

        string sql = @"
            SELECT ISNULL(SUM(Quantity), 0)
            FROM VotingTokens
            WHERE CreatedByUserId = @UserId
                AND CAST(CreatedAt AS DATE) = CAST(@LimitDate AS DATE);";

        using var connection = new SqlConnection(_connectionString);
        return await connection.ExecuteScalarAsync<int>(sql, new
        {
            UserId = userId,
            LimitDate = limitDate
        });
    }



    // Lista os limites de todos os caixas ativos para um dia específico
    public async Task<IEnumerable<CaixaLimitListItemDto>> GetAllLimitsAsync(DateTime date)
    {
        const string sql = @"
            SELECT
                u.Id AS UserId,
                u.Name,
                u.Email,
                ISNULL(cl.MaxVotesAllowed, 0) AS LimiteHoje,
                ISNULL(vt.TotalEmitido, 0) AS EmitidosHoje,
                CASE
                    WHEN ISNULL(cl.MaxVotesAllowed, 0) - ISNULL(vt.TotalEmitido, 0) < 0 THEN 0
                    ELSE ISNULL(cl.MaxVotesAllowed, 0) - ISNULL(vt.TotalEmitido, 0)
                END AS SaldoDisponivel
            FROM Users u WITH (NOLOCK)
            LEFT JOIN CaixaLimits cl WITH (NOLOCK)
                ON cl.UserId = u.Id 
                AND CAST(cl.LimitDate AS DATE) = CAST(@Date AS DATE)
            LEFT JOIN (
                SELECT 
                    CreatedByUserId,
                    SUM(Quantity) AS TotalEmitido
                FROM VotingTokens WITH (NOLOCK)
                WHERE CAST(CreatedAt AS DATE) = CAST(@Date AS DATE)
                GROUP BY CreatedByUserId
            ) vt ON vt.CreatedByUserId = u.Id
            WHERE u.Role = 'Caixa' AND u.IsActive = 1
            ORDER BY u.Name;";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryAsync<CaixaLimitListItemDto>(sql, new { Date = date.Date });
    }
}

