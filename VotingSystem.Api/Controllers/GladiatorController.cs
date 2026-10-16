using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using System.Globalization;


namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class GladiatorController : ControllerBase
{
    private readonly IGladiatorRepository _gladiatorRepository;
    private readonly IMemoryCache _cache;
    private readonly IImageService _imageService;

    public GladiatorController(IGladiatorRepository gladiatorRepository, IMemoryCache cache, IImageService imageService)
    {
        _gladiatorRepository = gladiatorRepository;
        _cache = cache;
        _imageService = imageService;
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create([FromBody] CreateGladiatorDto dto)
    {
        // Chma o repositório desacoplacodo para persistir no SQL Server e retornar o Id recém-gerado
        int id = await _gladiatorRepository.CreateAsync(dto);

        // Invalida o cache do evento - próximo Get busca dados atualizados
        _cache.Remove($"gladiadores_event_{dto.EventId}");

        //Retorna HTTP 201 Created apontando o ID gerado (padrão RESTful)
        return CreatedAtAction(nameof(Create), new { id }, dto);
    }

    // Obtém a lista completa de gladiadores cadastrados no sistema
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        //Executa a leitura otimizada com WITH (NOLOCK) através do repositório
        var gladiators = await _gladiatorRepository.GetAllAsync();

        // Retorna HTTP 200 OK com a lista de gladiadores no corpo da resposta
        return Ok(gladiators);
    }


    // Obtém apenas os gladiadores de um evento/batalha específico
    [HttpGet("event/{eventId:guid}")] // Vai fazer o Get na tela da Urna de votação
    public async Task<IActionResult> GetByEventId(Guid eventId)
    {
        string cacheKey = $"gladiadores_event_{eventId}";

        if (!_cache.TryGetValue(cacheKey, out object? cachedGladiators))
        {
            cachedGladiators = await _gladiatorRepository.GetByEventIdAsync(eventId);

            var cacheOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30)
            };

            _cache.Set(cacheKey, cachedGladiators, cacheOptions);
        }

        return Ok(cachedGladiators);
    }


    // Atualiza um gladiador existente com base no ID informado
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateGladiatorDto dto)
    {
        bool updated = await _gladiatorRepository.UpdateAsync(id, dto);

        if (!updated)
        {
            // Se o ID não for encontrado no banco, retorna HTTP 404 Not Found
            return NotFound(new { message = "Gladiador não encontrado." });
        }

        // Retorna HTTP 204 No Content indicando alteração concluída
        return NoContent();
    }


    // Deleta um gladiador existente (só permitido se o evento estiver em rascunho)
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _gladiatorRepository.DeleteAsync(id);

        return result switch
        {
            // Gladiador não encontrado
            DeleteGladiatorResult.NotFound =>
                NotFound(new { message = "Gladiador não encontrado." }),

            // Evento já ativado/encerrado → lista congelada
            DeleteGladiatorResult.EventNotDraft =>
                BadRequest(new { message = "Não é possível excluir gladiadores de um evento já ativado. Desative ou apague o evento se ele ainda for um rascunho." }),

            // Sucesso
            DeleteGladiatorResult.Success =>
                NoContent(),

            // Fallback (nunca deve cair aqui)
            _ => StatusCode(500, new { message = "Erro inesperado ao deletar gladiador." })
        };
    }




    // ============================================================
    // ENDPOINT: Upload de foto do gladiador
    // ------------------------------------------------------------
    // Recebe um ficheiro de imagem, valida (tamanho + extensão),
    // faz upload para a Cloudinary e devolve o URL público.
    //
    // O frontend depois usa esse URL no campo photoUrl do
    // CreateGladiatorDto ou UpdateGladiatorDto.
    // ============================================================
    [HttpPost("upload")]
    [Authorize(Roles = "Admin, Plataforma")]
    [RequestSizeLimit(10 * 1024 * 1024)] // 5 MB
    public async Task<IActionResult> Upload(IFormFile file)
    {
        // ── 1. Validações básicas ──
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "Nenhum ficheiro enviado." });
        }

        if (file.Length > 10 * 1024 * 1024)
        {
            return BadRequest(new { message = "Ficheiro demasiado grande. Máximo 5 MB." });
        }

        // ── 2. Validação da extensão ──
        var extensoesPermitidas = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var extensao = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!extensoesPermitidas.Contains(extensao))
        {
            return BadRequest(new
            {
                message = "Formato não permitido. Use JPG, JPEG, PNG ou WebP."
            });
        }

        // ── 3. Validação extra: o Content-Type também é de imagem? ──
        var tiposPermitidos = new[] { "image/jpeg", "image/jpg", "image/png", "image/webp" };
        if (!tiposPermitidos.Contains(file.ContentType.ToLowerInvariant()))
        {
            return BadRequest(new { message = "Tipo de ficheiro não é uma imagem válida." });
        }

        // ── 4. Envia para a Cloudinary ──
        using var stream = file.OpenReadStream();

        var url = await _imageService.UploadAsync(
            stream,
            file.FileName,
            file.ContentType);

        if (string.IsNullOrEmpty(url))
        {
            return StatusCode(500, new
            {
                message = "Falha ao fazer upload da imagem. Tente novamente."
            });
        }

        // ── 5. Devolve o URL público ──
        return Ok(new { url });
    }

}
