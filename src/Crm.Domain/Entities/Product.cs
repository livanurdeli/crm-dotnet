using Crm.Domain.Common;

namespace Crm.Domain.Entities;

// Product = Satılan ürün/hizmet. Teklif kalemleri (QuoteItem.ProductId) katalogdan seçildiyse buna bağlanır.
public class Product : AuditableEntity
{
    public string Name { get; set; } = "";
    public decimal UnitPrice { get; set; }      // KDV hariç birim fiyat, decimal(18,2)
    public decimal VatRate { get; set; }        // KDV oranı yüzde olarak: 20 = %20, decimal(5,2)
}
