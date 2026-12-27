namespace Crm.Application.Deals;

// POST /api/deals — yeni fırsat her zaman "New" aşamasında başlar, bu yüzden Stage alınmaz.
public record CreateDealRequest(
    int CompanyId,
    int? ContactId,             // Opsiyonel; verilirse aynı firmanın kişisi olmalı
    string Title,
    decimal Amount,
    string? Currency,           // Boşsa TRY
    DateOnly? ExpectedCloseDate);
