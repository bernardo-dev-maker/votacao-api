using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Dapper;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Repositories;

public class UserRepository : IUserRepository
{
    // Armazena a string de conexão recuperada do ficheiro appsetting.js
    private readonly string _connectionString;

    // Construtor que recebe as configurações da aplicação por Injeção de Dependência
    public UserRepository(IConfiguration configuration)
    {
        // Obtém a ConnectioString com o nome 'DefaultConnection'
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("a ConnectionString 'DefaultConnection' não foi configurada.");
    }

    // Insere um novo utilizador (Admin ou caixa) na tabela User
    public async Task<Guid> CreateAsync(CreateUserDto dto, string passwordHash)
    {
        // Instrução SQL para inserir o utilizador.
        // O campo Id é gerado automaticamente pelo banco (NEWID()),e capturamos o valor gerado usando OUTPUT INSERTED.Id.
        const string sql = @"
            INSERT INTO Users (Name, Email, PasswordHash, Role, IsActive)
            OUTPUT INSERTED.Id
            VALUES (
                @Name,      
                @Email,
                @PasswordHash,
                @Role,
                1);";

        // Cirar a conexão com o SQL Server dentro do bloco using para garantir a liberação de recursos
        using var connection = new SqlConnection(_connectionString);

        // Executa o comando de inserção e retorna o GUID gerado pelo banco
        var userId = await connection.ExecuteScalarAsync<Guid>(sql, new
        {
            dto.Name,
            dto.Email,
            PasswordHash = passwordHash,
            dto.Role
        });

        //Devolve o ID do utilizador recém-criado
        return userId;
    }

    // Procura um utilizador pelo e-mail para validação de credenciais no Login
    public async Task<UserAuthDto?> GetByEmailAsync(string email)
    {
        // Query SQL otimizada com WITH (NOLOCK) para leitura rápida sem bloqueio de tabela
        const string sql = @"
            SELECT
                Id,
                Name,
                Email,
                PasswordHash,
                Role,
                IsActive,
                FailedAttempts,
                LockedUntil
            FROM Users WITH (NOLOCK)
            WHERE Email = @Email;";

        // Gerenciamento da conexão com a base de dados
        using var connection = new SqlConnection(_connectionString);

        // O QueryFirstOrDefaultAsync retorna o utilizador encontrado ou null caso o e-mail não exista
        return await connection.QueryFirstOrDefaultAsync<UserAuthDto>(sql, new { Email = email });
    }


    // Incrementa tentativas falhas. Se atingir o máximo, bloqueia a conta.
    public async Task<(int FailedAttempts, DateTime? LockedUntil)> IncrementFailedAttemptsAsync(
    Guid userId,
    int maxAttempts,
    TimeSpan lockDuration)
    {
        using var connection = new SqlConnection(_connectionString);

        // ─── 1. Lê o estado atual ───
        const string readSql = @"
        SELECT FailedAttempts, LockedUntil
        FROM Users WITH (NOLOCK)
        WHERE Id = @UserId;";

        var state = await connection.QueryFirstOrDefaultAsync<(int FailedAttempts, DateTime? LockedUntil)>(
            readSql, new { UserId = userId });

        // ─── 2. Se já tem bloqueio ativo, NÃO incrementa nem estende ───
        if (state.LockedUntil.HasValue && state.LockedUntil.Value > DateTime.Now)
        {
            return state;
        }

        // ─── 3. Se o bloqueio anterior já expirou, reseta o contador ───
        int currentAttempts = state.FailedAttempts;
        if (state.LockedUntil.HasValue && state.LockedUntil.Value <= DateTime.Now)
        {
            currentAttempts = 0;
        }

        // ─── 4. Incrementa o contador ───
        int newAttempts = currentAttempts + 1;

        // ─── 5. Se atingiu o máximo, bloqueia ───
        if (newAttempts >= maxAttempts)
        {
            var lockedUntil = DateTime.Now.Add(lockDuration);

            const string lockSql = @"
            UPDATE Users
            SET FailedAttempts = @FailedAttempts,
                LockedUntil = @LockedUntil
            WHERE Id = @UserId;";

            await connection.ExecuteAsync(lockSql, new
            {
                UserId = userId,
                FailedAttempts = newAttempts,
                LockedUntil = lockedUntil
            });

            return (newAttempts, lockedUntil);
        }

        // ─── 6. Só incrementa (sem bloquear ainda) ───
        const string updateSql = @"
        UPDATE Users
        SET FailedAttempts = @FailedAttempts
        WHERE Id = @UserId;";

        await connection.ExecuteAsync(updateSql, new
        {
            UserId = userId,
            FailedAttempts = newAttempts
        });

        return (newAttempts, null);
    }

    // Reseta contador e limpa bloqueio (após login bem-sucedido)
    public async Task ResetFailedAttemptsAsync(Guid userId)
    {
        const string sql = @"
        UPDATE Users
        SET FailedAttempts = 0,
            LockedUntil = NULL
        WHERE Id = @UserId;";

        using var connection = new SqlConnection(_connectionString);
        await connection.ExecuteAsync(sql, new { UserId = userId });
    }


    // Desativa o acesso ddde um utilizador alterando a flag IsActive para 0 (false)
    public async Task<bool> InactivateAsync(Guid userId)
    {
        // Query de UPDATE para alterar o estado do utilizador específico
        const string sql = @"
            UPDATE Users
            SET IsActive = 0
            WHERE Id = @UserId;";

        // Cria e gerencia a conexão com o banco de dados
        using var connection = new SqlConnection(_connectionString);

        // O ExecuteAsync aplica a alteração no banco e devolve a quantidade de linhas afetadas
        int rowsAffected = await connection.ExecuteAsync(sql, new { UserId = userId });

        // Devolve true se encontrou o utilizador e alterou o registo (linhas afetadas > 0)
        return rowsAffected > 0;
    }

    // Reativa o accesso de um usuário alterando o IsActive para 1
    public async Task<bool> ActivateAsync(Guid userId)
    {
        // Query SQL para atualizar a coluna IsActive
        const string sql = @"
            UPDATE Users
            SET IsActive = 1
            WHERE Id = @UserId;";

        // Abre conexão com o banco de dados SQL Server
        using var connection = new SqlConnection(_connectionString);

        // Executa o UPDATE e retorna a quantidade de linhas afetadas
        int rowsAffected = await connection.ExecuteAsync(sql, new { UserId = userId });

        // Retorna true se encontrou o usuário e atualizou a linha
        return rowsAffected > 0;
    }

    // Atualiza o nome de um usuário (mantém todos os outros campos intactos)
    public async Task<bool> UpdateNameAsync(Guid userId, string newName)
    {
        const string sql = @"
        UPDATE Users
        SET Name = @Name
        WHERE Id = @UserId;";

        using var connection = new SqlConnection(_connectionString);

        int rowsAffected = await connection.ExecuteAsync(sql, new
        {
            UserId = userId,
            Name = newName
        });

        return rowsAffected > 0;
    }


    // Guarda o token de recuperação e a sua data/hora de expiração para o utilizador
    public async Task<bool> SaveResetTokenAsync(string email, string token, DateTime expiration)
    {
        // Query SQL para atualizar o token temporário e a validade com base no e-mail
        const string sql = @"
            UPDATE Users
            SET ResetToken = @Token,
                ResetTokenExpires = @Expiration
            WHERE Email = @Email AND IsActive = 1;";

        // Abre conexão com o banco de dados
        using var connection = new SqlConnection(_connectionString);

        // Executa o UPDATE e retorna a quantidade de registros afetados
        int rowsAffected = await connection.ExecuteAsync(sql, new
        {
            Email = email,
            Token = token,
            Expiration = expiration
        });

        // Retorna true se encontrou o utilizador ativo e gravou o token de recuperação
        return rowsAffected > 0;
    }


    // Valida o token de recuperação, verifica a validade e atualiza o Hash da senha
    public async Task<bool> ResetPasswordAsync(string email, string token, string newPasswordHash)
    {
        // Query SQL que atualiza a senha e limpa o token de recuperação
        // Apenas executa se o e-mail, o token baterem e a data atual for menor/igual à data de expiração
        const string sql = @"
            UPDATE Users
            SET PasswordHash = @NewPasswordHash,
                ResetToken = NULL,
                ResetTokenExpires = NULL
            WHERE Email = @Email
                AND ResetToken = @Token
                AND ResetTokenExpires >= GETDATE()
                AND IsActive = 1;";

        //Abre a conexão gerencida com o SQL Server
        using var connection = new SqlConnection(_connectionString);

        // Execute a atualização e obtém a quantidade de linhas modificadas
        int rowsAffected = await connection.ExecuteAsync(sql, new
        {
            Email = email,
            Token = token,
            newPasswordHash = newPasswordHash
        });


        // Devolve true se o token era válido, dentro do prazo, e a senha foi alterada com sucesso
        return rowsAffected > 0;
    }


    // Lista todos os usuários, com filtro opcional por role
    public async Task<IEnumerable<UserListItemDto>> GetAllUsersAsync(string? role, string loggedRole)
    {
        const string sql = @"
            SELECT
                Id,
                Name,
                Email,
                Role,
                IsActive,
                CreatedAt
            FROM Users WITH (NOLOCK)
            WHERE (@Role IS NULL OR Role = @Role)
                AND (
                        @LoggedRole = 'Plataforma'
                        OR Role IN ('Admin', 'Caixa', 'Urna')
                    )
            ORDER BY CreatedAt DESC;";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryAsync<UserListItemDto>(sql, new
        { 
            Role = role,
            LoggedRole = loggedRole
        });
    }

    // Retorna o role de um usuário específico (usado pra validar hierarquia antes de ativar/inativar)
    public async Task<string?> GetRoleByIdAsync(Guid id)
    {
        const string sql = @"
            SELECT Role
            FROM Users WITH (NOLOCK)
            WHERE Id = @Id;";


        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryFirstOrDefaultAsync<string?>(sql, new
        {
            Id = id
        });
    }
}

