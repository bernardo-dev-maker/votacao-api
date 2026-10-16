using System;
namespace VotingSystem.Application.Interfaces;

public interface IImageService
{
    /// <summary>
    /// Faz upload de uma imagem para o serviço externo (Cloudinary).
    /// Retorna o URL público da imagem guardada, ou null se falhar.
    /// </summary>
    Task<string?> UploadAsync(Stream fileStream, string fileName, string contentType);
}