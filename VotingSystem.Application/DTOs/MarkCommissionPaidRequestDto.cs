using System;
using System.ComponentModel.DataAnnotations;

namespace VotingSystem.Application.DTOs
{
    public class MarkCommissionPaidRequestDto
    {
        [Required(ErrorMessage = "O ano é obrigatório.")]
        [Range(2020, 2100, ErrorMessage = "Ano inválido.")]
        public int Ano { get; set; }

        [Required(ErrorMessage = "O mês é obrigatório.")]
        [Range(1, 12, ErrorMessage = "Mês deve estar entre 1 e 12.")]
        public int Mes { get; set; }
    }
}
