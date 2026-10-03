using System;
using System.Collections.Generic;
using System.Text;
using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces
{
    public interface ITokenRepository
    {
        Task SaveTokenAsync(
            Guid id,
            Guid? eventId,
            string publicTokenHash,
            string publicTokenPlain,
            int quantity,
            decimal unitPriceAtEmission,
            decimal totalPrice,
            Guid createdByUserId
        );

        Task<IEnumerable<TokenListItem>> GetTokensTodayAsync(Guid createdByUserId);

        // Busca tokens por token, email ou nome (do caixa ou do eleitor)
        Task<IEnumerable<TokenAuditItemDto>> SearchTokensAsync(string query);
    }
}
