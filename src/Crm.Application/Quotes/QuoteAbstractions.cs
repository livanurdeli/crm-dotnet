namespace Crm.Application.Quotes;

// Yıl içinde boşluksuz teklif numarası: TKL-2027-0001, TKL-2027-0002...
// Gerçeği Infrastructure'da (tek satırlık atomik "INSERT ... ON CONFLICT DO UPDATE ... RETURNING").
// Teklifi oluşturan transaction'ın İÇİNDE çağrılmalı: teklif kaydı geri alınırsa numara artışı da geri alınır (boşluk olmaz).
public interface IQuoteNumberGenerator
{
    Task<string> NextAsync(int year, CancellationToken ct);
}

// QuoteResponse → PDF baytları. Gerçeği Infrastructure'da (QuestPDF). Satıcı (bizim firma) bilgisi ayarlardan gelir.
public interface IQuotePdfRenderer
{
    byte[] Render(QuoteResponse quote);
}
