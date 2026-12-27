using ClosedXML.Excel;
using Crm.Application.Common.Spreadsheets;

namespace Crm.Infrastructure.Spreadsheets;

// ClosedXML: .xlsx (Open XML) dosyalarını Excel kurulu olmadan okur/yazar. MIT lisanslı.
// Not: tüm çalışma kitabını bellekte tutar (50.000 satır × 10 sütun ≈ birkaç yüz MB'a kadar çıkabilir).
// Çok büyük dosyalar için akış (streaming) yazan bir kütüphane (ör. Open XML SDK'nın SAX tarzı API'si) gerekir.
public sealed class ClosedXmlSpreadsheet : ISpreadsheet
{
    public byte[] Write(string sheetName, IReadOnlyList<SpreadsheetColumn> columns, IEnumerable<object?[]> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);

        for (var c = 0; c < columns.Count; c++)
        {
            var cell = sheet.Cell(1, c + 1);
            cell.Value = columns[c].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#DDEBF7");
        }

        var r = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < row.Length && c < columns.Count; c++)
            {
                var cell = sheet.Cell(r, c + 1);
                cell.Value = row[c] switch
                {
                    null => Blank.Value,
                    string s => s,          // Metin olarak yaz: "0012345" baştaki sıfırlarını kaybetmesin
                    int i => i,
                    long l => l,
                    decimal d => d,
                    double d => d,
                    DateTime dt => dt,
                    DateOnly d => d.ToDateTime(TimeOnly.MinValue),
                    bool b => b,
                    var other => other.ToString()
                };
                if (row[c] is string)
                    cell.Style.NumberFormat.Format = "@";       // Vergi no / telefon Excel'de sayıya dönmesin
                else if (columns[c].Format is { } format)
                    cell.Style.NumberFormat.Format = format;
            }
            r++;
        }

        sheet.SheetView.FreezeRows(1);                          // Kaydırınca başlık görünür kalsın
        var used = sheet.Range(1, 1, Math.Max(r - 1, 1), columns.Count);
        used.SetAutoFilter();
        // AdjustToContents her hücreyi ölçer: büyük dosyada yavaş. İlk 500 satıra bakmak genişlik için yeterli.
        sheet.Columns(1, columns.Count).AdjustToContents(1, Math.Min(r - 1, 500));
        foreach (var column in sheet.Columns(1, columns.Count))
            if (column.Width > 60) column.Width = 60;

        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    public SpreadsheetTable Read(Stream content, int maxRows)
    {
        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(content);
        }
        catch (Exception ex)        // Bozuk zip, şifreli dosya, farklı format: ClosedXML'in fırlattığı türler çeşitli
        {
            throw new SpreadsheetFormatException("Dosya okunamadı: geçerli, şifresiz bir .xlsx dosyası olmalı.", ex);
        }
        using (workbook)
        {
            var sheet = workbook.Worksheets.FirstOrDefault() ?? throw new SpreadsheetFormatException("Dosyada sayfa yok.");
            var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
            if (lastRow < 1 || lastColumn < 1)
                throw new SpreadsheetFormatException("Dosya boş.");
            lastColumn = Math.Min(lastColumn, 50);

            var headers = Enumerable.Range(1, lastColumn).Select(c => sheet.Cell(1, c).GetFormattedString().Trim()).ToList();
            var rows = new List<SpreadsheetRow>();
            var truncated = false;
            for (var r = 2; r <= lastRow; r++)
            {
                var cells = new string?[lastColumn];
                var empty = true;
                for (var c = 1; c <= lastColumn; c++)
                {
                    var cell = sheet.Cell(r, c);
                    // Sayı hücresi: 1234567890 Excel'de double; "1.23456789E9" olmasın diye tam sayıyı yuvarlamadan yaz
                    var text = cell.DataType == XLDataType.Number && cell.GetDouble() is var d && d == Math.Floor(d) && Math.Abs(d) < 1e15
                        ? ((long)d).ToString()
                        : cell.GetFormattedString();
                    if (!string.IsNullOrWhiteSpace(text)) empty = false;
                    cells[c - 1] = text;
                }
                if (empty)
                    continue;                                   // Arada boş satırlar olabilir
                if (rows.Count == maxRows)
                {
                    truncated = true;
                    break;
                }
                rows.Add(new SpreadsheetRow(r, cells));
            }
            return new SpreadsheetTable(headers, rows, truncated);
        }
    }
}
