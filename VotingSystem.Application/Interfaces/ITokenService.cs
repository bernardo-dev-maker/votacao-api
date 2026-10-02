using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.Interfaces
{
    public interface ITokenService
    {
        Task<string> GenerateTokenAsync(Guid? eventId, int quantity, Guid createdByUserId);
        string GenerateTokenHash(string token);
    }
}
