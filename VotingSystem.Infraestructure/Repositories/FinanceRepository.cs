using System;
using System.Data;
using System.Numerics;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using System.Linq;   // ← pro .ToList()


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


        // Gera relatório financeiro agregado pra um período,
        // com filtros opcionais por caixa (userId) e evento (eventId).
        public async Task<FinanceReportDto> GetReportAsync(
            DateTime start,
            DateTime end,
            Guid? userId = null,
            Guid? eventId = null)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            // 4 queries em 1 só round-trip (Dapper QueryMultiple)
            // Filtros usam range direto (CreatedAt >= @Start AND < DATEADD) 
            // pra aproveitar índice — MUITO mais rápido que CAST.
            const string sql = @"
                -- ─────────────────────────────────────
                -- Q1: TOTAIS GERAIS
                -- ─────────────────────────────────────
                SELECT
                    ISNULL(SUM(vt.TotalPrice), 0) AS VendasKz,
                    COUNT(vt.Id) AS TokensEmitidos,
                    ISNULL(SUM(vt.Quantity), 0) AS VotosVendidos,
                    (SELECT COUNT(DISTINCT vt2.CreatedByUserId)
                     FROM VotingTokens vt2
                     WHERE vt2.CreatedAt >= @Start
                       AND vt2.CreatedAt < DATEADD(DAY, 1, @End)
                       AND (@EventId IS NULL OR vt2.EventId = @EventId)) AS CaixasAtivos
                FROM VotingTokens vt
                WHERE vt.CreatedAt >= @Start
                    AND vt.CreatedAt < DATEADD(DAY, 1, @End)
                    AND (@UserId IS NULL OR vt.CreatedByUserId = @UserId)
                    AND (@EventId IS NULL OR vt.EventId = @EventId);

                -- ─────────────────────────────────────
                -- Q2: POR CAIXA
                -- ─────────────────────────────────────
                SELECT
                    vt.CreatedByUserId AS UserId,
                    u.Name AS Name,
                    ISNULL(SUM(vt.TotalPrice), 0) AS VendasKz,
                    COUNT(vt.Id) AS Tokens,
                    ISNULL(SUM(vt.Quantity), 0) AS Votos
                FROM VotingTokens vt
                INNER JOIN Users u ON u.Id = vt.CreatedByUserId
                WHERE vt.CreatedAt >= @Start
                    AND vt.CreatedAt < DATEADD(DAY, 1, @End)
                    AND (@UserId IS NULL OR vt.CreatedByUserId = @UserId)
                    AND (@EventId IS NULL OR vt.EventId = @EventId)
                GROUP BY vt.CreatedByUserId, u.Name
                ORDER BY VendasKz DESC;

                -- ─────────────────────────────────────
                -- Q3: POR DIA
                -- ─────────────────────────────────────
                SELECT
                    CAST(vt.CreatedAt AS DATE) AS Data,
                    ISNULL(SUM(vt.TotalPrice), 0) AS VendasKz,
                    COUNT(vt.Id) AS Tokens,
                    ISNULL(SUM(vt.Quantity), 0) AS Votos
                FROM VotingTokens vt
                WHERE vt.CreatedAt >= @Start
                    AND vt.CreatedAt < DATEADD(DAY, 1, @End)
                    AND (@UserId IS NULL OR vt.CreatedByUserId = @UserId)
                    AND (@EventId IS NULL OR vt.EventId = @EventId)
                GROUP BY CAST(vt.CreatedAt AS DATE)
                ORDER BY Data DESC;

                -- ─────────────────────────────────────
                -- Q4: POR EVENTO
                -- ─────────────────────────────────────
                SELECT
                    vt.EventId AS EventId,
                    e.Name AS Name,
                    ISNULL(SUM(vt.TotalPrice), 0) AS VendasKz,
                    COUNT(vt.Id) AS Tokens,
                    ISNULL(SUM(vt.Quantity), 0) AS Votos
                FROM VotingTokens vt
                INNER JOIN Eventos e ON e.Id = vt.EventId
                WHERE vt.CreatedAt >= @Start
                    AND vt.CreatedAt < DATEADD(DAY, 1, @End)
                    AND (@UserId IS NULL OR vt.CreatedByUserId = @UserId)
                    AND (@EventId IS NULL OR vt.EventId = @EventId)
                GROUP BY vt.EventId, e.Name
                ORDER BY VendasKz DESC;
            ";

            // Executa as 4 queries de uma vez
            using var multi = await db.QueryMultipleAsync(sql, new
            {
                Start = start,
                End = end,
                UserId = userId,
                EventId = eventId
            });

            // Monta o objeto final
            var report = new FinanceReportDto
            {
                Periodo = new PeriodoDto { Inicio = start, Fim = end },
                Totais = await multi.ReadFirstAsync<TotaisDto>(),
                PorCaixa = (await multi.ReadAsync<PorCaixaDto>()).ToList(),
                PorDia = (await multi.ReadAsync<PorDiaDto>()).ToList(),
                PorEvento = (await multi.ReadAsync<PorEventoDto>()).ToList()
            };

            return report;
        }



        // Retorna o relatório de comissão de um mês, criando o snapshot
        // na primeira consulta (sob demanda) se ainda não existir.
        public async Task<CommissionReportDto> GetCommissionReportAsync(int ano, int mes)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            // 1. Buscar a % atual (último registro em CommissionSettings)
            var percentualAtual = await db.ExecuteScalarAsync<decimal?>(
                "SELECT TOP 1 Percentual FROM CommissionSettings ORDER BY Id DESC;")
                ?? 0m;

            // 2. Verificar se já existe snapshot do mês em Comissoes
            var snapshot = await db.QueryFirstOrDefaultAsync<CommissionHistoryItemDto>(@"
                SELECT Ano, Mes, TotalVendido, Percentual, ValorComissao, Status, PaidAt
                FROM Comissoes
                WHERE Ano = @Ano AND Mes = @Mes;",
                new { Ano = ano, Mes = mes });

            // 3. Se não existe, cria o snapshot com base nas vendas do mês
            if (snapshot == null)
            {
                // Range direto (usa índice em CreatedAt)
                var totalVendido = await db.ExecuteScalarAsync<decimal>(@"
                    SELECT ISNULL(SUM(TotalPrice), 0)
                    FROM VotingTokens
                    WHERE CreatedAt >= DATEFROMPARTS(@Ano, @Mes, 1)
                      AND CreatedAt < DATEADD(MONTH, 1, DATEFROMPARTS(@Ano, @Mes, 1));",
                    new { Ano = ano, Mes = mes });

                var valorComissao = Math.Round(totalVendido * percentualAtual / 100m, 2);

                await db.ExecuteAsync(@"
                    INSERT INTO Comissoes 
                        (Ano, Mes, Percentual, TotalVendido, ValorComissao, Status, CreatedAt)
                    VALUES 
                        (@Ano, @Mes, @Percentual, @TotalVendido, @ValorComissao, 'PENDING', GETDATE());",
                    new
                    {
                        Ano = ano,
                        Mes = mes,
                        Percentual = percentualAtual,
                        TotalVendido = totalVendido,
                        ValorComissao = valorComissao
                    });

                snapshot = new CommissionHistoryItemDto
                {
                    Ano = ano,
                    Mes = mes,
                    TotalVendido = totalVendido,
                    Percentual = percentualAtual,
                    ValorComissao = valorComissao,
                    Status = "PENDING",
                    PaidAt = null
                };
            }

            // 4. Buscar o histórico (últimos 12 meses registrados, mais recentes primeiro)
            var historico = (await db.QueryAsync<CommissionHistoryItemDto>(@"
                SELECT TOP 12 Ano, Mes, TotalVendido, Percentual, ValorComissao, Status, PaidAt
                FROM Comissoes
                ORDER BY Ano DESC, Mes DESC;")).ToList();

            // 5. Montar o DTO de resposta
            return new CommissionReportDto
            {
                Ano = ano,
                Mes = mes,
                PercentualAtual = snapshot.Percentual,
                TotalVendido = snapshot.TotalVendido,
                ValorComissao = snapshot.ValorComissao,
                Status = snapshot.Status,
                PaidAt = snapshot.PaidAt,
                Historico = historico
            };
        }



        // Atualiza a % da comissão, inserindo um novo registro 
        // em CommissionSettings (histórico preservado).
        public async Task<decimal> UpdateCommissionAsync(decimal newPercentual, Guid updatedByUserId)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            // INSERT (não UPDATE) — mantém o histórico de mudanças
            const string sql = @"
                INSERT INTO CommissionSettings (Percentual, UpdatedAt, UpdatedByUserId)
                VALUES (@Percentual, GETDATE(), @UpdatedByUserId);";

            await db.ExecuteAsync(sql, new
            {
                Percentual = newPercentual,
                UpdatedByUserId = updatedByUserId
            });

            // Retorna o valor gravado (pro controller confirmar)
            return newPercentual;
        }




        // Marca um mês como pago.
        // Só atualiza se: existir o registro E o status for 'PENDING'.
        // Retorna true se atualizou, false caso contrário.
        public async Task<bool> MarkCommissionPaidAsync(int ano, int mes)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            // O WHERE duplo é o pulo do gato:
            //   - WHERE Ano/Mes  → garante que é o mês certo
            //   - AND Status = 'PENDING' → só atualiza se não tiver sido pago
            // Se já tiver PAID, o UPDATE afeta 0 linhas → retorna false.
            const string sql = @"
                UPDATE Comissoes
                SET Status = 'PAID',
                    PaidAt = GETDATE()
                WHERE Ano = @Ano 
                  AND Mes = @Mes 
                  AND Status = 'PENDING';";

            int rowsAffected = await db.ExecuteAsync(sql, new { Ano = ano, Mes = mes });
            return rowsAffected > 0;
        }

    

    }
}
