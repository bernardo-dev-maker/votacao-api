using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class UpdateGladiatorDto
{
    // DTO focado exclusivamente nos campos que podem sofrer alterações
    public string Name { get; set; } = string.Empty;
    public string StageName { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
}
