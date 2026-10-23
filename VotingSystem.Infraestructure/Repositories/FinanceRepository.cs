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
using System.Collections.Generic;

namespace VotingSystem.Infraestructure.Repositories
{
    public class FinanceRepository : IFinanceRepository
    {
        private readonly string _connectionString;

        // Injetando IConfiguration para pegar a ConnectionString do appsettings.json (Boa Prática!)
        public FinanceRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")

                ?? throw new InvalidOperationException(
                    "A ConnectionString 'DefaultConnection' não foi configurada."    
                );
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
        // Busca o resumo de um dia + comparação com ontem + distribuição por hora.
        // Retorna tudo em 1 round-trip (3 queries com Dapper QueryMultiple).

        public async Task<DailyFinanceSummaryDto> GetDailySummaryAsync(DateTime date, string timeZoneId, Guid? operatorUserId = null)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            // 🛡️ BLINDAGEM DO FUSO HORÁRIO: Garante que não quebra no Linux (Railway)
            TimeZoneInfo userTimeZone;
            try
            {
                userTimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (Exception)
            {
                try
                {
                    // Fallback inteligente caso o id venha customizado ou com pequenas variações
                    string mappedZone = timeZoneId.Contains("Luanda", StringComparison.OrdinalIgnoreCase) ? "Africa/Luanda" : "UTC";
                    userTimeZone = TimeZoneInfo.FindSystemTimeZoneById(mappedZone);
                }
                catch
                {
                    userTimeZone = TimeZoneInfo.Utc;
                }
            }

            // Converte a data local do utilizador para o range UTC exato no banco de dados
            DateTime localDateTime = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
            DateTimeOffset userLocalStart = new DateTimeOffset(localDateTime, userTimeZone.GetUtcOffset(localDateTime));

            var startOfDayUtc = userLocalStart.UtcDateTime;
            var endOfDayUtc = startOfDayUtc.AddDays(1);
            var ontemStartUtc = startOfDayUtc.AddDays(-1);

            const string sql = @"
            -- ──────────────────────────────────────────
            -- Q1: Resumo de HOJE
            -- ──────────────────────────────────────────
            SELECT
                @Date AS Date,
                @OperatorUserId AS OperatorUserId,
                COUNT(Id) AS TotalTokensIssued,
                ISNULL(SUM(Quantity), 0) AS TotalVotesIssued,
                ISNULL(SUM(TotalPrice), 0) AS TotalRevenue
            FROM VotingTokens
            WHERE CreatedAt >= @StartOfDayUtc AND CreatedAt < @EndOfDayUtc
                AND (@OperatorUserId IS NULL OR CreatedByUserId = @OperatorUserId);

            -- ──────────────────────────────────────────
            -- Q2: Resumo de ONTEM (pra calcular delta)
            -- ──────────────────────────────────────────
            SELECT
                COUNT(Id) AS TotalTokensIssued,
                ISNULL(SUM(Quantity), 0) AS TotalVotesIssued,
                ISNULL(SUM(TotalPrice), 0) AS TotalRevenue
            FROM VotingTokens
            WHERE CreatedAt >= @OntemStartUtc AND CreatedAt < @StartOfDayUtc
                AND (@OperatorUserId IS NULL OR CreatedByUserId = @OperatorUserId);

            -- ──────────────────────────────────────────
            -- Q3: Distribuição POR HORA de hoje
            -- ──────────────────────────────────────────
            SELECT
                DATEPART(HOUR, CreatedAt) AS Hour,
                COUNT(Id) AS TotalTokens,
                ISNULL(SUM(Quantity), 0) AS TotalVotes,
                ISNULL(SUM(TotalPrice), 0) AS TotalRevenue
            FROM VotingTokens
            WHERE CreatedAt >= @StartOfDayUtc AND CreatedAt < @EndOfDayUtc
                AND (@OperatorUserId IS NULL OR CreatedByUserId = @OperatorUserId)
            GROUP BY DATEPART(HOUR, CreatedAt)
            ORDER BY Hour;
        ";

            using var multi = await db.QueryMultipleAsync(sql, new
            {
                Date = date,
                StartOfDayUtc = startOfDayUtc,
                EndOfDayUtc = endOfDayUtc,
                OntemStartUtc = ontemStartUtc,
                OperatorUserId = operatorUserId
            });

            // ─── Lê Q1 (resumo de hoje) ───
            var hoje = await multi.ReadFirstOrDefaultAsync<DailyFinanceSummaryDto>()
                ?? new DailyFinanceSummaryDto
                {
                    Date = date,
                    OperatorUserId = operatorUserId,
                    TotalTokensIssued = 0,
                    TotalVotesIssued = 0,
                    TotalRevenue = 0
                };

            // ─── Lê Q2 (resumo de ontem) ───
            var ontemSummary = await multi.ReadFirstOrDefaultAsync<DailyComparisonDto>()
                ?? new DailyComparisonDto();

            // ─── Lê Q3 (por hora) ───
            var hourly = (await multi.ReadAsync<HourlyFinanceDto>()).ToList();

            // ─── Calcula os deltas ───
            ontemSummary.TokensDeltaPct = CalcularDelta(hoje.TotalTokensIssued, ontemSummary.TotalTokensIssued);
            ontemSummary.VotesDeltaPct = CalcularDelta(hoje.TotalVotesIssued, ontemSummary.TotalVotesIssued);
            ontemSummary.RevenueDeltaPct = CalcularDelta(hoje.TotalRevenue, ontemSummary.TotalRevenue);

            // ─── Anexa ao resultado final ───
            hoje.Comparison = ontemSummary;
            hoje.Hourly = hourly;

            return hoje;
        }


        // Helper: calcula % de variação entre dois valores
        // Retorna 100 se o anterior era 0 e o atual subiu
        // Retorna 0 se ambos são 0
        private static double CalcularDelta(decimal atual, decimal anterior)
        {
            if (anterior == 0)
                return atual > 0 ? 100 : 0;

            return Math.Round((double)((atual - anterior) / anterior * 100), 1);
        }

        // Overload pra int (o C# infere qual chamar pelo tipo)
        private static double CalcularDelta(int atual, int anterior)
            => CalcularDelta((decimal)atual, (decimal)anterior);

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
                DECLARE @UltimaDataPaga datetime2;
                DECLARE @PercentualAtual decimal(5,2);

                SELECT @UltimaDataPaga = MAX(UltimaDataPaga) FROM CommissionSettings;

                SELECT TOP 1 @PercentualAtual = ISNULL(PercentualCicloAtual, Percentual)
                FROM CommissionSettings ORDER BY Id DESC;

                INSERT INTO CommissionSettings (Percentual, UpdatedAt, UpdatedByUserId, UltimaDataPaga, PercentualCicloAtual)
                VALUES (@Percentual, GETDATE(), @UpdatedByUserId, @UltimaDataPaga, @PercentualAtual);";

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


        // ============================================================
        // NOVO MODELO: COMISSÃO POR CICLO ROLANTE
        // ============================================================
        // Ciclo = período entre "última data paga + 1" e "data de corte".
        // Não existe mês civil. Cada ciclo é independente.
        //
        // ⚠️ IMPORTANTE: não filtra por Status. Conta TODOS os tokens
        //    emitidos (mesma regra do GetDailySummaryAsync e GetReportAsync).
        //    Motivo: o dinheiro entra no momento da emissão, não do uso.
        // ============================================================

        // ─── ACUMULADOS GERAIS (KPIs do topo) ───
        public async Task<ComissaoAcumuladosDto> GetComissaoAcumuladosAsync()
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            // 1. Percentual atual
            var percentualAtual = await db.ExecuteScalarAsync<decimal?>(
                "SELECT TOP 1 ISNULL(PercentualCicloAtual, Percentual) FROM CommissionSettings ORDER BY Id DESC;")
                ?? 0m;

            // 2. Bruto (tudo que já foi vendido)
            var totalBruto = await db.ExecuteScalarAsync<decimal>(@"
                SELECT ISNULL(SUM(TotalPrice), 0)
                FROM VotingTokens WITH (NOLOCK);");

            // 3. Total já pago (ciclos fechados com PAID)
            var totalPago = await db.ExecuteScalarAsync<decimal>(@"
                SELECT ISNULL(SUM(ValorComissao), 0)
                FROM Comissoes WITH (NOLOCK)
                WHERE Status = 'PAID' AND DataInicio IS NOT NULL;");

            // 4. Ciclo atual (pendente)
            var cicloAtual = await GetCicloAtualAsync();
            var totalPendente = cicloAtual.ValorComissao;

            // 5. Total plataforma = pago + pendente
            var totalPlataforma = totalPago + totalPendente;

            // 6. Total liga = bruto - plataforma
            var totalLiga = totalBruto - totalPlataforma;

            return new ComissaoAcumuladosDto
            {
                TotalBruto = totalBruto,
                TotalPlataforma = totalPlataforma,
                TotalLiga = totalLiga,
                TotalPago = totalPago,
                TotalPendente = totalPendente,
                PercentualAtual = percentualAtual
            };
        }

        // ─── CICLO ATUAL ───
        public async Task<CicloAtualDto> GetCicloAtualAsync()
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            var ultimaDataPaga = await db.ExecuteScalarAsync<DateTime?>(
                "SELECT MAX(UltimaDataPaga) FROM CommissionSettings;");

            // Se nunca pagou → hoje. Senão → dia seguinte ao último corte.
            var dataHojeLocal = DateTime.UtcNow.AddHours(1);
            // Se existe UltimaDataPaga, o ciclo começa no dia seguinte a ela.
            // Se não existe, começa hoje.
            var dataInicio = ultimaDataPaga.HasValue
                ? ultimaDataPaga.Value.Date.AddDays(1)
                : dataHojeLocal;

            var percentualAtual = await db.ExecuteScalarAsync<decimal?>(@"
                 SELECT TOP 1 ISNULL(PercentualCicloAtual, Percentual)
                 FROM CommissionSettings
                 ORDER BY Id DESC;") ?? 0m;

            var resumo = await db.QueryFirstAsync<dynamic>(@"
                SELECT
                    ISNULL(SUM(TotalPrice), 0) AS TotalVendido,
                    COUNT(Id) AS TotalTokens,
                    ISNULL(SUM(Quantity), 0) AS TotalVotos
                FROM VotingTokens WITH (NOLOCK)
                WHERE CreatedAt >= @DataInicio;",
                new { DataInicio = dataInicio });

            decimal totalVendido = (decimal)resumo.TotalVendido;
            int totalTokens = (int)resumo.TotalTokens;
            int totalVotos = (int)resumo.TotalVotos;
            var valorComissao = Math.Round(totalVendido * percentualAtual / 100m, 2);

            return new CicloAtualDto
            {
                DataInicio = dataInicio,
                DataFim = dataHojeLocal,
                TotalVendido = totalVendido,
                TotalTokens = totalTokens,
                TotalVotos = totalVotos,
                PercentualAtual = percentualAtual,
                ValorComissao = valorComissao
            };
        }

        // ─── SIMULAÇÃO (não altera nada) ───
        public async Task<CicloAtualDto> GetCicloAteAsync(DateTime ate)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            var ultimaDataPaga = await db.ExecuteScalarAsync<DateTime?>(
                "SELECT TOP 1 UltimaDataPaga FROM CommissionSettings ORDER BY Id DESC;");

            // Garante a data civil correta ignorando o desfasamento UTC do servidor
            var dataHojeLocal = DateTime.UtcNow.AddHours(1);
            var dataInicio = ultimaDataPaga?.Date.AddDays(1) ?? dataHojeLocal.Date;

            var percentualAtual = await db.ExecuteScalarAsync<decimal?>(
                "SELECT TOP 1 Percentual FROM CommissionSettings ORDER BY Id DESC;")
                ?? 0m;

            // Pega até o fim do dia escolhido
            var ateFinal = ate.Date.AddDays(1);

            var resumo = await db.QueryFirstAsync<dynamic>(@"
                SELECT
                    ISNULL(SUM(TotalPrice), 0) AS TotalVendido,
                    COUNT(Id) AS TotalTokens,
                    ISNULL(SUM(Quantity), 0) AS TotalVotos
                FROM VotingTokens WITH (NOLOCK)
                WHERE CreatedAt >= @DataInicio
                  AND CreatedAt < @DataFim;",
                new { DataInicio = dataInicio, DataFim = ateFinal });

            decimal totalVendido = (decimal)resumo.TotalVendido;
            int totalTokens = (int)resumo.TotalTokens;
            int totalVotos = (int)resumo.TotalVotos;
            var valorComissao = Math.Round(totalVendido * percentualAtual / 100m, 2);

            return new CicloAtualDto
            {
                DataInicio = dataInicio,
                DataFim = ate.Date,
                TotalVendido = totalVendido,
                TotalTokens = totalTokens,
                TotalVotos = totalVotos,
                PercentualAtual = percentualAtual,
                ValorComissao = valorComissao
            };
        }

        // ─── HISTÓRICO DE CICLOS FECHADOS ───
        public async Task<IEnumerable<HistoricoCicloDto>> GetHistoricoCiclosAsync(int limit = 12)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            const string sql = @"
                SELECT TOP (@Limit)
                    Id,
                    DataInicio,
                    DataFim,
                    TotalVendido,
                    Percentual,
                    ValorComissao,
                    Status,
                    PaidAt
                FROM Comissoes WITH (NOLOCK)
                WHERE DataInicio IS NOT NULL
                ORDER BY DataFim DESC;";

            return await db.QueryAsync<HistoricoCicloDto>(sql, new { Limit = limit });
        }

        // ─── FECHAR CICLO (marca como pago + inicia novo) ───
        public async Task<FecharCicloResponseDto> FecharCicloAsync(DateTime dataCorte, Guid userId)
        {
            using IDbConnection db = new SqlConnection(_connectionString);

            var dataCorteDate = dataCorte.Date;
            var dataFimDia = dataCorteDate.AddDays(1);

            // ── 1. Última data paga (MAX ignora NULLs) ──
            var ultimaDataPaga = await db.ExecuteScalarAsync<DateTime?>(
                "SELECT MAX(UltimaDataPaga) FROM CommissionSettings;");

            var dataHojeLocal = DateTime.UtcNow.AddHours(1);
            var dataInicio = ultimaDataPaga?.Date.AddDays(1) ?? dataHojeLocal.Date;

            if (dataInicio > dataCorteDate)
            {
                throw new InvalidOperationException(
                    "A data de corte é anterior ao início do ciclo atual.");
            }

            // ── 2. Percentual VIGENTE no ciclo ──
            var percentualCiclo = await db.ExecuteScalarAsync<decimal?>(@"
                SELECT TOP 1 ISNULL(PercentualCicloAtual, Percentual)
                FROM CommissionSettings
                ORDER BY Id DESC;") ?? 0m;

            // ── 3. Percentual CONFIGURADO (que vai valer no próximo ciclo) ──
            var percentualConfigurado = await db.ExecuteScalarAsync<decimal?>(@"
                SELECT TOP 1 Percentual
                FROM CommissionSettings
                ORDER BY Id DESC;") ?? 0m;

            // ── 4. Total vendido no ciclo ──
            var totalVendido = await db.ExecuteScalarAsync<decimal>(@"
                SELECT ISNULL(SUM(TotalPrice), 0)
                FROM VotingTokens WITH (NOLOCK)
                WHERE CreatedAt >= @DataInicio
                AND CreatedAt < @DataFim;",
                new { DataInicio = dataInicio, DataFim = dataFimDia });

            // ── 5. Comissão calculada com a % VIGENTE ──
            var valorComissao = Math.Round(totalVendido * percentualCiclo / 100m, 2);

            // ╔══════════════════════════════════════════════════════════╗
            // ║  NOVO — VALIDAÇÕES (Risco 1 + Risco 3)                    ║
            // ║  Vai EXATAMENTE AQUI — antes do INSERT                    ║
            // ╚══════════════════════════════════════════════════════════╝

            // Validação: já existe ciclo com esse mesmo período? (evita clique duplo)
            var jaExiste = await db.ExecuteScalarAsync<int>(@"
                 SELECT COUNT(*) FROM Comissoes
                 WHERE DataInicio = @DataInicio AND DataFim = @DataFim;",
                new { DataInicio = dataInicio, DataFim = dataCorteDate });

            if (jaExiste > 0)
            {
                throw new InvalidOperationException(
                    "Esse ciclo já foi fechado. Atualize a página e tente novamente.");
            }

            // Validação: ciclo vazio? (evita poluir histórico)
            if (totalVendido == 0)
            {
                throw new InvalidOperationException(
                    "Não há vendas no ciclo atual. Aguarde novas vendas antes de fechar.");
            }

            // ╔══════════════════════════════════════════════════════════╗
            // ║  FIM DAS VALIDAÇÕES                                       ║
            // ╚══════════════════════════════════════════════════════════╝

            // ── 6. Insere em Comissoes (histórico) ──
            var insertSql = @"
                INSERT INTO Comissoes 
                     (DataInicio, DataFim, Percentual, TotalVendido, ValorComissao, Status, PaidAt, CreatedAt)
                OUTPUT INSERTED.Id
                VALUES 
                     (@DataInicio, @DataFim, @Percentual, @TotalVendido, @ValorComissao, 'PAID', GETDATE(), GETDATE());";

            var novoId = await db.ExecuteScalarAsync<int>(insertSql, new
            {
                DataInicio = dataInicio,
                DataFim = dataCorteDate,
                Percentual = percentualCiclo,
                TotalVendido = totalVendido,
                ValorComissao = valorComissao
            });

            // ── 7. Atualiza estado: nova data paga + ATIVA a % configurada ──
            await db.ExecuteAsync(@"
                UPDATE CommissionSettings
                SET UltimaDataPaga = @DataCorte,
                PercentualCicloAtual = @PercentualConfigurado
                 WHERE Id = (SELECT TOP 1 Id FROM CommissionSettings ORDER BY Id DESC);",
                new
                {
                    DataCorte = dataCorteDate,
                    PercentualConfigurado = percentualConfigurado
                });

            // ── 8. Retorna ──
            return new FecharCicloResponseDto
            {
                Id = novoId,
                DataInicio = dataInicio,
                DataFim = dataCorteDate,
                TotalVendido = totalVendido,
                Percentual = percentualCiclo,
                ValorComissao = valorComissao,
                PaidAt = dataHojeLocal
            };
        }


    }
}
