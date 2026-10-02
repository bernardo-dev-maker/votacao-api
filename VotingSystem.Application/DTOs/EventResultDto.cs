using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class EventResultDto
    {
        // Identificador único do evento (usado para vincular Gladiadores e votos)
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        // Indica se este evento é o que está recebendo votos na urna atualmente
        public string Status { get; set; } = string.Empty;

        // ID do usuário criador
        public Guid CreatedByUserId { get; set; }

        // Data de criação para auditoria do sistema 
        public DateTime CreatedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
    }
}
