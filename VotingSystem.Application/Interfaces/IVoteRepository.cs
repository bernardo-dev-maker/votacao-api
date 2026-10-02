using System;
using System.Collections.Generic;
using System.Text;

using VotingSystem.Application.DTOs;

namespace VotingSystem.Application.Interfaces
{
    public interface IVoteRepository
    {
        Task<bool> RegisterVoteAsync(
            string tokenHash,
            Guid eventId,
            int gladiatorId,
            Guid voterId,
            Guid? urnId = null
        );

        Task<IEnumerable<GladiatorResultDto>> GetPartialResultAsync(Guid eventId);
    }
}
