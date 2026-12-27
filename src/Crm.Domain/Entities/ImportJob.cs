using Crm.Domain.Enums;

namespace Crm.Domain.Entities;

// Bir Excel içe aktarma işinin kaydı: kullanıcı dosyayı yükler (202 Accepted + bu kaydın id'si), iş arka planda
// (Hangfire) çalışır, kullanıcı durumu buradan izler. Satır hataları "Errors" içinde (jsonb) saklanır.
public class ImportJob
{
    public const int MaxStoredErrors = 1000;    // 50.000 hatalı satırlık dosya, 50.000 hatalık JSON üretmesin

    public int Id { get; set; }
    public string Kind { get; set; } = "companies";
    public string FileName { get; set; } = "";      // Kullanıcının dosya adı (sadece gösterim için)
    public string StorageKey { get; set; } = "";    // Sunucuda saklanan dosyanın anahtarı (IFileStorage)
    public bool DryRun { get; set; }                // true: sadece doğrula, hiçbir şey kaydetme
    public ImportStatus Status { get; set; } = ImportStatus.Queued;
    public int TotalRows { get; set; }
    public int SucceededRows { get; set; }
    public int FailedRows { get; set; }
    public int CreatedContacts { get; set; }
    public List<ImportRowError> Errors { get; set; } = [];
    public string? FailureReason { get; set; }
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public void AddError(int row, string column, string message)
    {
        if (Errors.Count < MaxStoredErrors)
            Errors.Add(new ImportRowError(row, column, message));
    }
}

// Row: Excel'deki satır numarası (başlık 1. satır, ilk veri 2. satır) → kullanıcı dosyada doğrudan bulur
public sealed record ImportRowError(int Row, string Column, string Message);
