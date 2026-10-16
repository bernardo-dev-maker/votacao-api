using System;
using System.Collections.Generic;
using System.Text;
using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces;

public interface IAuthService
{
    // Gera um Hash seguro a partir de uma senha em texto puro (usando algoritmos de criptografia)
    string HashPassword(string password);

    // Compara uma senha digitada em texto puro com o Hash armazenado no banco
    bool VerifyPassword(string password, string passwordHash);

    // Gera um Token JWT assinado contendo os Claims (Id, Name, Role) do usuário
    string GenerateJwtToken(UserAuthDto user);

    // Gera uma string aleatória e segura para ser usada como Token de Recuperação de Senha
    string GenerateResetToken();

    // Valida se a senha atende a política mínima (>= 8 caracteres)
    bool IsPasswordValid(string password);
}
