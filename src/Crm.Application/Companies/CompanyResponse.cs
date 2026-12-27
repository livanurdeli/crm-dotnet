using Crm.Domain.Entities;

namespace Crm.Application.Companies;

// API'nin dışarı döndürdüğü firma bilgisi. Entity'yi doğrudan dönmüyoruz:
// entity'deki navigation property'ler (Contacts, Deals...) API'ye sızmasın ve döngüsel referans oluşmasın
// (Company → Contacts → Company → ... JSON serileştirici sonsuza gider).
public record CompanyResponse(
    int Id,
    string Name,
    string? Industry,
    string? TaxNumber,
    string? Phone,
    string? Address,
    int OwnerId,
    DateTime CreatedAt)
{
    // Elle mapping: Entity → DTO eşlemesi tek yerde. (Mapster gibi kütüphane yerine elle yazmak:
    // ne olduğu açıkça görünür, derleyici alan eksikliğini yakalar, sihir yok.)
    public static CompanyResponse FromEntity(Company c) =>
        new(c.Id, c.Name, c.Industry, c.TaxNumber, c.Phone, c.Address, c.OwnerId, c.CreatedAt);
}
