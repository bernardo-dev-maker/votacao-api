using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class UserAuthDto
    {
        // Identificador único do usuário no banco (UUID / Guid)
        // Motivo: Usado para associar auditorias e gravar quem realizou operações no sistema
        public Guid Id { get; set; }

        // Nome do usuário
        // Motivo: Exibido na interface após a validação do login
        public string Name { get; set; } = string.Empty;

        // E-mail do usuário
        // Motivo: Identificador único de acesso para realizar o login
        public string Email { get; set; } = string.Empty;

        // Senha criptografada armazenada na tabela Users
        // Motivo: Necessário para que o serviço de autenticação compare com a senha em texto puro informada no login
        public string PasswordHash { get; set; } = string.Empty;

        // Papel/Perfil de acesso ("Admin" ou "Caixa")
        // Motivo: Gravado dentro do Token JWT para definir as autorizações de rotas
        public string Role { get; set; } = string.Empty;

        // Flag que indica se a conta do usuário está ativa
        // Motivo: Impede que caixas desligados consigam logar mesmo informando a senha correta
        public bool IsActive { get; set; }

        // Quantas tentativas de login erradas consecutivas o usuário fez
        // Motivo: Usado no lockout — ao atingir 5, a conta é bloqueada temporariamente
        public int FailedAttempts { get; set; }

        // Data/hora até quando a conta está bloqueada (NULL = não bloqueada)
        // Motivo: Verificar antes do login se a conta ainda está no período de lockout
        public DateTime? LockedUntil { get; set;  }
    }
}
