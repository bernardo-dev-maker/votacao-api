using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class FinanceController : ControllerBase
    {
        private readonly IFinanceRepository _financeRepository;

        // Injeção de Dependência via construtor
        public FinanceController(IFinanceRepository financeRepository)
        {
            _financeRepository = financeRepository;
        }

        /// <summary>
        /// Obtém o preço unitário atual do voto (Usado pela calculadora do Caixa e pelo Admin)
        /// </summary>
        [HttpGet("pricing")]
        public async Task<IActionResult> GetPricing()
        {
            var pricing = await _financeRepository.GetCurrentPricingAsync();
            if (pricing == null)
            {
                return NotFound(new { message = "Configuração de preço não encontrada." });
            }

            return Ok(pricing);
        }


        /// <summary>
        /// Permite ao Administrador definir um novo valor unitário para o voto
        /// </summary>
        [HttpPut("pricing")]
        [Authorize(Roles = "Admin, Plataforma")]
        public async Task<IActionResult> UpdatePricing([FromBody] UpdatePricingRequest request, [FromQuery] Guid adminUser)
        {
            if (request.UnitPricePerVote <= 0)
            {
                return BadRequest(new { message = "O valor do voto deve ser maior que zero." });
            }

            bool success = await _financeRepository.UpdatePricingAsync(request.UnitPricePerVote, adminUser);
            if (!success)
            {
                return StatusCode(500, new { message = "Erro ao atualizar o preço do voto. " });
            }

            return Ok(new { message = "Preço unitário do voto atualizado com sucesso!" });
        }


        /// Obtém o resumo financeiro de vendas de um dia específico (Fechamento de Caixa)
        /// 
        /// Data no formato YYYY-MM-DD. Se for nula, assume o dia atual.
        /// Opcional: ID do operador para filtrar apenas as vendas dele.
       
        [HttpGet("daily-summary")]
        public async Task<IActionResult> GetDailySummary([FromQuery] DateTime? date, [FromQuery] Guid? operatorUserId )
        {
            // Se não enviar data, pega o dia de hoje (em UTC)
            DateTime filterDate = date ?? DateTime.Now.Date;

            // Buasca o relatório filtrado no banco de dados
            var summary = await _financeRepository.GetDailySummaryAsync(filterDate, operatorUserId);

            // Se por alguma regra de negócio o resumo vier nulo
            if (summary == null)
            {
                return NotFound("Nenhum registro encontrado para esta data."); // Retorn 404
            }

            return Ok(summary); // Retorn 200 OK com o JSON
        }


        /// Relatório financeiro agregado por período.
        /// Aceita filtros combináveis:
        ///   - period=day|week|month|year  (atalho)
        ///   - date=YYYY-MM-DD              (dia específico)
        ///   - start=YYYY-MM-DD&end=YYYY-MM-DD  (range custom)
        ///   - userId=guid                  (só 1 caixa)
        ///   - eventId=guid                 (só 1 evento)
        /// Se nenhum período vier, assume o mês atual.
      
        [HttpGet("report")]
        [Authorize(Roles = "Admin, Plataforma")]
        public async Task<IActionResult> GetReport(
            [FromQuery] string? period,
            [FromQuery] DateTime? date,
            [FromQuery] DateTime? start,
            [FromQuery] DateTime? end,
            [FromQuery] Guid? userId,
            [FromQuery] Guid? eventId)
        {
            DateTime rangeStart;
            DateTime rangeEnd;

            // Prioridade 1: data específica
            if (date.HasValue)
            {
                rangeStart = date.Value.Date;
                rangeEnd = date.Value.Date;
            }
            // Prioridade 2: range custom (start + end)
            else if (start.HasValue && end.HasValue)
            {
                rangeStart = start.Value.Date;
                rangeEnd = end.Value.Date;
            }
            // Prioridade 3: atalho por period
            else if (!string.IsNullOrWhiteSpace(period))
            {
                var hoje = DateTime.Now.Date;
                switch (period.ToLower())
                {
                    case "day":
                        rangeStart = hoje;
                        rangeEnd = hoje;
                        break;
                    case "week":
                        // Semana: segunda a domingo
                        int diffParaSegunda = ((int)hoje.DayOfWeek + 6) % 7;
                        rangeStart = hoje.AddDays(-diffParaSegunda);
                        rangeEnd = rangeStart.AddDays(6);
                        break;
                    case "year":
                        rangeStart = new DateTime(hoje.Year, 1, 1);
                        rangeEnd = new DateTime(hoje.Year, 12, 31);
                        break;
                    case "month":
                    default:
                        // Padrão: mês atual
                        rangeStart = new DateTime(hoje.Year, hoje.Month, 1);
                        rangeEnd = rangeStart.AddMonths(1).AddDays(-1);
                        break;
                }
            }
            // Prioridade 4: sem nada → mês atual
            else
            {
                var hoje = DateTime.Now.Date;
                rangeStart = new DateTime(hoje.Year, hoje.Month, 1);
                rangeEnd = rangeStart.AddMonths(1).AddDays(-1);
            }

            // Validação: start não pode ser depois de end
            if (rangeStart > rangeEnd)
            {
                return BadRequest(new { message = "A data inicial não pode ser depois da final." });
            }

            var report = await _financeRepository.GetReportAsync(
                rangeStart,
                rangeEnd,
                userId,
                eventId);

            return Ok(report);
        }


        /// Relatório de comissão da plataforma para um mês específico.
        /// Se não informar ano/mês, assume o mês atual.
        /// Retorna também o histórico dos últimos meses registrados.
       
        /*[HttpGet("commission")]
        [Authorize(Roles = "Admin, Plataforma")]
        public async Task<IActionResult> GetCommission(
            [FromQuery] int? year,
            [FromQuery] int? month)
        {
            var hoje = DateTime.Now.Date;
            var ano = year ?? hoje.Year;
            var mes = month ?? hoje.Month;

            // Validação básica
            if (mes < 1 || mes > 12)
            {
                return BadRequest(new { message = "Mês deve estar entre 1 e 12." });
            }
            if (ano < 2020 || ano > 2100)
            {
                return BadRequest(new { message = "Ano inválido." });
            }

            var report = await _financeRepository.GetCommissionReportAsync(ano, mes);
            return Ok(report);
        }*/

        /// Atualiza a % da comissão da plataforma.
        /// Restrito ao role "Plataforma" (dono do sistema).
        /// A liga (Admin) NÃO pode alterar.
        
        [HttpPut("commission")]
        [Authorize(Roles = "Plataforma")]
        public async Task<IActionResult> UpdateCommission([FromBody] UpdateCommissionRequestDto request)
        {
            // 1. Pega o userId do token JWT (nameid)
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
            {
                return Unauthorized(new { message = "Token inválido ou sem identificação de usuário." });
            }

            // 2. Atualiza no repositório
            var novoPercentual = await _financeRepository.UpdateCommissionAsync(
                request.Percentual,
                userId);

            return Ok(new
            {
                message = $"Comissão atualizada para {novoPercentual}% com sucesso!",
                percentual = novoPercentual
            });
        }
       


        /*/// <summary>
        /// Marca um mês específico como pago.
        /// Restrito ao role "Plataforma" (dono do sistema).
        /// Não permite desmarcar — uma vez pago, é pago.
        /// </summary>
        [HttpPatch("commission/paid")]
        [Authorize(Roles = "Plataforma")]
        public async Task<IActionResult> MarkCommissionPaid([FromBody] MarkCommissionPaidRequestDto request)
        {
            // 1. Garante que o registro do mês existe (cria snapshot se necessário)
            var report = await _financeRepository.GetCommissionReportAsync(request.Ano, request.Mes);

            // 2. Se já tá pago, bloqueia
            if (report.Status == "PAID")
            {
                return BadRequest(new
                {
                    message = $"O mês {request.Mes:D2}/{request.Ano} já foi marcado como pago."
                });
            }

            // 3. Marca como pago
            var updated = await _financeRepository.MarkCommissionPaidAsync(request.Ano, request.Mes);

            if (!updated)
            {
                return StatusCode(500, new { message = "Erro ao marcar como pago. Tente novamente." });
            }

            // 4. Retorna sucesso com o valor pago
            return Ok(new
            {
                message = $"Comissão de {request.Mes:D2}/{request.Ano} marcada como paga com sucesso!",
                valorPago = report.ValorComissao,
                ano = request.Ano,
                mes = request.Mes
            });
        }*/



        // ============================================================
        // NOVO MODELO: COMISSÃO POR CICLO ROLANTE
        // ============================================================

        /// <summary>
        /// Acumulados gerais (bruto / plataforma / liga).
        /// Sempre visível pra Admin e Plataforma.
        /// </summary>
        [HttpGet("comissao/acumulados")]
        [Authorize(Roles = "Admin, Plataforma")]
        public async Task<IActionResult> GetComissaoAcumulados()
        {
            var resultado = await _financeRepository.GetComissaoAcumuladosAsync();
            return Ok(resultado);
        }

        /// <summary>
        /// Ciclo atual (desde a última data paga até agora).
        /// </summary>
        [HttpGet("comissao/ciclo-atual")]
        [Authorize(Roles = "Admin, Plataforma")]
        public async Task<IActionResult> GetCicloAtual()
        {
            var ciclo = await _financeRepository.GetCicloAtualAsync();
            return Ok(ciclo);
        }

        /// <summary>
        /// Simula o ciclo como se fosse fechado em uma data específica.
        /// Não altera nada no banco — só calcula.
        /// </summary>
        [HttpGet("comissao/simular")]
        [Authorize(Roles = "Admin, Plataforma")]
        public async Task<IActionResult> SimularCiclo([FromQuery] DateTime ate)
        {
            if (ate.Date > DateTime.Now.Date)
            {
                return BadRequest(new { message = "A data de simulação não pode ser no futuro." });
            }

            var ciclo = await _financeRepository.GetCicloAteAsync(ate);
            return Ok(ciclo);
        }

        /// <summary>
        /// Histórico dos últimos N ciclos fechados.
        /// </summary>
        [HttpGet("comissao/historico")]
        [Authorize(Roles = "Admin, Plataforma")]
        public async Task<IActionResult> GetHistoricoCiclos([FromQuery] int limit = 12)
        {
            if (limit < 1) limit = 1;
            if (limit > 50) limit = 50;

            var historico = await _financeRepository.GetHistoricoCiclosAsync(limit);
            return Ok(historico);
        }

        /// <summary>
        /// Fecha o ciclo atual e inicia um novo.
        /// Restrito ao role "Plataforma".
        /// </summary>
        [HttpPost("comissao/fechar-ciclo")]
        [Authorize(Roles = "Plataforma")]
        public async Task<IActionResult> FecharCiclo([FromBody] FecharCicloRequestDto request)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
            {
                return Unauthorized(new { message = "Token inválido." });
            }

            var dataCorte = request.DataCorte ?? DateTime.Now.Date;

            if (dataCorte.Date > DateTime.Now.Date)
            {
                return BadRequest(new { message = "A data de corte não pode ser no futuro." });
            }

            try
            {
                var resultado = await _financeRepository.FecharCicloAsync(dataCorte, userId);

                return Ok(new
                {
                    message = "Ciclo fechado com sucesso!",
                    ciclo = resultado
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Erro ao fechar ciclo: " + ex.Message });
            }
        }


    }
}
