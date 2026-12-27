using Crm.Domain.Common;

namespace Crm.Domain.Entities;

// Firmaya eklenen dosya (sözleşme, teklif onayı...). Dosyanın kendisi veritabanında DEĞİL, dosya deposunda (IFileStorage);
// burada sadece üst bilgisi var. Sunucudaki adı GUID'dir: kullanıcının verdiği ad (../../etc/passwd, x.pdf.exe) hiçbir
// zaman yol olarak kullanılmaz, sadece indirirken gösterilir.
public class CompanyAttachment : AuditableEntity
{
    public int CompanyId { get; set; }
    public string FileName { get; set; } = "";      // Temizlenmiş orijinal ad
    public string ContentType { get; set; } = "";   // İçerikten (magic bytes) tespit edilen tür, istemcinin söylediği değil
    public long SizeBytes { get; set; }
    public string StorageKey { get; set; } = "";
    public string Sha256 { get; set; } = "";        // Bütünlük kontrolü ve aynı dosyanın iki kez yüklendiğini görmek için
}
