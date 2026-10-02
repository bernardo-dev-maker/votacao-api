using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class FinishedEventDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string Status { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? FinishedAt { get; set; }

        public int? WinnerGladiatorId { get; set; }
        public string? WinnerName { get; set; }
        public string? WinnerStageName { get; set; }
        public string? WinnerPhotoUrl { get; set; }

        public int TotalVotes { get; set; }
        public int TotalGladiators { get; set; }
    }
}
