using System;
using System.Collections.Generic;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Repositories;

public class GladiatorRepository : IGladiatorRepository
{
    private const string ConnectionString = "Server=BERNARDO-BALANG;Database=LigaRompimento;Integrated Security=True;TrustServerCertificate=True;";
    public async Task<int> CreateAsync(CreateGladiatorDto dto)
    {
        const string sql = @"
            INSERT INTO Gladiators (EventId, Name, StageName, PhotoUrl)
            VALUES (@EventId, @Name, @StageName, @PhotoUrl);
            SELECT CAST(SCOPE_IDENTITY() as int);";

        using var connection = new SqlConnection(ConnectionString);
        return await connection.ExecuteScalarAsync<int>(sql, dto);

    }

    // Retorna todos os gladiadores cadastrados otimizando a leitura no banco
    public async Task<IEnumerable<GladiatorResultDto>> GetAllAsync()
    {
        // With (NOLOCK) evita bloqueios na tabela durante picos de escrita/votação
        const string sql = @"
            SELECT 
                Id, 
                EventId,
                Name,
                StageName,
                PhotoUrl
            FROM Gladiators WITH (NOLOCK);";

        // Gerenciamento eficiente de conexão: abre do pool e fecha ao finalizar
        using var connection = new SqlConnection(ConnectionString);

        // O Dapper mapeia automaticamente as colunas da query para o DTO
        return await connection.QueryAsync<GladiatorResultDto>(sql);

    }

    // ESSE MÉTODO RETORNA APENAS OS GLADIADORES DO EVENTO ATIVO (OTIMIZADO COM WITH (NOLOCK))
    public async Task<IEnumerable<GladiatorResultDto>> GetByEventIdAsync(Guid eventId)
    {
        // With (NOLOCK) evita bloqueios na tabela durante picos de escrita/votação
        const string sql = @"
            SELECT 
                Id, 
                EventId,
                Name,
                StageName,
                PhotoUrl
            FROM Gladiators WITH (NOLOCK)
            WHERE EventId = @EventId;"; // <-- Filtro essencial para não carregar o banco todo

        // Gerenciamento eficiente de conexão: abre do pool e fecha ao finalizar
        using var connection = new SqlConnection(ConnectionString);

        // Passamos o parâmetro anonymo { eventId } para o Dapper substituir com segurança
        return await connection.QueryAsync<GladiatorResultDto>(sql, new { eventId });

    }


    // Executa a atualização de forma assíncrona no SQL Server
    public async Task<bool> UpdateAsync(int id, UpdateGladiatorDto dto)
    {
        const string sql = @"
            UPDATE Gladiators
            SET Name = @Name,
                StageName = @StageName,
                PhotoUrl = @PhotoUrl
            WHERE Id = @Id;";

        using var connection = new SqlConnection(ConnectionString);

        // ExecuteAsync retorna o número de linhas afetadas no banco de dados
        int rowsAffected = await connection.ExecuteAsync(sql, new
        {
            Id = id,
            dto.Name,
            dto.StageName,
            dto.PhotoUrl
        });

        // Retorna true se encontrou o registro e alterou pelo menos uma linha
        return rowsAffected > 0;
    }
}
