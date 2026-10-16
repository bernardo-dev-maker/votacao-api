using System;
using System.Collections.Generic;
using System.Text;
using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces;

public interface IUserRepository
{
    // Cadastra um novo usuário (Admin ou Caixa) no banco e retorna o Id Criado
    Task<Guid> CreateAsync(CreateUserDto dto, string passwordHash);

    // Busca um usuário pelo e-mail para validar o login e extrar o Hash da senha
    Task<UserAuthDto?> GetByEmailAsync(string email);

    // Inativa o acesso de um usuário alterando o seu status para inativo (IsActive = false)
    Task<bool> InactivateAsync(Guid userId);

    // Método de Ativação de Usuário
    Task<bool> ActivateAsync(Guid userId);


    // Atualiza o nome de um usuário (mantém todos os outros campos intactos)
    Task<bool> UpdateNameAsync(Guid userId, string newName);

    // Salva o token temporário de redefinição de senha associado ao usuário
    Task<bool> SaveResetTokenAsync(string email, string token, DateTime expiration);

    // Valida o token e atualiza a senha (Hash) do usuário no banco
    Task<bool> ResetPasswordAsync(string email, string token, string newPasswordHash);


    // Lista todos os usuários, com filtro opcional por role
    Task<IEnumerable<UserListItemDto>> GetAllUsersAsync(string? role, string loggedRole);

    // Retorna o role de um usuário específico pelo Id (usado pra validar hierarquia)
    Task<string?> GetRoleByIdAsync(Guid id);


    // Incrementa o contador de tentativas falhas de um usuário.
    // Se atingir 5, define LockedUntil = agora + 15 minutos.
    // Retorna o estado atualizado (FailedAttempts e LockedUntil).
    Task<(int FailedAttempts, DateTime? LockedUntil)> IncrementFailedAttemptsAsync(Guid userId, int maxAttempts, TimeSpan LockDuration);

    // Reseta o contador de tentativas falhas (chamado após login com sucesso)
    Task ResetFailedAttemptsAsync(Guid userId);
}
