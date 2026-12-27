using Crm.Domain.Common;

namespace Crm.Domain.Entities;

// Product = Satılan ürün/hizmet. Şimdilik bağımsız; Adım 13'te teklif kalemleri (QuoteItem) buna bağlanacak.
public class Product : AuditableEntity
{
    public string Name { get; set; } = "";
    public decimal UnitPrice { get; set; }      // KDV hariç birim fiyat, decimal(18,2)
    public decimal VatRate { get; set; }        // KDV oranı yüzde olarak: 20 = %20, decimal(5,2)
}
