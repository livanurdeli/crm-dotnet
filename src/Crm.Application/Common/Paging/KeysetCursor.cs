using System.Globalization;
using System.Text;

namespace Crm.Application.Common.Paging;

// Keyset imleci: son görülen satırın sıralama anahtarı (created_at + id). İstemciye opak (anlamsız görünen) bir
// metin olarak verilir; içeriğine güvenmemesi ve kendisi üretmemesi gerekir. Base64url: URL'de kaçış gerektirmez.
// Neden id de var? Aynı created_at'e sahip iki satır olabilir; (created_at, id) çifti her satırı tekil sıralar.
public readonly record struct KeysetCursor(DateTime CreatedAt, int Id)
{
    public string Encode()
    {
        var raw = $"{CreatedAt.Ticks.ToString(CultureInfo.InvariantCulture)}:{Id.ToString(CultureInfo.InvariantCulture)}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static bool TryDecode(string value, out KeysetCursor cursor)
    {
        cursor = default;
        try
        {
            var base64 = value.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(base64)).Split(':');
            if (parts.Length != 2
                || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                || ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
                return false;
            cursor = new KeysetCursor(new DateTime(ticks, DateTimeKind.Utc), id);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
