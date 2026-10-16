using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using Microsoft.Extensions.Configuration;


namespace VotingSystem.Infraestructure.Repositories;

public class VoteRepository : IVoteRepository
{
    //String de conexão com o banco de dados SQL Server
    private readonly string _connectionString;

    public VoteRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")

            ?? throw new InvalidOperationException(
                "A ConnectionString 'DefaultConnection' não foi configurada."
            );
    }

    //Executa a Store Procedure de registro atômico de voto no banco de dados
    public async Task<bool> RegisterVoteAsync(string tokenHash, Guid eventId, int gladiatorId, Guid voterId, Guid? urnId = null)
    {
        // Usando 'using' para garantir que a conexão com o banco seja fechada e descartada da memória automaticamente
        using IDbConnection db = new SqlConnection(_connectionString);

        // Prepara os parâmetros na mesma ordem e nome que a Stored Procedure sp_RegisterVote espera
        var parameters = new DynamicParameters();
        parameters.Add("@TokenHash", tokenHash);
        parameters.Add("@EventId", eventId);
        parameters.Add("@GladiatorId", gladiatorId);
        parameters.Add("@VoterId", voterId);
        parameters.Add("@UrnId", urnId);

        try
        {
            //Dispara a Stored Procedure no SQL Server de forma assíncrona
            await db.ExecuteAsync(
                "sp_RegisterVote",
                parameters,
                commandType: CommandType.StoredProcedure
            );

            //Se o banco alterou 1 ou mais linhas, o voto foi registrado com sucesso
            return true;
        }
        catch (SqlException ex) when (ex.Number == 5100 || ex.Message.Contains("TOKEN_INVALID_EXPIRED_OR_ALREADY_USED"))
        {
            // Token não passou nas validações da Stored Procedure
            return false;
        }
    }

    public async Task<IEnumerable<GladiatorResultDto>> GetPartialResultAsync(Guid eventId)
    {
        const string sql = @"
            SELECT 
                g.Id,
                g.EventId,
                g.Name,
                g.StageName,
                g.PhotoUrl,
                COALESCE(SUM(v.Quantity), 0) AS TotalVotes
            FROM Gladiators g
            LEFT JOIN VotingTokens v
                ON v.VotedGladiatorId = g.Id
                AND v.EventId = g.EventId
                And v.Status = 'USED'
            WHERE g.EventId = @EventId
            GROUP BY
                g.Id,
                g.EventId,
                g.Name,
                g.StageName,
                g.PhotoUrl
            ORDER BY TotalVotes DESC;";

        using var connection = new SqlConnection(_connectionString);

        return await connection.QueryAsync<GladiatorResultDto>(
                sql,
                new { EventId = eventId }
            );
    }    
}
