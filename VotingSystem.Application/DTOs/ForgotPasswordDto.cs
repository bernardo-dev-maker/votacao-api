using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class ForgotPasswordDto
{
    // E-mail cadastrado do usuário que perdeu a senha
    public string Email { get; set; } = string.Empty;
}
