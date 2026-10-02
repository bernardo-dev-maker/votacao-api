namespace VotingSystem.Api.DTOs;

public class GenerateTokenRequest
{
    // Opcional: ID do evento ao qual token pertence
    public Guid? EventId { get; set; }

    //Quantidade de votos que esse pacote carrega (ex: 1, 10 , 100)
    public int Quantity { get; set; }

    // ID do administrador que está gerando esse token no sistema
    public Guid CreatedByUserId { get; set; }
}
