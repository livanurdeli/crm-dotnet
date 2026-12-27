using Crm.Domain.Enums;

namespace Crm.Application.Activities;

// POST /api/activities — yeni aktivite tamamlanmamış başlar.
public record CreateActivityRequest(
    int CompanyId,
    int? ContactId,             // Opsiyonel; verilirse aynı firmanın kişisi olmalı
    int? DealId,                // Opsiyonel; verilirse aynı firmanın fırsatı olmalı
    ActivityType? Type,
    string Subject,
    string? Notes,
    DateTime DueAt);            // Saat dilimiyle gönderilmeli: "2027-01-10T09:00:00Z" veya "...+03:00"
