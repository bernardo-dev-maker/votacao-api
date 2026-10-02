using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using VotingSystem.Application.Interfaces;
using VotingSystem.Infraestructure.Repositories;

namespace VotingSystem.Infraestructure.Security;

public class TokenService : ITokenService
{
    private readonly ITokenRepository _tokenRepository;
    private readonly CaixaLimitRepository _limitRepository;

    private readonly IFinanceRepository _financeRepository;

    //Injetamos o TokenRepository para conseguir salvar no banco
    public TokenService(ITokenRepository tokenRepository, CaixaLimitRepository limitRepository, IFinanceRepository financeRepository)
    {
        _tokenRepository = tokenRepository;
        _limitRepository = limitRepository;
        _financeRepository = financeRepository;
    } 
    
    //Método NVO: Gera o token limpo, faz o hash e salva no banco
    public async Task<string> GenerateTokenAsync(Guid? eventId, int quantity, Guid createdByUserId)
    {

        // 1. Busca qual é o limite máximo permitido para este caixa hoje
        int? maxAllowed = await _limitRepository.GetMaxVotesAllowedAsync(createdByUserId, DateTime.Now);

        if (!maxAllowed.HasValue)
        {
            throw new InvalidOperationException("Operador de caixa sem limite diário cadastrado pelo administrador.");
        }

        // 2. Busca quantos votos esse caixa já emitiu hoje
        int currentVotesToday = await _limitRepository.GetTotalVotesGeneratedTodayAsync(createdByUserId, DateTime.Now);

        // 3. Verifica se a nova emissão ultrapassa o teto
        if ((currentVotesToday + quantity) > maxAllowed.Value)
        {
            throw new InvalidOperationException($"Limite diário excedido. Limite: {maxAllowed.Value} votos. Já emitidos hoje: {currentVotesToday} votos.");
        }


        // 1. Gera um código amigável para o usuário (Ex: LR-4F8A9B2C)
        string rawToken = "LR-" + Guid.NewGuid().ToString("N")[..8].ToUpper();

        // 2. Reaproveita o seu método existente para calcular  a Hash
        string tokenHash = GenerateTokenHash(rawToken);

        // 2.1 Serve para pegar as configurações de preço unitário do voto
        var currentPricing = await _financeRepository.GetCurrentPricingAsync();

        // B. Define o preço unitário (se não houver nada no banco, assume 10.00 por segurança)
        decimal unitPriceAtEmission = currentPricing?.UnitPricePerVote ?? 10.00m;

        // C. Calcula o valor total cobrado do cliente
        decimal totalPrice = quantity * unitPriceAtEmission;

        //3. Salva no banco de dados
        Guid tokenId = Guid.NewGuid();
        await _tokenRepository.SaveTokenAsync(tokenId, eventId, tokenHash, rawToken, quantity, unitPriceAtEmission, totalPrice, createdByUserId);

        //4. Retorna o token limpo para a API exibir
        return rawToken;
    }

    //Método para calcular o Hash 
    public string GenerateTokenHash(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return string.Empty;

        byte[] bytes = Encoding.UTF8.GetBytes(token.Trim());
        byte[] hashBytes = SHA256.HashData(bytes);

        return Convert.ToHexString(hashBytes).ToLower();
    }
}
