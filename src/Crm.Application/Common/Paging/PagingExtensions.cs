using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Common.Paging;

public static class PagingExtensions
{
    // Offset pagination: iki SQL çalışır.
    //   1) SELECT count(*) FROM ... WHERE <filtreler>          → toplam kayıt
    //   2) SELECT ... WHERE <filtreler> ORDER BY ... LIMIT @take OFFSET @skip
    // Sıralama (OrderBy) bu metottan ÖNCE verilmeli: sırasız LIMIT/OFFSET her çağrıda farklı satırlar döndürebilir.
    // Dezavantaj: OFFSET 50000 dendiğinde veritabanı 50.000 satırı yine okuyup atar; derin sayfalar yavaşlar
    // (bkz. README Adım 8: offset vs keyset ölçümü).
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PageQuery paging, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = total == 0 || paging.Skip >= total
            ? []                                     // Boş sayfa için ikinci sorguya gerek yok
            : await query.Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct);
        return new PagedResult<T>(items, paging.Page, paging.PageSize, total);
    }
}
