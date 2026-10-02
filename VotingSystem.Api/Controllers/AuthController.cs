using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    // Injeção de dependência das interfaces de dados e segurança
    private readonly IUserRepository _userRepository;
    private readonly IAuthService _authService;

    public AuthController(IUserRepository userRepository, IAuthService authService)
    {
        _userRepository = userRepository;
        _authService = authService;
    }

    // 1. Endpoint de Login (Autenticação)
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        // Procura o utilizador pelo e-mail fornecido
        var user = await _userRepository.GetByEmailAsync(dto.Email);

        // Se o utilizador não existir ou a conta estiver inativa, nega o acesso
        if (user == null || !user.IsActive)
        {
            return Unauthorized(new { message = "Credenciais inválidas ou conta inativa." });

        }

        // Valida se a senha digitada corresponde ao Hash guardado na base de dados
        bool isPasswordValid = _authService.VerifyPassword(dto.Password, user.PasswordHash);

        if (!isPasswordValid)
        {
            return Unauthorized(new { message = "Credenciais inválidas ou conta inativa." });
        }

        // Gera o Token JWT assinado contendo os Claims do utilizador
        var token = _authService.GenerateJwtToken(user);

        // Devolve o token e as informações básicas do perfil
        return Ok(new LoginResponseDto
        {
            Name = user.Name,
            Role = user.Role,
            Token = token
        });
    }


    // 2. Endpoint de Solicitação de Recuperação de Senha
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto)
    {
        // Busca o utilizador para verificar se o e-mail está registado
        var user = await _userRepository.GetByEmailAsync(dto.Email);

        // Por razões de segurança, mesmo que o e-mail não exista, não revelamos isso ao atacante
        if (user == null || !user.IsActive)
        {
            return Ok(new { message = "Se o e-mail estiver correto, um token de recuperação foi enviado." });
        }

        // Gera um token aleatório seguro e define expiração de 15 minutos
        string resetToken = _authService.GenerateResetToken();
        DateTime expiration = DateTime.UtcNow.AddMinutes(13);

        // Grava o token temporário na base de dados
        await _userRepository.SaveResetTokenAsync(dto.Email, resetToken, expiration);

        // Retorna o token no Response (em produção este token seria enviado por E-mail)
        return Ok(new
        {
            message = "Token de recuperação gerado com sucesso.",
            resetToken = resetToken
        });
    }

    // 3. Endpoint para Aplicação da Nova Senha
    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
    {
        // 1. Criptografa a nova senha gerando o novo Hash seguro
        string newPasswordHash = _authService.HashPassword(dto.NewPassword);

        // 2. Valida o e-mail, o token temporário e a expiração no banco de dados
        bool success = await _userRepository.ResetPasswordAsync(dto.Email, dto.Token, newPasswordHash);

        // 3. Se a combinação e-mail/token for inválida ou o token tiver expirado
        if (!success)
        {
            return BadRequest(new { message = "Token inválido, expirado ou e-mail incorreto." });
        }

        // 4. Retorna resposta de sucesso confirmando a alteração
        return Ok(new { message = "Senha redefinada com sucesso! Você já pode realizar o login." });
    }



}
