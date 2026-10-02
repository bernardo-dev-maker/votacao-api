using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class LoginDto
{
    // E-mail do usuário
    public string Email { get; set; } = string.Empty;

    // Senha do usuário em texto limpo (que será validada contra o Hash no banco)
    public string Password { get; set; } = string.Empty;
}
