using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs;

public class CreateEventDto
{
    //Nome do evento ou edição da batalha  (ex: "Batalha dos Gigantes")
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    //ID do usuário/Admin que está craindo o evento 
    public Guid CreatedByUserId { get; set; }
}
