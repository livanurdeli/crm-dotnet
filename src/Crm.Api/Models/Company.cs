namespace Crm.Api.Models;                       // Bu sınıfın bulunduğu isim alanı (klasör yapısıyla aynı tutulur)

// Company = CRM'deki "Firma" kaydı. Şimdilik sadece bellekte tutulan basit bir sınıf.
public class Company
{
    public int Id { get; set; }                 // Benzersiz kimlik; sunucu tarafından atanır, istemci göndermez
    public string Name { get; set; } = "";      // Firma adı; null olmasın diye boş string ile başlatıyoruz
    public string? Industry { get; set; }       // Sektör; "?" = boş bırakılabilir (nullable)
    public string? Phone { get; set; }          // Telefon; boş bırakılabilir
    public DateTime CreatedAt { get; set; }     // Kaydın oluşturulma zamanı (UTC); sunucu doldurur
}
