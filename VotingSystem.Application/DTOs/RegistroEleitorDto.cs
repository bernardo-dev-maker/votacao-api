using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class RegistroEleitorDto
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
