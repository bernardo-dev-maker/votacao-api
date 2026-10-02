using System;
using System.ComponentModel.DataAnnotations;

namespace VotingSystem.Api.DTOs;

public class SetCaixaLimitRequest
{
    [Required]
    public Guid UserId { get; set; } // ID do caixa

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "O limite deve ser acima de 1 votos.")]
    public int MaxVotesAllowed { get; set; } //Novo limite de votos

    [Required]
    public Guid AdminUserId { get; set; } // ID do Admini que está alterando

}
