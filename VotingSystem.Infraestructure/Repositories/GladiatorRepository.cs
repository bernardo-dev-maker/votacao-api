using System;
using System.Collections.Generic;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using Microsoft.Extensions.Configuration;


namespace VotingSystem.Infraestructure.Repositories;

public class GladiatorRepository : IGladiatorRepository
{
    private readonly string _connectionString;

    public GladiatorRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")

            ?? throw new InvalidOperationException(
                "A ConnectionString 'DefaultConnection' não foi configurada."
            );
    }
    public async Task<int> CreateAsync(CreateGladiatorDto dto)
    {
        const string sql = @"
            INSERT INTO Gladiators (EventId, Name, StageName, PhotoUrl)
            VALUES (@EventId, @Name, @StageName, @PhotoUrl);
            SELECT CAST(SCOPE_IDENTITY() as int);";

        using var connection = new SqlConnection(_connectionString);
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
        using var connection = new SqlConnection(_connectionString);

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
        using var connection = new SqlConnection(_connectionString);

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

        using var connection = new SqlConnection(_connectionString);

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



    // Deleta um gladiador apenas se o evento dele estiver em DRAFT (rascunho)
    public async Task<DeleteGladiatorResult> DeleteAsync(int id)
    {
        // ─── Passo 1: descobre o status do evento dono do gladiador ───
        // Usamos INNER JOIN pra saber o Status do evento numa única query.
        const string checkSql = @"
        SELECT E.Status
        FROM Gladiators G WITH (NOLOCK)
        INNER JOIN Eventos E ON E.Id = G.EventId
        WHERE G.Id = @Id;";

        // ─── Passo 2: SQL de deleção ───
        const string deleteSql = "DELETE FROM Gladiators WHERE Id = @Id;";

        using var connection = new SqlConnection(_connectionString);

        // QueryFirstOrDefaultAsync<int?> retorna null se nenhum registro bater
        var status = await connection.QueryFirstOrDefaultAsync<string?>(checkSql, new { Id = id });

        // Gladiador não existe → 404
        if (status is null)
            return DeleteGladiatorResult.NotFound;

        // Evento não está em DRAFT → 400 (lista congelada após ativar)
        // ⚠️ AJUSTE AQUI se o valor de DRAFT no teu banco for diferente de 1
        if (status != "DRAFT")
            return DeleteGladiatorResult.EventNotDraft;

        // Evento é DRAFT → pode deletar
        await connection.ExecuteAsync(deleteSql, new { Id = id });
        return DeleteGladiatorResult.Success;
    }


}
