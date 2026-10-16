// ============================================================
// SERVIÇO: Cloudinary Image Service
// ------------------------------------------------------------
// Implementação de IImageService usando o SDK oficial da
// Cloudinary. Faz upload de ficheiros de imagem e devolve
// o URL público (CDN) pronto para gravar no banco.
// ============================================================

using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

namespace VotingSystem.Infraestructure.Services;

public class CloudinaryImageService : IImageService
{
    private readonly Cloudinary _cloudinary;
    private readonly ILogger<CloudinaryImageService> _logger;

    public CloudinaryImageService(
        IOptions<CloudinarySettings> settings,
        ILogger<CloudinaryImageService> logger)
    {
        var cfg = settings.Value;
        _logger = logger;

        // Validação defensiva: se as credenciais não vierem do appsettings, avisa cedo
        if (string.IsNullOrWhiteSpace(cfg.CloudName) ||
            string.IsNullOrWhiteSpace(cfg.ApiKey) ||
            string.IsNullOrWhiteSpace(cfg.ApiSecret))
        {
            throw new InvalidOperationException(
                "As credenciais da Cloudinary não foram configuradas no appsettings.json.");
        }

        var account = new Account(cfg.CloudName, cfg.ApiKey, cfg.ApiSecret);
        _cloudinary = new Cloudinary(account);
    }

    public async Task<string?> UploadAsync(
        Stream fileStream,
        string fileName,
        string contentType)
    {
        try
        {
            // Cloudinary espera saber o "tipo" do upload.
            // "auto" deteta automaticamente a partir da extensão.
            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(fileName, fileStream),

                // Pasta onde as fotos ficam organizadas na Cloudinary
                Folder = "rrpl/gladiators",

                // Sobrescreve se já existir um ficheiro com o mesmo public_id
                Overwrite = true,

                // Transformações automáticas para otimizar a imagem:
                // - reduz para caber em 800x800
                // - converte para formato ideal (WebP quando possível)
                Transformation = new Transformation()
                    .Width(800).Height(800).Crop("limit")
                    .Quality("auto")
                    .FetchFormat("auto"),
            };

            var result = await _cloudinary.UploadAsync(uploadParams);

            if (result.Error != null)
            {
                _logger.LogError(
                    "Erro ao fazer upload para Cloudinary: {Error}",
                    result.Error.Message);
                return null;
            }

            // SecureUrl = versão HTTPS (recomendada para produção)
            _logger.LogInformation(
                "Upload Cloudinary OK: {Url}",
                result.SecureUrl);

            return result.SecureUrl?.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao fazer upload da imagem {FileName}", fileName);
            return null;
        }
    }
}