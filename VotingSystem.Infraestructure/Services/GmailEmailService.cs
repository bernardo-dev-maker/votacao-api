using System;
using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Services;

public class GmailEmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<GmailEmailService> _logger;

    public GmailEmailService(IOptions<EmailSettings> settings, ILogger<GmailEmailService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task EnviarResetSenhaAsync(string destinatarioEmail, string destinatarioNome, string codigo)
    {
        try
        {
            // SMTP do Gmail: porta 587 com STARTTLS
            using var client = new SmtpClient("smtp.gmail.com", 587)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(_settings.FromEmail, _settings.Gmail.AppPassword)
            };

            var mensagem = new MailMessage
            {
                From = new MailAddress(_settings.FromEmail, _settings.FromName),
                Subject = "Código para redefinir sua senha - RRPL",
                Body = MontarHtml(destinatarioNome, codigo),
                IsBodyHtml = true
            };
            mensagem.To.Add(destinatarioEmail);

            await client.SendMailAsync(mensagem);

            _logger.LogInformation("Email de reset enviado para {Email}", destinatarioEmail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao enviar email de reset para {Email}", destinatarioEmail);
            throw new InvalidOperationException("Falha ao enviar email de recuperação.", ex);
        }
    }

    private static string MontarHtml(string nome, string codigo) => $@"
        <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px;'>
            <h2 style='color: #E11D48;'>RRPL - Recuperação de Senha</h2>
            <p>Olá, <strong>{nome}</strong>,</p>
            <p>Você pediu pra redefinir sua senha. Use o código abaixo:</p>
            <div style='background: #f5f5f5; padding: 20px; text-align: center; margin: 20px 0; border-radius: 8px;'>
                <span style='font-size: 24px; font-weight: bold; letter-spacing: 2px; color: #111;'>{codigo}</span>
            </div>
            <p style='color: #666; font-size: 13px;'>Esse código expira em 13 minutos.</p>
            <p style='color: #666; font-size: 13px;'>Se você não solicitou, ignore este email.</p>
        </div>";
}
