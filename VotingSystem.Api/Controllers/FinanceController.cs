using System;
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


        /// 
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

    }
}
