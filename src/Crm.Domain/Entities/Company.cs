using Crm.Domain.Common;

namespace Crm.Domain.Entities;

// Company = CRM'deki "Firma" kaydı (entity): veritabanındaki "companies" tablosunun bir satırı.
// API'ye doğrudan açılmaz; dışarıyla Application/Companies altındaki DTO'lar konuşur.
public class Company : SoftDeletableEntity, IHasOwner
{
    public string Name { get; set; } = "";      // Firma adı; null olmasın diye boş string ile başlatıyoruz
    public string? Industry { get; set; }       // Sektör; "?" = boş bırakılabilir (nullable)
    public string? TaxNumber { get; set; }      // Vergi numarası (10 hane); doluysa benzersiz olmalı
    public string? Phone { get; set; }          // Telefon; boş bırakılabilir
    public string? Address { get; set; }        // Açık adres

    // Firmanın sahibi olan kullanıcı (satış temsilcisi). Domain kullanıcı sınıfını (Identity) bilmez, sadece id'yi tutar;
    // foreign key Infrastructure'da (CompanyConfiguration) users tablosuna bağlanır.
    public int OwnerId { get; set; }

    // Navigation property'ler: 1-N ilişkinin "N" tarafı. Bir firmanın birden çok kişisi, fırsatı ve aktivitesi olur.
    // Veritabanında kolon DEĞİLDİR; EF bunları karşı tablodaki foreign key (company_id) üzerinden doldurur.
    public List<Contact> Contacts { get; set; } = [];
    public List<Deal> Deals { get; set; } = [];
    public List<Activity> Activities { get; set; } = [];
}
