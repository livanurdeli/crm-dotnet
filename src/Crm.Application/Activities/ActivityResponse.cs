using Crm.Domain.Entities;
using Crm.Domain.Enums;

namespace Crm.Application.Activities;

public record ActivityResponse(
    int Id,
    ActivityType Type,
    string Subject,
    string? Notes,
    DateTime DueAt,
    bool IsCompleted,
    int CompanyId,
    int? ContactId,
    int? DealId,
    DateTime CreatedAt)
{
    // SQL'e çevrilebilen hâli (listelerde sadece gereken kolonlar seçilir)
    public static readonly System.Linq.Expressions.Expression<Func<Activity, ActivityResponse>> Projection = a =>
        new ActivityResponse(a.Id, a.Type, a.Subject, a.Notes, a.DueAt, a.IsCompleted, a.CompanyId, a.ContactId, a.DealId, a.CreatedAt);

    public static ActivityResponse FromEntity(Activity a) =>
        new(a.Id, a.Type, a.Subject, a.Notes, a.DueAt, a.IsCompleted, a.CompanyId, a.ContactId, a.DealId, a.CreatedAt);
}
