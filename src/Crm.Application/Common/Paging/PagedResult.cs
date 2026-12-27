namespace Crm.Application.Common.Paging;

// Sayfalı liste yanıtı (offset pagination). Tüm listeler aynı biçimde döner:
// { "items": [...], "page": 2, "pageSize": 20, "totalCount": 1234, "totalPages": 62, ... }
// İstemci toplam sayıyı bildiği için "Sayfa 2 / 62" gösterebilir ve istediği sayfaya atlayabilir.
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}

// Keyset (cursor) pagination yanıtı: toplam sayı ve sayfa numarası YOK, sadece "sonrakini getir" imleci.
// Sonsuz kaydırma (infinite scroll) ve çok büyük tablolar için: sayfa ne kadar derin olursa olsun hızı aynı kalır.
// NextCursor null ise son sayfadasın.
public sealed record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor);
