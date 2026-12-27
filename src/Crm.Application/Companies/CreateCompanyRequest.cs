namespace Crm.Application.Companies;

// İstemcinin POST /api/companies ile gönderdiği veri (DTO = Data Transfer Object).
// Entity yerine DTO almanın sebebi: istemci Id veya CreatedAt gibi sunucunun yönettiği alanları gönderemez (over-posting),
// ve API sözleşmesi veritabanı modelinden bağımsız değişebilir.
// Doğrulama kuralları CompanyValidators.cs'te (FluentValidation); FluentValidationFilter otomatik çalıştırır.
public record CreateCompanyRequest(
    string Name,
    string? Industry,
    string? TaxNumber,
    string? Phone,
    string? Address);
