using Crm.Domain.Enums;

namespace Crm.Application.Companies;

// GET /api/companies/{id}: firma + kişileri + açık fırsatları, tek istekte.
// OpenDeals sadece kullanıcının görebildiği fırsatları içerir (fırsatın sahibi kapsamdaysa).
public record CompanyDetailResponse(
    int Id,
    string Name,
    string? Industry,
    string? TaxNumber,
    string? Phone,
    string? Address,
    int OwnerId,
    DateTime CreatedAt,
    IReadOnlyList<CompanyContactItem> Contacts,
    IReadOnlyList<CompanyDealItem> OpenDeals);

// Detay içindeki kişi özeti (firma bilgisini tekrar etmeye gerek yok)
public record CompanyContactItem(int Id, string FullName, string? Title, string? Email, string? Phone);

// Detay içindeki fırsat özeti
public record CompanyDealItem(int Id, string Title, decimal Amount, string Currency, DealStage Stage, DateOnly? ExpectedCloseDate, int OwnerId);
