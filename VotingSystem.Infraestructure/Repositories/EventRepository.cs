using System;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Dapper;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Repositories
{
    public class EventRepository : IEventRepository
    {
        // Armazena a string de conexão recuperada do appsettings.js
        private readonly string _connectionString;

        // Construtor que recebe a configuração da aplica via Injeção de Dependência
        public EventRepository(IConfiguration configuration)
        {
            // Lê a chave "DefaultConnection" definida no appsentting.json
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("A ConnectionString 'DefaultConnection' não foi configurada.");
        }

        // Cria um novo evento/batlha na tabela 'Eventos' e retorna o GUID gerado
        public async Task<Guid> CreateAsync(CreateEventDto dto)
        {
            // Instrução SQL com cláusula OUPUT INSERTED.Id para retornar o Guid gerado no DEFAULT NEWID() do banco
            const string sql = @"
                INSERT INTO Eventos (Name, Description, CreatedByUserId)
                OUTPUT INSERTED.Id
                VALUES (
                    @Name,
                    @Description,
                    @CreatedByUserId);";

            // Instancia a conexão com o SQL Server e garante o fechamento automático ao término do bloco 'using'
            using var connection = new SqlConnection(_connectionString);

            // O ExecuteScalarAsync dispara  a query no banco e retorna o valor retornado do OUTPUT INSERTED.Id
            var generatedId = await connection.ExecuteScalarAsync<Guid>(sql, new
            {
                dto.Name,
                dto.Description,
                dto.CreatedByUserId
            });

            // Retorna o Guid para o chamador da aplicação
            return generatedId;
        }

        // Retorna o evento que está ativo no momento ('ACTIVE') usando leitura otimizada
        public async Task<EventResultDto?> GetActiveEventAsync()
        {
            // Query SQL filtrando por Status = 'ACTIVE'
            // WITH (NOLOCK) garante leitura super rápida sem travar a tabela em picos de votação
            const string sql = @"
                SELECT
                    Id,
                    Name,
                    Description,
                    Status,
                    CreatedByUserId,
                    CreatedAt,
                    FinishedAt
                FROM Eventos WITH (NOLOCK)
                WHERE Status = 'ACTIVE';";

            // Gerenciamento de conexão com o SQL Server
            using var connection = new SqlConnection(_connectionString);

            // O QueryFirstOrDefaultAsync retorna o primeiro registro 'ACTIVE' encontrado ou null caso nenhum esteja ativo
            return await connection.QueryFirstOrDefaultAsync<EventResultDto>(sql);
        }

        // Atualiza o status de um evento e define a data de término caso seja finalizado
        public async Task<bool> UpdateStatusAsync(Guid eventId, string status)
        {
            // Se o novo Status for 'FINESHED', atualiazamos também a coluna FinishedAt com a data/hora  atual.
            // Caso contrário, mantemos o valor que está na coluna FinishedAt
            const string sql = @"
                UPDATE Eventos
                SET Status = @Status,
                    FinishedAt = CASE
                        WHEN @Status = 'FINISHED' THEN GETDATE()
                        ELSE FinishedAt 
                    END,
                    WinnerGladiatorId = CASE
                        WHEN @Status = 'FINISHED' THEN (
                            SELECT TOP 1 vt.VotedGladiatorId
                            FROM VotingTokens vt
                            WHERE vt.EventId = @EventId
                                AND vt.Status = 'USED'
                            GROUP BY vt.VotedGladiatorId
                            ORDER BY SUM(vt.Quantity) DESC
                        )
                        ELSE WinnerGladiatorId
                    END    
                WHERE Id = @EventId;";

            // Abre a conexão gerenciada com o SQL Server
            using var connection = new SqlConnection(_connectionString);

            // ExecuteAsync executa o UPDATE no banco e devolve a quantidade de linhas afetadas
            int rowAffected = await connection.ExecuteAsync(sql, new
            {
                EventId = eventId,
                Status = status
            });

            // Retorna true se encontrou o evento e atualizou pelo menos 1 linha no banco
            return rowAffected > 0;
        }



        // Retorna a lista de eventos encerrados com dados do vencedor
        public async Task<IEnumerable<FinishedEventDto>> GetFinishedEventsAsync()
        {
            const string sql = @"
                SELECT 
                    e.Id,
                    e.Name,
                    e.Description,
                    e.Status,
                    e.CreatedAt,
                    e.FinishedAt,
                    e.WinnerGladiatorId,
                    g.Name AS WinnerName,
                    g.StageName AS WinnerStageName,
                    g.PhotoUrl AS WinnerPhotoUrl,
                    ISNULL((
                        SELECT SUM(vt.Quantity) 
                        FROM VotingTokens vt 
                        WHERE vt.EventId = e.Id AND vt.Status = 'USED'
                    ), 0) AS TotalVotes,
                    ISNULL((
                        SELECT COUNT(*) 
                        FROM Gladiators gl 
                        WHERE gl.EventId = e.Id
                    ), 0) AS TotalGladiators
                FROM Eventos e WITH (NOLOCK)
                LEFT JOIN Gladiators g ON g.Id = e.WinnerGladiatorId
                WHERE e.Status = 'FINISHED'
                ORDER BY e.FinishedAt DESC;";

            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<FinishedEventDto>(sql);
        }




        // Lista todos os eventos, com filtro opcional por status
        public async Task<IEnumerable<EventListItemDto>> GetAllEventsAsync(string? status)
        {
            const string sql = @"
                SELECT 
                    e.Id,
                    e.Name,
                    e.Description,
                    e.Status,
                    e.CreatedAt,
                    e.FinishedAt,
                    ISNULL((
                        SELECT COUNT(*) 
                        FROM Gladiators gl 
                        WHERE gl.EventId = e.Id
                    ), 0) AS TotalGladiators,
                    ISNULL((
                        SELECT SUM(vt.Quantity) 
                        FROM VotingTokens vt 
                        WHERE vt.EventId = e.Id AND vt.Status = 'USED'
                    ), 0) AS TotalVotes,
                    g.StageName AS WinnerStageName
                FROM Eventos e WITH (NOLOCK)
                LEFT JOIN Gladiators g ON g.Id = e.WinnerGladiatorId
                WHERE (@Status IS NULL OR e.Status = @Status)
                ORDER BY e.CreatedAt DESC;";

            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<EventListItemDto>(sql, new { Status = status });
        }


    }
}
