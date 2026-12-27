namespace Crm.Application.Common.Spreadsheets;

// Excel okuma/yazma soyutlaması (gerçeği: Infrastructure/Spreadsheets/ClosedXmlSpreadsheet).
public interface ISpreadsheet
{
    // Başlıklı bir tablo yaz: başlık satırı kalın + sabit (freeze), filtre açık, sütun genişlikleri içeriğe göre.
    byte[] Write(string sheetName, IReadOnlyList<SpreadsheetColumn> columns, IEnumerable<object?[]> rows);

    // İlk sayfanın ilk satırı başlık kabul edilir. Boş satırlar atlanır. Bozuk/Excel olmayan dosyada SpreadsheetFormatException.
    SpreadsheetTable Read(Stream content, int maxRows);
}

// Format: Excel sayı biçimi ("#,##0.00", "dd.mm.yyyy") veya null
public sealed record SpreadsheetColumn(string Header, string? Format = null);

public sealed record SpreadsheetRow(int RowNumber, IReadOnlyList<string?> Cells);

public sealed record SpreadsheetTable(IReadOnlyList<string> Headers, IReadOnlyList<SpreadsheetRow> Rows, bool Truncated)
{
    // Başlığa göre hücre: büyük/küçük harf ve baş/son boşluk önemsiz. Sütun yoksa null.
    public string? Get(SpreadsheetRow row, string header)
    {
        var index = -1;
        for (var i = 0; i < Headers.Count; i++)
            if (string.Equals(Headers[i].Trim(), header, StringComparison.OrdinalIgnoreCase)) { index = i; break; }
        if (index < 0 || index >= row.Cells.Count)
            return null;
        var value = row.Cells[index]?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public bool HasColumn(string header) => Headers.Any(h => string.Equals(h.Trim(), header, StringComparison.OrdinalIgnoreCase));
}

public sealed class SpreadsheetFormatException(string message, Exception? inner = null) : Exception(message, inner);
