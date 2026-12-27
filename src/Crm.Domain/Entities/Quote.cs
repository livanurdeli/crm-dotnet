using Crm.Domain.Common;
using Crm.Domain.Enums;
using Crm.Domain.Events;

namespace Crm.Domain.Entities;

// Teklif: bir fırsat için müşteriye gönderilen fiyat belgesi. Numara (TKL-2027-0001) yıl içinde boşluksuz artar.
// Durum geçişleri ve tutar hesapları burada: Application sadece yükler, çağırır, kaydeder (Adım 15'te birim testli).
public class Quote : SoftDeletableEntity
{
    public string Number { get; private set; } = "";
    public int DealId { get; private set; }
    public Deal Deal { get; set; } = null!;
    public int? ContactId { get; set; }          // Teklifin muhatabı (e-postanın gideceği kişi)
    public Contact? Contact { get; set; }
    public QuoteStatus Status { get; private set; } = QuoteStatus.Draft;
    public string Currency { get; private set; } = "TRY";
    public DateOnly IssueDate { get; private set; }
    public DateOnly ValidUntil { get; set; }
    public string? Notes { get; set; }

    public decimal Subtotal { get; private set; }      // İskonto öncesi, KDV hariç
    public decimal DiscountTotal { get; private set; }
    public decimal NetTotal { get; private set; }      // İskontolu, KDV hariç (fırsatın tutarı olur)
    public decimal VatTotal { get; private set; }
    public decimal GrandTotal { get; private set; }    // Ödenecek: KDV dahil

    public DateTime? SentAt { get; private set; }
    public DateTime? RespondedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public uint Version { get; set; }                  // Concurrency (xmin), fırsattaki gibi

    public List<QuoteItem> Items { get; private set; } = [];

    public static Quote Create(string number, int dealId, int? contactId, string currency,
                               DateOnly issueDate, DateOnly validUntil, string? notes, IEnumerable<QuoteItem> items)
    {
        var quote = new Quote
        {
            Number = number, DealId = dealId, ContactId = contactId, Currency = currency,
            IssueDate = issueDate, ValidUntil = validUntil, Notes = notes
        };
        quote.SetItems(items);
        return quote;
    }

    // Sadece taslak düzenlenebilir: gönderilmiş teklif müşterinin elindeki belgedir; değişecekse yeni teklif açılır.
    public DomainError? Update(int? contactId, DateOnly validUntil, string? notes, IEnumerable<QuoteItem> items)
    {
        if (Status != QuoteStatus.Draft)
            return new DomainError("Sadece taslak teklifler düzenlenebilir; gönderilmiş teklif için yeni teklif oluşturun.");
        ContactId = contactId;
        ValidUntil = validUntil;
        Notes = notes;
        Items.Clear();
        SetItems(items);
        return null;
    }

    public DomainError? MarkSent(DateTime now)
    {
        if (Status is not (QuoteStatus.Draft or QuoteStatus.Sent))  // Tekrar gönderim (hatırlatma) serbest
            return new DomainError($"'{Status}' durumundaki teklif gönderilemez.");
        if (Items.Count == 0)
            return new DomainError("Kalemi olmayan teklif gönderilemez.");
        Status = QuoteStatus.Sent;
        SentAt = now;
        return null;
    }

    public DomainError? Accept(int acceptedById, DateOnly today, DateTime now)
    {
        if (Status != QuoteStatus.Sent)
            return new DomainError("Sadece gönderilmiş teklif kabul edilebilir.");
        if (today > ValidUntil)
            return new DomainError($"Teklifin geçerlilik süresi {ValidUntil:dd.MM.yyyy} tarihinde doldu.");
        Status = QuoteStatus.Accepted;
        RespondedAt = now;
        Raise(new QuoteAcceptedEvent(Id, DealId, NetTotal, Currency, acceptedById, now));
        return null;
    }

    public DomainError? Reject(string? reason, DateTime now)
    {
        if (Status != QuoteStatus.Sent)
            return new DomainError("Sadece gönderilmiş teklif reddedilebilir.");
        Status = QuoteStatus.Rejected;
        RespondedAt = now;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return null;
    }

    // KDV oranına göre döküm (belgede "KDV %20: 1.234,00" satırları)
    public IReadOnlyList<(decimal Rate, decimal Base, decimal Vat)> VatBreakdown() =>
        Items.GroupBy(i => i.VatRate)
             .OrderBy(g => g.Key)
             .Select(g => (g.Key, g.Sum(i => i.LineNet), g.Sum(i => i.LineVat)))
             .ToList();

    private void SetItems(IEnumerable<QuoteItem> items)
    {
        var lineNo = 1;
        foreach (var item in items)
        {
            item.LineNo = lineNo++;
            item.Calculate();
            Items.Add(item);
        }
        Recalculate();
    }

    public void Recalculate()
    {
        Subtotal = Items.Sum(i => i.LineGross);
        DiscountTotal = Items.Sum(i => i.LineDiscount);
        NetTotal = Items.Sum(i => i.LineNet);
        VatTotal = Items.Sum(i => i.LineVat);
        GrandTotal = NetTotal + VatTotal;
    }
}
