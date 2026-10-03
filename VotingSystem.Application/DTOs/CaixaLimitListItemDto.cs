using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class CaixaLimitListItemDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";

        public int LimiteHoje { get; set; }
        public int EmitidosHoje { get; set; }
        public int SaldoDisponivel { get; set; }
    }
}
