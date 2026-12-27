namespace Crm.Application.Common.Files;

// Dosya deposu soyutlaması. Şimdilik yerel disk (Infrastructure/Files/LocalFileStorage); yayında S3/Azure Blob ile
// değiştirilebilir, Application hiç değişmez. Anahtar (key) deponun ürettiği, tahmin edilemeyen bir addır.
public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken ct);
    Task<Stream> OpenReadAsync(string key, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
}
