using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class GladiatorResultDto
{
    public int Id { get; set; }
    public Guid EventId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string StageName { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
    public int TotalVotes { get; set; }
}
