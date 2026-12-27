using Crm.Domain.Enums;

namespace Crm.Application.Activities;

// PUT /api/activities/{id} — tamamlandı bilgisi burada işaretlenir. Firma değiştirilemez.
public record UpdateActivityRequest(
    int? ContactId,
    int? DealId,
    ActivityType? Type,
    string Subject,
    string? Notes,
    DateTime DueAt,
    bool IsCompleted);
