using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Repositories.Services;

public class AuthService : IAuthService
{
    // Injeção da interface de configuração para ler a Chave Secreta do JWT no appsettings.json
    private readonly IConfiguration _configuration;

    public AuthService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    // 1. Criptografa a senha em texto limpo usando o algoritmo BCrypt
    public string HashPassword(string password)
    {
        // O BCrypt gera automaticamente um 'Salt' (tempero de segurança) e aplica o Hash
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    // 2. Valida se a senha digitada pelo usuário corresponde ao Hash do banco
    public bool VerifyPassword(string password, string passwordHash)
    {
        // Compara o texto limpo com o Hash gravado e retorna true se forem equivalentes
        return BCrypt.Net.BCrypt.Verify(password, passwordHash);
    }

    // 3. Gera um token alfanumérico seguro para recuperação de senha
    public string GenerateResetToken()
    {
        // Cria 32 bytes de números aleatórios criptograficamente seguros
        var randomNumber = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);


        // Converte os bytes em uma string Base64 limpa para ser enviada na requisição
        return Convert.ToBase64String(randomNumber)
            .Replace("+", "")
            .Replace("/", "")
            .Replace("=", "");
    }


    // 4. Constrói e assina o Token JWT com os dados do utilizador (Id, Email e Role)
    public string GenerateJwtToken(UserAuthDto user)
    {
        // Recupera a chave secreta de assinatura configurada no appsettings.json
        var secretkey = _configuration["jwtSettings:Secret"]
            ?? throw new InvalidOperationException("A chave JWT 'JwtSettings:Secret' não foi configurada.");

        // Transforma a chave em um array de bytes
        var Key = Encoding.ASCII.GetBytes(secretkey);

        // Define a lista de declarações (Claims) que serão embutidas dentro do Token
        var claims = new[]
        {
            // ID único do utilizador (usado para associar auditoria e criador de eventos)
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),

            // E-mail do utilizador
            new Claim(ClaimTypes.Email, user.Email),

            // Nome do utilizador para exibição no front-end
            new Claim(ClaimTypes.Name, user.Name),

            // O papel de acesso ("Admin" ou "Caixa") usado pelos atributos [Authorize(Roles = "...")]
            new Claim(ClaimTypes.Role, user.Role)
        };

        // Cria as credenciais de assinatura utilizando o algoritmo HMAC SHA256
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),

            // O token terá validade de 8 horas a partir da sua criação
            Expires = DateTime.UtcNow.AddHours(8),

            // Assina o token com a chave secreta para impedir adulterações no lado do cliente
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Key),
                SecurityAlgorithms.HmacSha256Signature)
        };

        // Instancia o manipulador de tokens JWT
        var tokenHandler = new JwtSecurityTokenHandler();

        // Gera o objeto de token com base na descrição
        var token = tokenHandler.CreateToken(tokenDescriptor);

        // Converte o objeto token em uma string no formato compacto (header.payload.signature)
        return tokenHandler.WriteToken(token);
    }
}
