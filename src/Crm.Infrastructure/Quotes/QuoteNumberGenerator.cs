using Crm.Application.Quotes;
using Crm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Quotes;

// Neden PostgreSQL SEQUENCE değil? Sequence'ler transaction'a bağlı DEĞİLDİR: rollback olsa da değer harcanır → numarada boşluk.
// Fatura/teklif numaralarında boşluk denetimde soru doğurur. Bu yüzden sayaç normal bir tablo satırı:
//   - INSERT ... ON CONFLICT DO UPDATE tek ifadede "yoksa 1 ile başlat, varsa 1 artır" yapar ve satırı KİLİTLER.
//   - Aynı anda iki teklif oluşturulursa ikincisi, birincinin transaction'ı bitene kadar bu satırda bekler → asla aynı numara çıkmaz.
//   - Teklif kaydı hata alıp rollback olursa artış da geri alınır → boşluk olmaz.
// Bedeli: teklif oluşturma, yıl içinde tek sıraya girer (saniyede yüzlerce teklif kesilmiyorsa sorun değil).
public sealed class QuoteNumberGenerator(CrmDbContext db) : IQuoteNumberGenerator
{
    public async Task<string> NextAsync(int year, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Teklif numarası, teklifi kaydeden transaction içinde alınmalı (yoksa boşluk oluşabilir).");

        // ToListAsync, SingleAsync DEĞİL: LINQ operatörü eklenirse EF sorguyu "SELECT ... FROM (<sql>)" diye sarar,
        // PostgreSQL de INSERT'ü alt sorgu olarak kabul etmez. ToListAsync SQL'i olduğu gibi çalıştırır.
        var rows = await db.Database.SqlQuery<int>($"""
            INSERT INTO quote_number_sequences (year, last_value) VALUES ({year}, 1)
            ON CONFLICT (year) DO UPDATE SET last_value = quote_number_sequences.last_value + 1
            RETURNING last_value AS "Value"
            """).ToListAsync(ct);
        return $"TKL-{year}-{rows.Single():0000}";
    }
}
