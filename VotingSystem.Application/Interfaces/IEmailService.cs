using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.Interfaces
{
    public interface IEmailService
    {
        // ENVIA EMAIL DE RECUPERAÇÃO DESENHA COM CÓDIGO
        Task EnviarResetSenhaAsync(string destinatarioEmail, string destinatarioNome, string codigo);
    }
}
