using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class LoginResponseDto
{
    //Nome do usuário para exibir na interface (ex: "Bem-vindo, João)
    public string Name { get; set; } = string.Empty;

    // Perfil do usuário ("Admin" ou "Caixa") para o front-end liberar os menus corretos
    public string Role { get; set; } = string.Empty;

    // Token JWT assinado pela API para autorizar requisições futuras
    public string Token { get; set; } = string.Empty;
}
