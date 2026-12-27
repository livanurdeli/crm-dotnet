namespace Crm.Application.Common.Files;

// Yüklenen dosyanın türünü UZANTIYA veya istemcinin gönderdiği Content-Type'a göre değil, İÇERİĞİN İLK BAYTLARINA
// ("magic bytes", dosya imzası) göre belirleriz. "fatura.pdf" adlı bir .exe, uzantı kontrolünden geçer ama imzadan geçmez.
// Beyaz liste: sadece burada tanımlı türler kabul edilir (kara liste her zaman bir şeyi unutur).
public static class FileTypes
{
    public sealed record FileType(string Extension, string ContentType, byte[] Signature);

    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04];      // "PK..": docx, xlsx, pptx aslında zip arşividir

    public static readonly FileType Pdf = new(".pdf", "application/pdf", "%PDF-"u8.ToArray());
    public static readonly FileType Png = new(".png", "image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
    public static readonly FileType Jpeg = new(".jpg", "image/jpeg", [0xFF, 0xD8, 0xFF]);
    public static readonly FileType Docx = new(".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", Zip);
    public static readonly FileType Xlsx = new(".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Zip);

    // Ek olarak izin verilenler. Uzantı → tür (".jpeg" de JPEG).
    public static readonly IReadOnlyDictionary<string, FileType> Attachments = new Dictionary<string, FileType>(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = Pdf, [".png"] = Png, [".jpg"] = Jpeg, [".jpeg"] = Jpeg, [".docx"] = Docx, [".xlsx"] = Xlsx
    };

    public const int SignatureBytes = 8;

    public static bool Matches(FileType type, ReadOnlySpan<byte> header) =>
        header.Length >= type.Signature.Length && header[..type.Signature.Length].SequenceEqual(type.Signature);

    // Gösterim için güvenli dosya adı: dizin kısmı atılır, kontrol/yol karakterleri temizlenir, uzunluk sınırlanır.
    // Bu ad diske yazılmaz (orada GUID var); sadece Content-Disposition'da ve listede görünür.
    public static string SafeFileName(string? fileName, string extension)
    {
        var name = Path.GetFileNameWithoutExtension(Path.GetFileName((fileName ?? "").Replace('\\', '/')));
        var cleaned = new string(name.Where(c => !char.IsControl(c) && !"/\\:*?\"<>|".Contains(c)).ToArray()).Trim(' ', '.');
        if (cleaned.Length == 0)
            cleaned = "dosya";
        if (cleaned.Length > 150)
            cleaned = cleaned[..150];
        return cleaned + extension.ToLowerInvariant();
    }
}
