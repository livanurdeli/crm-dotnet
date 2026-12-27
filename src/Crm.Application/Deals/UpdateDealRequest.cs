using Crm.Domain.Enums;

namespace Crm.Application.Deals;

// PUT /api/deals/{id} — başlık, tutar, kişi, tarih. Firma değiştirilemez.
// Aşama artık burada DEĞİL: PATCH /api/deals/{id}/stage ile, kurallardan geçerek değişir (Adım 9).
// Version zorunlu: GET ile okuduğun sürüm. Arada başkası kaydetmişse 409 döner ve değişikliğin üzerine yazılmaz.
public record UpdateDealRequest(
    int? ContactId,
    string Title,
    decimal Amount,
    string? Currency,
    DateOnly? ExpectedCloseDate,
    uint? Version);

// PATCH /api/deals/{id}/stage  { "stage": "Lost", "lostReason": "Fiyat yüksek bulundu", "version": 123 }
public record ChangeDealStageRequest(DealStage? Stage, string? LostReason, uint? Version);
