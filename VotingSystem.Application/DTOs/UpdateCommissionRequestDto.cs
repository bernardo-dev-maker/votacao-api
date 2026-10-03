using System.ComponentModel.DataAnnotations;

namespace VotingSystem.Application.DTOs
{
    public class UpdateCommissionRequestDto
    {
        [Required(ErrorMessage = "O percentual é obrigatório.")]
        [Range(0, 100, ErrorMessage = "O percentual deve estar entre 0 e 100.")]
        public decimal Percentual { get; set; }
    }
}