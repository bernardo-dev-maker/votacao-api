using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class EventListItemDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string Status { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? FinishedAt { get; set; }

        // Contadores
        public int TotalGladiators { get; set; }
        public int TotalVotes { get; set; }

        // Vencedor (se encerrado)
        public string? WinnerStageName { get; set; }

        public int TotalVoters { get; set; }
    }
}
