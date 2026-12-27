using System.Text.RegularExpressions;
using Crm.Application.Common.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Crm.Infrastructure.Files;

// Dosyaları yerel diskte saklar: {Storage:LocalPath}/2027/01/3f2b...e9.pdf
// Varsayılan klasör uygulamanın "App_Data/uploads"u: web kökünün (wwwroot) dışında, yani URL ile erişilemez.
// Birden fazla sunucuya çıkıldığında (load balancer) yerel disk paylaşılmaz → S3/Azure Blob uygulaması yazılır.
public sealed partial class LocalFileStorage : IFileStorage
{
    private readonly string _root;
    private readonly TimeProvider _clock;

    public LocalFileStorage(IConfiguration configuration, IHostEnvironment environment, TimeProvider clock)
    {
        _clock = clock;
        var configured = configuration["Storage:LocalPath"];
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "uploads")
            : configured);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct)
    {
        if (!ExtensionPattern().IsMatch(extension))
            throw new ArgumentException("Geçersiz uzantı.", nameof(extension));
        var now = _clock.GetUtcNow().UtcDateTime;
        var key = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var path = PathFor(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // FileMode.CreateNew: aynı ad varsa (GUID çakışması, pratikte imkânsız) üzerine YAZMA, hata ver
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(file, ct);
        return key;
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken ct) =>
        Task.FromResult<Stream>(new FileStream(PathFor(key), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        var path = PathFor(key);
        if (File.Exists(path))
            File.Delete(path);
        return Task.CompletedTask;
    }

    // Anahtar sadece bizim ürettiğimiz biçimde olabilir; "../" ile kök dışına çıkmak (path traversal) mümkün değil.
    // Yine de son kontrol: tam yol kökün altında mı?
    private string PathFor(string key)
    {
        if (!KeyPattern().IsMatch(key))
            throw new ArgumentException("Geçersiz dosya anahtarı.", nameof(key));
        var full = Path.GetFullPath(Path.Combine(_root, key));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Geçersiz dosya anahtarı.", nameof(key));
        return full;
    }

    [GeneratedRegex(@"^\d{4}/\d{2}/[0-9a-f]{32}\.[a-z0-9]{1,5}$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"^\.[A-Za-z0-9]{1,5}$")]
    private static partial Regex ExtensionPattern();
}
