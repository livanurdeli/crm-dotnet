using Bogus;
using Crm.Application.Common.Security;
using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Crm.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Crm.Infrastructure.Persistence.Seed;

// Geliştirme ortamı için demo kullanıcılar ve sahte ama gerçekçi veri:
// 5 kullanıcı (admin, müdür, 3 temsilci), 10 firma, 30 kişi, 20 fırsat, 40 aktivite, 8 ürün.
// Sadece Development'ta çalışır (bkz. DatabaseInitializer). Kullanıcılar e-postaya göre, veri "hiç kişi yoksa" eklenir →
// mevcut verine dokunmaz, her açılışta tekrar eklemez. Sıfırdan üretmek için: "dotnet ef database drop" + "update".
public static class DevDataSeeder
{
    // Ekip yapısı: Müdür → Temsilci 1 ve 2. Temsilci 3 ekipsiz (müdür onu GÖREMEZ; kapsam testini anlamlı kılar).
    private static readonly (string Email, string FirstName, string LastName, string Role, bool InTeam)[] DemoUsers =
    [
        ("admin@crm.local",     "Ada",    "Yönetici",  Roles.Admin,        false),
        ("mudur@crm.local",     "Murat",  "Satıcıoğlu", Roles.SalesManager, false),
        ("temsilci1@crm.local", "Tuna",   "Kaya",      Roles.SalesRep,     true),
        ("temsilci2@crm.local", "Ece",    "Demir",     Roles.SalesRep,     true),
        ("temsilci3@crm.local", "Selin",  "Arslan",    Roles.SalesRep,     false)
    ];

    private static readonly string[] Industries =
        ["Tekstil", "Yazılım", "Lojistik", "Gıda", "İnşaat", "Otomotiv", "Sağlık", "Enerji", "Perakende", "Danışmanlık"];

    private static readonly string[] CompanySuffixes = ["A.Ş.", "Ltd. Şti.", "San. ve Tic. A.Ş."];

    // Bogus'un Türkçe dil paketinde şirket ve ürün adları yok (İngilizceye düşüyor: "Licensed Plastic Computer"),
    // bu yüzden onları kendi listelerimizden üretiyoruz.
    private static readonly string[] Products =
        ["CRM Lisansı (Yıllık)", "Kurulum Hizmeti", "Eğitim Paketi", "Teknik Destek (Aylık)",
         "Veri Taşıma Hizmeti", "Özel Raporlama Modülü", "Mobil Uygulama Eklentisi", "Danışmanlık (Saatlik)"];

    private static readonly string[] DealTopics =
        ["CRM kurulumu", "Lisans yenileme", "Yıllık bakım sözleşmesi", "Ek kullanıcı lisansı", "Entegrasyon projesi",
         "Eğitim programı", "Raporlama modülü", "Mobil erişim paketi"];

    private static readonly string[] LostReasons =
        ["Fiyat yüksek bulundu", "Rakip tercih edildi", "Bütçe ertelendi", "İhtiyaç ortadan kalktı"];

    private static readonly string[] Titles =
        ["Genel Müdür", "Satın Alma Müdürü", "Finans Müdürü", "IT Müdürü", "Satış Uzmanı", "Operasyon Sorumlusu"];

    public static async Task SeedAsync(
        CrmDbContext db, UserManager<AppUser> userManager, string demoPassword, ILogger logger, CancellationToken ct = default)
    {
        var users = await SeedUsersAsync(db, userManager, demoPassword, logger, ct);

        if (await db.Contacts.AnyAsync(ct))
            return;

        Randomizer.Seed = new Random(42);   // Sabit tohum: her seferinde AYNI veri üretilir (tekrarlanabilir testler için)
        var now = DateTime.UtcNow;

        // Kayıtların sahipleri: müdür ve üç temsilci (admin'e kayıt vermiyoruz, o zaten her şeyi görür)
        int[] ownerIds = [users["mudur@crm.local"], users["temsilci1@crm.local"],
                          users["temsilci2@crm.local"], users["temsilci3@crm.local"]];

        // Faker<T>: her özellik için bir kural. "tr" = Türkçe isimler, şehirler, telefon biçimi.
        var companies = new Faker<Company>("tr")
            .RuleFor(c => c.Industry, f => f.PickRandom(Industries))   // Kurallar sırayla çalışır: Name, Industry'yi kullanıyor
            .RuleFor(c => c.Name, (f, c) => $"{f.Name.LastName().Trim()} {c.Industry} {f.PickRandom(CompanySuffixes)}")
            .RuleFor(c => c.TaxNumber, f => f.Random.ReplaceNumbers("##########"))   // 10 rastgele rakam
            .RuleFor(c => c.Phone, f => f.Phone.PhoneNumber("0### ### ## ##"))
            .RuleFor(c => c.Address, f => f.Address.FullAddress())
            .RuleFor(c => c.CreatedAt, f => f.Date.Past(1, now))                     // Son 1 yıl içinde
            // Sırayla dağıt (rastgele değil): her kullanıcının mutlaka kaydı olsun → görünürlük testleri anlamlı olsun
            .RuleFor(c => c.OwnerId, f => ownerIds[f.IndexFaker % ownerIds.Length])
            .Generate(10);

        // Kişileri firmalara dağıt. Navigation property ile bağlıyoruz (Company = ...);
        // EF kaydederken önce firmaları ekler, üretilen id'leri kişilerin company_id'sine kendisi yazar.
        var contacts = new Faker<Contact>("tr")
            .RuleFor(c => c.Company, f => f.PickRandom(companies))
            .RuleFor(c => c.FirstName, f => f.Name.FirstName().Trim())   // Bogus tr verisinde sonda boşluklu isimler var
            .RuleFor(c => c.LastName, f => f.Name.LastName().Trim())
            .RuleFor(c => c.Title, f => f.PickRandom(Titles))
            .RuleFor(c => c.Email, (f, c) => f.Internet.Email(c.FirstName, c.LastName, "ornek.com"))
            .RuleFor(c => c.Phone, f => f.Phone.PhoneNumber("05## ### ## ##"))
            .RuleFor(c => c.CreatedAt, f => f.Date.Past(1, now))
            .Generate(30);

        var deals = new Faker<Deal>("tr")
            .RuleFor(d => d.Company, f => f.PickRandom(companies))
            // Muhatap, fırsatın firmasındaki kişilerden biri olmalı (iş kuralı); firmanın kişisi yoksa boş
            .RuleFor(d => d.Contact, (f, d) =>
            {
                var candidates = contacts.Where(c => c.Company == d.Company).ToList();
                return candidates.Count == 0 ? null : f.PickRandom(candidates);
            })
            .RuleFor(d => d.Title, f => f.PickRandom(DealTopics))
            .RuleFor(d => d.Amount, f => Math.Round(f.Random.Decimal(10_000, 2_000_000), 2))
            .RuleFor(d => d.Currency, f => f.Random.WeightedRandom(["TRY", "USD", "EUR"], [0.7f, 0.2f, 0.1f]))
            .RuleFor(d => d.ExpectedCloseDate, f => DateOnly.FromDateTime(f.Date.Soon(120, now)))
            .RuleFor(d => d.CreatedAt, f => f.Date.Past(1, now).ToUniversalTime())
            // Aşama ve sahip entity'de "private set" (kurallar ChangeStage'de). Seed geçmiş veriyi olduğu gibi yazar:
            // kapananlar için kapanış tarihi, kaybedilenler için sebep. Fırsatın sahibi = firmanın sahibi.
            .FinishWith((f, d) =>
            {
                var stage = f.PickRandom<DealStage>();
                var closed = stage is DealStage.Won or DealStage.Lost;
                var closedAt = closed ? d.CreatedAt.AddDays(f.Random.Int(1, 60)) : (DateTime?)null;
                if (closedAt > now) closedAt = now;
                d.SetStateForSeed(stage, closedAt, stage == DealStage.Lost ? f.PickRandom(LostReasons) : null, d.Company.OwnerId);
                d.StageHistory.Add(new DealStageHistory { FromStage = null, ToStage = DealStage.New, ChangedById = d.OwnerId, ChangedAt = d.CreatedAt });
                if (stage != DealStage.New)
                    d.StageHistory.Add(new DealStageHistory { FromStage = DealStage.New, ToStage = stage, ChangedById = d.OwnerId,
                                                              ChangedAt = closedAt ?? d.CreatedAt.AddDays(1), Note = d.LostReason });
            })
            .Generate(20);

        var activities = new Faker<Activity>("tr")
            .RuleFor(a => a.Company, f => f.PickRandom(companies))
            .RuleFor(a => a.Contact, (f, a) =>
            {
                var candidates = contacts.Where(c => c.Company == a.Company).ToList();
                return candidates.Count == 0 || f.Random.Bool(0.2f) ? null : f.PickRandom(candidates);
            })
            .RuleFor(a => a.Deal, (f, a) =>
            {
                var candidates = deals.Where(d => d.Company == a.Company).ToList();
                return candidates.Count == 0 || f.Random.Bool(0.5f) ? null : f.PickRandom(candidates);
            })
            .RuleFor(a => a.Type, f => f.PickRandom<ActivityType>())
            .RuleFor(a => a.Subject, (f, a) => a.Type switch
            {
                ActivityType.Call => "Telefon görüşmesi",
                ActivityType.Meeting => "Tanışma toplantısı",
                ActivityType.Email => "Teklif e-postası",
                _ => "Not"
            })
            .RuleFor(a => a.Notes, f => f.PickRandom<string?>(null, "Fiyat bilgisi istendi.", "Karar verici toplantıya katılacak.",
                                                           "Rakip teklifi var, indirim beklentisi yüksek.", "Demo sonrası geri dönüş bekleniyor."))
            // Geçmiş 30 gün ile gelecek 30 gün arası. ToUniversalTime: Kind=Utc olduğundan emin olmak için (Npgsql şartı)
            .RuleFor(a => a.DueAt, f => f.Date.Between(now.AddDays(-30), now.AddDays(30)).ToUniversalTime())
            .RuleFor(a => a.IsCompleted, (f, a) => a.DueAt < now && f.Random.Bool(0.8f))   // Geçmiştekilerin çoğu tamamlanmış
            .RuleFor(a => a.CreatedAt, now)
            .Generate(40);

        var products = new Faker<Product>("tr")
            .RuleFor(p => p.Name, f => f.IndexFaker < Products.Length ? Products[f.IndexFaker] : f.PickRandom(Products))  // 8 farklı ürün
            .RuleFor(p => p.UnitPrice, f => Math.Round(f.Random.Decimal(100, 50_000), 2))
            .RuleFor(p => p.VatRate, f => f.PickRandom(0m, 1m, 10m, 20m))              // Türkiye'deki KDV oranları
            .RuleFor(p => p.CreatedAt, now)
            .Generate(8);

        // Referans tarih (now) UTC olduğu için Bogus da UTC döndürür; yine de timestamptz için garantiye alıyoruz.
        companies.ForEach(c => c.CreatedAt = c.CreatedAt.ToUniversalTime());
        contacts.ForEach(c => c.CreatedAt = c.CreatedAt.ToUniversalTime());

        db.AddRange(companies);
        db.AddRange(contacts);
        db.AddRange(deals);
        db.AddRange(activities);
        db.AddRange(products);
        await db.SaveChangesAsync(ct);          // Hepsi tek transaction'da: biri hata verirse hiçbiri yazılmaz

        logger.LogInformation(
            "Seed verisi eklendi: {Companies} firma, {Contacts} kişi, {Deals} fırsat, {Activities} aktivite, {Products} ürün",
            companies.Count, contacts.Count, deals.Count, activities.Count, products.Count);
    }

    // Demo kullanıcıları yoksa oluşturur; e-posta → id sözlüğü döner.
    private static async Task<Dictionary<string, int>> SeedUsersAsync(
        CrmDbContext db, UserManager<AppUser> userManager, string password, ILogger logger, CancellationToken ct)
    {
        var result = new Dictionary<string, int>();
        foreach (var (email, firstName, lastName, role, _) in DemoUsers)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, FirstName = firstName, LastName = lastName };
                var created = await userManager.CreateAsync(user, password);
                if (!created.Succeeded)
                    throw new InvalidOperationException(
                        $"Demo kullanıcı oluşturulamadı ({email}): {string.Join(" ", created.Errors.Select(e => e.Description))}");
                await userManager.AddToRoleAsync(user, role);
                logger.LogInformation("Demo kullanıcı oluşturuldu: {Email} ({Role})", email, role);
            }
            result[email] = user.Id;
        }

        // Ekibi kur: InTeam olanların müdürü mudur@crm.local
        var managerId = result["mudur@crm.local"];
        var teamIds = DemoUsers.Where(u => u.InTeam).Select(u => result[u.Email]).ToArray();
        await db.Users.Where(u => teamIds.Contains(u.Id) && u.ManagerId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.ManagerId, managerId), ct);

        return result;
    }
}
