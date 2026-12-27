using System.Linq.Expressions;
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
    public static readonly Expression<Func<Activity, ActivityResponse>> Projection = a =>
        new ActivityResponse(a.Id, a.Type, a.Subject, a.Notes, a.DueAt, a.IsCompleted, a.CompanyId, a.ContactId, a.DealId, a.CreatedAt);

    // Bellekteki entity için aynı eşleme: alan listesi iki kez yazılmasın diye ifade bir kez derlenir
    private static readonly Func<Activity, ActivityResponse> Map = Projection.Compile();

    public static ActivityResponse FromEntity(Activity a) => Map(a);
}
