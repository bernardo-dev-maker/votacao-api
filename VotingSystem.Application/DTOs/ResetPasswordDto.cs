using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class ResetPasswordDto
{
    // E-mail da conta que terá a senha redefinada
    public string Email { get; set; } = string.Empty;


    // Token temporário seguro gerado no ForgotPassword para validar se o pedido é legítimo
    public string Token { get; set; } = string.Empty;

    // A nova senha escolhida pelo usuário
    public string NewPassword { get; set; } = string.Empty;
}
