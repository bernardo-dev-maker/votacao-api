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

    // Salva o token temporário de redefinição de senha associado ao usuário
    Task<bool> SaveResetTokenAsync(string email, string token, DateTime expiration);

    // Valida o token e atualiza a senha (Hash) do usuário no banco
    Task<bool> ResetPasswordAsync(string email, string token, string newPasswordHash);


    // Lista todos os usuários, com filtro opcional por role
    Task<IEnumerable<UserListItemDto>> GetAllUsersAsync(string? role);
}
