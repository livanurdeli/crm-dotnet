using System.Security.Cryptography;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Files;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Attachments;

public record AttachmentResponse(int Id, string FileName, string ContentType, long SizeBytes, string Sha256, int? UploadedBy, DateTime UploadedAt);
public sealed record AttachmentDownload(Stream Content, string ContentType, string FileName);

public interface IAttachmentService
{
    Task<Result<IReadOnlyList<AttachmentResponse>>> ListAsync(int companyId, CancellationToken ct);
    Task<Result<AttachmentResponse>> UploadAsync(int companyId, Stream content, string? fileName, long length, CancellationToken ct);
    Task<Result<AttachmentDownload>> DownloadAsync(int companyId, int id, CancellationToken ct);
    Task<Result> DeleteAsync(int companyId, int id, CancellationToken ct);
}

// Firma ekleri. Güvenlik kontrolleri sırayla:
//   1) Boyut (10 MB) — controller'daki [RequestSizeLimit] gövdeyi daha okunmadan keser, burada bir kez daha.
//   2) Uzantı beyaz listede mi (FileTypes.Attachments)?
//   3) İçerik o uzantının imzasıyla başlıyor mu (magic bytes)? Content-Type başlığına HİÇ güvenilmez.
//   4) Diske GUID adla, web kökü (wwwroot) DIŞINA yazılır → dosya URL ile doğrudan çağrılamaz, çalıştırılamaz.
//   5) İndirme yetki kontrolünden geçer ve "attachment" olarak verilir (tarayıcı sayfada açıp script çalıştırmaz).
// Yayında eklenebilecekler: antivirüs taraması (ClamAV), firma başına kota.
public sealed class AttachmentService(
    IAppDbContext db, IResourceAuthorizer authorizer, IFileStorage storage) : IAttachmentService
{
    public const long MaxBytes = 10 * 1024 * 1024;

    public async Task<Result<IReadOnlyList<AttachmentResponse>>> ListAsync(int companyId, CancellationToken ct)
    {
        if (await CheckCompanyAsync(companyId, ct) is { } error)
            return error;
        var list = await db.CompanyAttachments.AsNoTracking().Where(a => a.CompanyId == companyId)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AttachmentResponse(a.Id, a.FileName, a.ContentType, a.SizeBytes, a.Sha256, a.CreatedBy, a.CreatedAt))
            .ToListAsync(ct);
        return list;
    }

    public async Task<Result<AttachmentResponse>> UploadAsync(int companyId, Stream content, string? fileName, long length, CancellationToken ct)
    {
        if (await CheckCompanyAsync(companyId, ct) is { } error)
            return error;
        if (length <= 0)
            return Error.BusinessRule("Dosya boş.");
        if (length > MaxBytes)
            return Error.BusinessRule($"Dosya en fazla {MaxBytes / 1024 / 1024} MB olabilir.");

        var extension = Path.GetExtension(fileName ?? "");
        if (!FileTypes.Attachments.TryGetValue(extension, out var type))
            return Error.BusinessRule($"İzin verilen türler: {string.Join(", ", FileTypes.Attachments.Keys)}.");

        var header = new byte[FileTypes.SignatureBytes];
        var read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        if (!FileTypes.Matches(type, header.AsSpan(0, read)))
            return Error.BusinessRule($"Dosya içeriği '{extension}' türüyle uyuşmuyor.");

        content.Position = 0;
        var sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(content, ct));
        content.Position = 0;
        var key = await storage.SaveAsync(content, type.Extension, ct);

        var attachment = new CompanyAttachment
        {
            CompanyId = companyId,
            FileName = FileTypes.SafeFileName(fileName, extension),
            ContentType = type.ContentType,
            SizeBytes = length,
            StorageKey = key,
            Sha256 = sha256
        };
        db.CompanyAttachments.Add(attachment);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(key, CancellationToken.None);     // Kayıt yazılamadıysa yetim dosya bırakma
            throw;
        }
        return new AttachmentResponse(attachment.Id, attachment.FileName, attachment.ContentType, attachment.SizeBytes,
                                      attachment.Sha256, attachment.CreatedBy, attachment.CreatedAt);
    }

    public async Task<Result<AttachmentDownload>> DownloadAsync(int companyId, int id, CancellationToken ct)
    {
        if (await CheckCompanyAsync(companyId, ct) is { } error)
            return error;
        var attachment = await db.CompanyAttachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.CompanyId == companyId, ct);
        if (attachment is null)
            return Error.NotFound("Ek", id);
        return new AttachmentDownload(await storage.OpenReadAsync(attachment.StorageKey, ct), attachment.ContentType, attachment.FileName);
    }

    public async Task<Result> DeleteAsync(int companyId, int id, CancellationToken ct)
    {
        if (await CheckCompanyAsync(companyId, ct) is { } error)
            return error;
        var attachment = await db.CompanyAttachments.FirstOrDefaultAsync(a => a.Id == id && a.CompanyId == companyId, ct);
        if (attachment is null)
            return Error.NotFound("Ek", id);
        db.CompanyAttachments.Remove(attachment);
        await db.SaveChangesAsync(ct);                  // Önce kayıt (audit log'a "Deleted" düşer), sonra dosya
        await storage.DeleteAsync(attachment.StorageKey, ct);
        return Result.Success();
    }

    // Firma var mı (silinmiş değil) ve erişimim var mı? Ek yetkisi firmanın yetkisidir.
    private async Task<Error?> CheckCompanyAsync(int companyId, CancellationToken ct)
    {
        var ownerId = await db.Companies.Where(c => c.Id == companyId).Select(c => (int?)c.OwnerId).FirstOrDefaultAsync(ct);
        if (ownerId is null)
            return Error.NotFound("Firma", companyId);
        return await authorizer.CanAccessAsync(ownerId.Value, ct) ? null : Error.Forbidden();
    }
}
