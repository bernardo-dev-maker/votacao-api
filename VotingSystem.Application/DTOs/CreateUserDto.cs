using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class CreateUserDto
{
    // Nome compleot do operdador ou caixa
    public string Name { get; set; } = string.Empty;

    // E-mail único que será utilizado como Login no sistema
    public string Email { get; set; } = string.Empty;

    // Senha inicial informada no cadastro
    public string Password { get; set; } = string.Empty;

    // Perfil de acesso : "Amin" ou "caixa"
    public string Role { get; set; } = string.Empty;
}
