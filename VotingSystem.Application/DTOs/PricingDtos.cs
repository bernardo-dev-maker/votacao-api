using System;

namespace VotingSystem.Application.DTOs;

// Usado pelo Admin para atualizar o preço unitário
public class UpdatePricingRequest
{
    public decimal UnitPricePerVote { get; set; }

}


// Usado pela API para retornar o preço unitário atual e a data da última atualização
public class PricingResponse
{
    public decimal UnitPricePerVote { get; set; }
    public DateTime UpdatedAt { get; set; }
}
