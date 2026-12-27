using Crm.Domain.Common;

namespace Crm.Application.Common.Security;

public static class QueryableSecurityExtensions
{
    // Listeleri kullanıcının kapsamına göre filtreler. EF bunu SQL'e çevirir:
    //   Admin  → filtre YOK
    //   Diğer  → WHERE owner_id = ANY (@ownerIds)
    // Adım 8'de değişti: önceden "WHERE @all OR owner_id = ANY(...)" üretiyorduk. Parametreli OR koşulu
    // PostgreSQL'in plan seçimini zorlaştırır (generic plan'da index kullanamayabilir); koşulu C#'ta kurmak SQL'i sadeleştirir.
    public static IQueryable<T> VisibleTo<T>(this IQueryable<T> query, AccessScope scope)
        where T : class, IHasOwner
    {
        if (scope.All)
            return query;
        var ownerIds = scope.OwnerIds;      // Yerel değişkene alıyoruz: EF bunu SQL parametresi yapar
        return query.Where(e => ownerIds.Contains(e.OwnerId));
    }
}
