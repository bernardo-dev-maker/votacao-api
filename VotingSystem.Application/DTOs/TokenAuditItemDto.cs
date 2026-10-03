using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class TokenAuditItemDto
    {
        // ─── Dados do token ───
        public Guid Id { get; set; }
        public string Token { get; set; } = "";
        public string Status { get; set; } = "";
        public int Quantity { get; set; }
        public decimal TotalPrice { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }

        // ─── Quem gerou (caixa) ───
        public string? CreatedByName { get; set; }
        public string? CreatedByEmail { get; set; }

        // ─── Quem usou (eleitor) ───
        public DateTime? UsedAt { get; set; }
        public string? UsedByName { get; set; }
        public string? UsedByEmail { get; set; }

        // ─── Em quem votou (gladiador) ───
        public int? VotedForId { get; set; }
        public string? VotedForName { get; set; }
        public string? VotedForStageName { get; set; }
    }
}
