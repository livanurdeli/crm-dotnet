namespace Crm.Domain.Enums;

public enum ImportStatus
{
    Queued,         // Dosya alındı, sırada
    Processing,     // Arka planda işleniyor
    Completed,      // Bitti (bazı satırlar hatalı olabilir: FailedRows)
    Failed          // Dosya hiç işlenemedi (bozuk dosya, eksik başlık...)
}
