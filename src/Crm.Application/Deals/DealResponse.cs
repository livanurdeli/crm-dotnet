using System.Linq.Expressions;
using Crm.Domain.Entities;
using Crm.Domain.Enums;

namespace Crm.Application.Deals;

// Version: optimistic concurrency için. İstemci düzenlerken bu değeri saklar ve PUT/PATCH ile geri gönderir;
// arada başkası kaydı değiştirdiyse sürüm tutmaz → 409 Conflict.
public record DealResponse(
    int Id,
    string Title,
    decimal Amount,
    string Currency,
    DealStage Stage,
    string? LostReason,
    DateTime? ClosedAt,
    DateOnly? ExpectedCloseDate,
    bool IsOverdue,
    int CompanyId,
    string CompanyName,
    int? ContactId,
    string? ContactName,
    int OwnerId,
    DateTime CreatedAt,
    uint Version)
{
    // Contact opsiyonel: SQL'de LEFT JOIN olur, kişi yoksa ContactName null döner.
    public static readonly Expression<Func<Deal, DealResponse>> Projection = d =>
        new DealResponse(d.Id, d.Title, d.Amount, d.Currency, d.Stage, d.LostReason, d.ClosedAt, d.ExpectedCloseDate, d.IsOverdue,
                         d.CompanyId, d.Company.Name,
                         d.ContactId, d.Contact == null ? null : d.Contact.FirstName + " " + d.Contact.LastName,
                         d.OwnerId, d.CreatedAt, d.Version);
}

// GET /api/deals/{id}/history
public record DealStageHistoryResponse(DealStage? FromStage, DealStage ToStage, string? Note, int ChangedById, DateTime ChangedAt);
