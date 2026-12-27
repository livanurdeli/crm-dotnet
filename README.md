# crm-dotnet

ASP.NET Core (.NET 10) ile adım adım geliştirilen bir CRM (Müşteri İlişkileri Yönetimi) API'si.
Yol haritası: [`CRM-Yol-Haritasi.md`](CRM-Yol-Haritasi.md)

## Gereksinimler

- .NET 10 SDK (`dotnet --version` → 10.0.x)
- Docker Desktop (PostgreSQL için)
- EF Core CLI: `dotnet tool install -g dotnet-ef --version "10.*"`

## Çalıştırma

```bash
cp .env.example .env                 # şifreyi düzenle
docker compose up -d                 # PostgreSQL'i localhost:5433'te başlatır

# Connection string'i User Secrets'a koy (git'e girmez):
dotnet user-secrets set "ConnectionStrings:Crm" \
  "Host=localhost;Port=5433;Database=crm;Username=crm;Password=<.env'deki şifre>" \
  --project src/Crm.Api

# JWT imzalama anahtarı (en az 32 karakter, rastgele; git'e girmez):
dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)" --project src/Crm.Api

# Tabloları oluştur (migration'lar Infrastructure projesinde, ayarlar Api projesinden okunur):
dotnet ef database update --project src/Crm.Infrastructure --startup-project src/Crm.Api
dotnet run --project src/Crm.Api                  # http://localhost:5018
```

Yeni migration eklemek:

```bash
dotnet ef migrations add <Ad> --project src/Crm.Infrastructure --startup-project src/Crm.Api \
  --output-dir Persistence/Migrations
```

İlk açılışta roller (`Admin`, `SalesManager`, `SalesRep`) her ortamda oluşturulur. Development'ta
(`Seed:DemoPassword` ayarlıysa ve veri yoksa) Bogus ile örnek veri eklenir: 5 demo kullanıcı, 10 firma, 30 kişi,
20 fırsat, 40 aktivite, 8 ürün. Sabit tohum (42) kullanıldığı için her seferinde aynı veri üretilir.

| Kullanıcı | Rol | Not |
|---|---|---|
| `admin@crm.local` | Admin | Her şeyi görür ve yönetir |
| `mudur@crm.local` | SalesManager | temsilci1 ve temsilci2'nin müdürü |
| `temsilci1@crm.local`, `temsilci2@crm.local` | SalesRep | Müdürleri `mudur` |
| `temsilci3@crm.local` | SalesRep | Müdürü yok |

Şifre hepsi için `appsettings.Development.json` → `Seed:DemoPassword` (sadece geliştirme verisi).

> **Not:** PostgreSQL `.env`'deki şifreyi sadece volume **ilk oluşturulurken** kullanır. Şifreyi sonradan
> değiştirirsen bağlantı reddedilir; `docker compose down -v` (verileri siler) ve tekrar `up -d` gerekir.

- API dokümantasyonu (Scalar): http://localhost:5018/scalar
- OpenAPI JSON: http://localhost:5018/openapi/v1.json
- Endpoint testleri: `src/Crm.Api/Crm.Api.http` (VS Code REST Client veya Visual Studio)

## Veritabanına bağlanma (DBeaver / pgAdmin)

Host `localhost`, Port `5433`, Database `crm`, User `crm`, Password `.env` içindeki değer.

## SQL çalışmaları

```bash
docker exec -i crm_postgres psql -U crm -d crm < sql/01-temel-sql.sql     # CRUD, WHERE, ORDER BY
docker exec -i crm_postgres psql -U crm -d crm < sql/02-iliskiler-sql.sql  # FK, cascade, JOIN türleri, GROUP BY
```

## Proje yapısı (Clean Architecture)

Bağımlılıklar sadece içeri doğru akar: `Api → Infrastructure → Application → Domain`.

```
src/
├── Crm.Domain/          Entity'ler, enum'lar, IHasOwner. Hiçbir pakete/projeye bağımlı değil.
├── Crm.Application/     İş mantığı: feature klasörleri (Companies, Deals, ...) içinde DTO'lar, validator'lar,
│                        I*Service + *Service. Result/Error tipleri, IAppDbContext, yetki kapsamı (AccessScope).
│                        Veritabanını bilmez; sadece IAppDbContext arayüzünü kullanır.
├── Crm.Infrastructure/  Dış dünya: CrmDbContext (EF Core + Npgsql), Configurations, Migrations, Seed,
│                        Identity (AppUser, AuthService, TokenService, RefreshToken, UserService).
└── Crm.Api/             HTTP: Controllers, Program.cs, JWT doğrulama + policy'ler, ProblemDetails, Serilog, OpenAPI.
```

Bir isteğin yolu: `JWT doğrulama (401) → policy (403) → FluentValidationFilter (400) → Controller → Service → IAppDbContext`.
Servisler beklenen hataları exception fırlatarak değil **`Result`** döndürerek bildirir (`Error.NotFound`,
`Error.Forbidden` ...); controller `ToActionResult()` ile bunu durum koduna çevirir. Exception sadece beklenmeyen
durumlar içindir (`GlobalExceptionHandler` → 500; veritabanı unique ihlali → 409).

**Repository pattern neden yok?** `DbContext` zaten bir Unit of Work, `DbSet<T>` zaten bir repository.
Üstüne `ICompanyRepository` koymak çoğunlukla aynı metotları tekrar yazmak ve `IQueryable`'ın gücünü
(projection, Include) kaybetmek demek. Bunun yerine Application, EF'i soyutlayan ince bir `IAppDbContext`
arayüzüne bağımlı; test için in-memory/SQLite DbContext verilebilir.

## Hata yanıtları

Tüm hatalar aynı biçimde döner ([ProblemDetails, RFC 9457](https://www.rfc-editor.org/rfc/rfc9457)):

| Kod | Ne zaman | Örnek |
|---|---|---|
| 401 | Token yok/geçersiz/süresi dolmuş, yanlış e-posta veya şifre | `GET /api/companies` (Authorization başlığı olmadan) |
| 403 | Giriş yapılmış ama yetki yok | Temsilcinin başkasının firmasını açması, temsilcinin ürün eklemesi |
| 400 | Biçim hatası (validator veya bozuk JSON); `errors` alan bazında | Boş ad, 9 haneli vergi no, 3 kuruş haneli tutar |
| 404 | URL'deki kayıt yok | `GET /api/companies/9999` |
| 409 | Mevcut durumla çakışma | Aynı vergi no, fırsatı olan firmayı silme |
| 422 | İş kuralı (veritabanına bakmayı gerektirir) | Olmayan firmaya kişi, başka firmanın kişisini fırsata bağlama |
| 500 | Beklenmeyen hata; ayrıntı istemciye gösterilmez, loga yazılır | — |

## Kimlik doğrulama ve yetki

- `POST /api/auth/login` → kısa ömürlü **access token** (JWT, 15 dk) + uzun ömürlü **refresh token** (7 gün).
  Her istekte `Authorization: Bearer <accessToken>`. Süre dolunca `POST /api/auth/refresh` ile yeni çift alınır.
- Refresh token veritabanında **hash'lenmiş** (SHA-256) saklanır; her kullanımda yenisiyle değiştirilir (rotation).
  Kullanılmış bir token tekrar gelirse çalınmış sayılır ve kullanıcının tüm oturumları kapatılır.
- Şifre kuralları: 8+ karakter, büyük/küçük harf, rakam, sembol. 5 hatalı denemede hesap 15 dk kilitlenir.
- Kayıt olan herkes `SalesRep`'tir; rolü sadece Admin değiştirir (`PUT /api/users/{id}/role`).
- Varsayılan olarak **her endpoint giriş ister** (fallback policy); açık olanlar `[AllowAnonymous]` ile işaretli.

| Rol | Firmalar / fırsatlar / kişiler / aktiviteler | Sahip değiştirme | Ürün yazma, kullanıcı yönetimi |
|---|---|---|---|
| Admin | Hepsi | Herkese | Evet |
| SalesManager | Kendisinin + ekibinin (müdürü olduğu temsilciler) | Kendisine / ekibine | Hayır |
| SalesRep | Sadece kendisinin | Hayır | Hayır |

Listeler kapsama göre süzülür (`VisibleTo(scope)`, tek SQL); tek kayıt isteklerinde kayıt varsa ama kapsam dışıysa 403,
yoksa 404 döner. Kişi ve aktiviteler bağlı oldukları firmanın sahibine göre değerlendirilir.

## Loglama (Serilog)

- Konsol: okunur satırlar. Her istek için tek özet satır (`HTTP GET /api/companies responded 200 in 12 ms`).
- Dosya: `src/Crm.Api/logs/crm-YYYYMMDD.log`, her satır bir JSON nesnesi (structured), 7 gün saklanır, git'e girmez.
- Development'ta EF Core'un çalıştırdığı her SQL konsolda görünür. Ayarlar: `appsettings*.json` → `"Serilog"`.

## Adım notları

**Adım 1 — Neden `static List` yetmez?** Veriler süreç belleğinde durur; uygulama kapanınca kaybolur.
`List<T>` thread-safe değildir: aynı anda gelen iki POST aynı Id'yi alabilir veya listeyi bozabilir
(bu yüzden `lock` kullandık). Ayrıca birden fazla sunucu çalıştırınca her birinin listesi ayrı olur.

**Adım 2 — Migration ne yapar?** `migrations add`, modeldeki değişikliği (snapshot ile karşılaştırarak)
`Up()`/`Down()` metotlarına çevirir. `database update`, henüz uygulanmamış migration'ları sırayla çalıştırır
ve `__EFMigrationsHistory` tablosuna yazar. Connection string şifre içerdiği için User Secrets'tadır
(`~/.microsoft/usersecrets/crm-api-7c3f1b2e/secrets.json`, repo dışında).

**Adım 3 — N+1 problemi.** Firmaları listeleyip döngüde her firmanın kişi sayısını ayrı sorguyla almak,
11 firma için **12 SQL** çalıştırdı (1 liste + 11 sayım; logda `Executed DbCommand` satırları sayılarak ölçüldü).
`Include(c => c.Contacts)` ile 1 sorguya, `Select` projection ile yine 1 sorguya ama sadece gereken kolonlarla iner.
`GET /api/companies` sayıları alt sorgu (`SELECT count(*) ...`) ile tek SQL'de hesaplar. Firma detayı
(`GET /api/companies/{id}`) kişiler ve açık fırsatlarla birlikte tek SQL'dir (`UseQuerySplittingBehavior(SingleQuery)`); iki koleksiyon tek
sorguda JOIN'lenince satırlar çarpılır (cartesian explosion), çok büyük koleksiyonlarda `AsSplitQuery` tercih edilir.

**Adım 3 — Silme kuralları.** Firma silinince kişileri ve aktiviteleri silinir (CASCADE). Fırsatı olan firma
silinemez (RESTRICT + serviste 409). Kişi veya fırsat silinince ona bağlı kayıtlardaki referans boşalır (SET NULL).

**Adım 4 — DTO neden?** Entity'yi doğrudan almak istemcinin `Id`/`CreatedAt` gibi alanları göndermesine (over-posting),
doğrudan döndürmek navigation property'lerin sızmasına ve döngüsel referansa (Company → Contacts → Company ...) yol açar.
Mapping elle yapıldı (`FromEntity` / `Projection`): ne olduğu açıkça görünür, `Projection` ifadesi SQL'e çevrilir.

**Adım 5 — Neden katmanlar?** Önceden tek projede controller, servis, entity ve DbContext birbirini serbestçe
görebiliyordu. Artık iş kuralları (Application) EF Core'un Npgsql'ini, JWT'yi veya HTTP'yi bilmiyor; veritabanı
veya kimlik sağlayıcı değişirse sadece Infrastructure değişir. Derleyici kuralı zorlar: Domain'den Infrastructure'a
referans eklenemez. CQRS/MediatR bu boyutta bir proje için eklenmedi: servis metotları zaten okuma/yazma olarak
ayrık, MediatR sadece bir dolaylılık katmanı daha getirirdi.

**Adım 5 — DI yaşam süreleri (denendi).** Geçici bir `/demo/lifetimes` endpoint'iyle her servisin oluşturduğu
nesnenin kimliği yazdırıldı (sonra kaldırıldı):

| | Aynı istekte controller vs. yardımcı servis | İki ayrı istek arasında |
|---|---|---|
| Transient | Farklı nesne | Farklı |
| Scoped | **Aynı** nesne | Farklı |
| Singleton | Aynı | **Aynı** |

Singleton bir servise Scoped bağımlılık verilince uygulama açılmadı: *"Cannot consume scoped service ... from
singleton"* (captive dependency; Development'ta scope doğrulaması açık). Bu yüzden `CrmDbContext`, servisler ve
`CurrentUser` Scoped (istek başına bir tane), `TokenService` ve `TimeProvider` durumsuz olduğu için Singleton.

**Adım 6 — Neden iki token?** Access token sunucuda saklanmaz, imzası doğrulanır; bu yüzden iptal edilemez ve
kısa ömürlü tutulur. Refresh token veritabanında olduğu için iptal edilebilir (çıkış, çalınma). Claim'ler kısa
(`sub`, `role`) tutuldu ve `MapInboundClaims = false` ile .NET'in uzun XML claim adlarına çevirmesi kapatıldı.

**Adım 7 — Veriye dayalı yetki.** Rol kontrolü (`[Authorize(Policy = AdminOnly)]`) "ne yapabilir?" sorusunu,
sahiplik kontrolü (`IAuthorizationHandler` + `AccessScope`) "hangi kayıt üzerinde?" sorusunu cevaplar. Listelerde
filtre SQL'e eklenir (görmediğin kaydın varlığından haberin olmaz), tek kayıtta 403 döner.
`AddIdentityAndOwnership` migration'ı `owner_id` kolonunu NOT NULL ekler; mevcut firma/fırsat satırı varsa
yabancı anahtar hatası verir — boş veritabanında çalıştır veya önce satırlara geçerli bir sahip ata.

**Adım 8 — Listeler: filtre, sıralama, sayfalama.** Tüm listeler `PagedResult<T>` döner
(`items, page, pageSize, totalCount, totalPages, hasNextPage, hasPreviousPage`). Parametreler query string'den gelir,
her biri opsiyoneldir ve sadece verildiyse `IQueryable`'a `Where` olarak eklenir (dinamik sorgu). `pageSize` en fazla 100.
Her sıralamada `Id` de tie-breaker olarak eklenir: aynı değere sahip satırlar sayfalar arasında yer değiştirmesin.

| Endpoint | Filtreler | `sort` |
|---|---|---|
| `GET /api/companies` | `search` (ad içinde; rakamsa vergi no başı da), `industry`, `ownerId`, `createdFrom`, `createdTo` | `name`, `createdAt`, `industry` |
| `GET /api/companies/feed` | `search`, `industry`, `cursor` (keyset, en yeniler önce) | — |
| `GET /api/deals` | `stage` (tekrarlanabilir), `isOpen`, `minAmount`, `maxAmount`, `currency`, `closeFrom`, `closeTo`, `ownerId`, `companyId`, `search` | `createdAt`, `amount`, `expectedCloseDate`, `title` |
| `GET /api/contacts` | `search` (ad soyad, e-posta), `companyId` | `lastName`, `createdAt` |
| `GET /api/activities` | `type`, `isCompleted`, `dueFrom`, `dueTo`, `companyId`, `dealId` | `dueAt`, `createdAt` |

`-` öneki azalan sıralama: `?sort=-amount`. Arama `lower(kolon) LIKE '%metin%'` olarak çalışır; `%` ve `_` kaçışlanır.

**Ölçüm (100.000 firma + 100.000 fırsat).** `dotnet run --project src/Crm.Api -- --Seed:BulkCompanies=100000`
veriyi PostgreSQL `COPY` ile ~5 sn'de ekler (`BulkDataSeeder`). Süreler: endpoint'e 6 istek, ilki ısınma, kalanların
medyanı; Development'ta her SQL loglandığı için gerçek değerler biraz daha düşük. SQL süreleri `EXPLAIN ANALYZE`'dan.

| Sorgu | Önce | Sonra | Ne değişti |
|---|---|---|---|
| Ad içinde arama `?search=yazılım` (endpoint) | 137 ms | 15 ms | `lower(name)` üzerinde trigram GIN index |
| ↳ aynı arama, sadece COUNT (SQL) | 63 ms, Seq Scan | 6.7 ms, Bitmap Index Scan | |
| Derin sayfa `?sort=-createdAt&page=4000` (endpoint) | 583 ms | 15 ms | `(created_at, id)` index + iki aşamalı sayfalama |
| Sektör + `-createdAt` (SQL) | 6.1 ms, Seq Scan + Sort | 0.24 ms, Index Scan | `(created_at, id)` index |
| Keyset sonraki sayfa (SQL) | 36 ms | 0.1 ms | `created_at <= x` ön koşulu (aşağıda) |
| Fırsat: aşama + tutar + kapanış tarihi (SQL) | 7.1 ms | 3.4 ms | `(stage, expected_close_date)` index |
| Firma ilk sayfa, ada göre (endpoint) | 36 ms | 18 ms | `(name, id)` index: sıralama adımı yok |

Plan çıktıları ve denemeler: `sql/03-performans-sql.sql`. Üç ders:

1. **SELECT'teki alt sorgu + OFFSET tuzağı.** Firma listesi her satır için iki `COUNT` alt sorgusu içeriyor.
   `OFFSET 79980` dendiğinde PostgreSQL bu alt sorguları **atlanan 79.980 satırın her biri için de** çalıştırdı
   (index'ler eklendikten sonra bile 520 ms). Çözüm iki aşamalı sayfalama ("deferred join"): önce sadece sayfadaki
   id'leri al (index-only scan), sonra sayımları o 20 firma için hesapla. Not: EF'e "önce Skip/Take, sonra Select"
   yazmak yetmedi; EF projeksiyonu tek sorguya düzleştiriyor, üretilen SQL'e bakmadan anlaşılmazdı.
2. **Offset vs keyset.** `OFFSET n` sayfası derinleştikçe yavaşlar (atlanan satırlar yine okunur) ve sayfalar arasında
   kayıt eklenirse aynı satır iki kez görülebilir. Keyset (`/feed`) son görülen `(created_at, id)`'den devam eder: her
   sayfa aynı hızda, ama toplam sayı ve "37. sayfaya atla" yok. Yönetim ekranı için offset, sonsuz kaydırma ve
   dışa aktarma için keyset.
3. **Yazılan koşulun biçimi index kullanımını belirler.** `a < x OR (a = x AND id < y)` mantıken `(a, id) < (x, y)` ile
   aynı ama PostgreSQL ilkini index aralığına çeviremedi. Başına gereksiz görünen `a <= x` eklenince oldu. Aynı şekilde
   index `lower(name)` üzerinde olduğu için sorgu `name ILIKE` yazarsa index kullanılmaz; ifade birebir aynı olmalı.

`VisibleTo` da değişti: admin için önceden `WHERE @all OR owner_id = ANY(...)` üretiyordu, artık koşul C#'ta kuruluyor
ve admin sorgusunda hiç filtre yok (parametreli `OR` planlayıcının index seçimini zorlaştırır). `AsNoTracking` tüm
listelerde var: change tracker okunan nesnelerin kopyasını tutmaz, sadece okuma sorgularında bellek ve CPU kazancı.
Full-text search (opsiyonel) eklenmedi: firma adlarında trigram araması yeterli, `tsvector` uzun metinler
(notlar, e-postalar) için daha uygun.

**Adım 9 — Satış hunisi, lead dönüşümü, concurrency, domain event.**

- **Aşama geçişi** `PATCH /api/deals/{id}/stage` `{ "stage": "Lost", "lostReason": "...", "version": 891 }`. Kurallar
  `Deal.ChangeStage` içinde (domain, veritabanı/HTTP bilmez → Adım 15'te doğrudan test edilir): aynı aşamaya geçilmez,
  **Won son durumdur**, Lost için sebep zorunlu, kaybedilen fırsat açık bir aşamaya alınabilir ama doğrudan Won yapılamaz.
  `Stage`, `OwnerId`, `ClosedAt`, `LostReason` artık `private set`: entity dışından kural atlanarak değiştirilemez.
  `PUT /api/deals/{id}` aşama almıyor. Her geçiş `deal_stage_history`'ye yazılır (`GET /api/deals/{id}/history`);
  migration mevcut fırsatlar için tarihçeyi ve kapanış tarihini geriye dönük doldurdu.
- **Kanban** `GET /api/deals/board?ownerId=&cardLimit=20&closedWithinDays=30`: her aşama için adet, para birimine
  göre toplam (TRY ile USD toplanmaz) ve ilk N kart. Kapanan sütunlar sadece son 30 günü gösterir.
- **Lead → müşteri** `POST /api/leads/{id}/convert`: firma (veya `existingCompanyId`), kişi, isteğe bağlı fırsat ve
  lead'in `Converted` işareti. Her adım bir önceki adımın id'sine ihtiyaç duyduğu için birden çok `SaveChanges` var;
  hepsi `BeginTransactionAsync` içinde. Herhangi biri exception verirse `await using` transaction'ı commit etmeden
  kapatır → ROLLBACK, yarım müşteri kalmaz (Adım 15'te integration test ile kanıtlanıyor).
  Beklenen hatalar (vergi no çakışması, zaten dönüştürülmüş) transaction açılmadan önce kontrol edilir.
- **Optimistic concurrency**: fırsatın `version` alanı PostgreSQL'in sistem kolonu `xmin` (satırı son değiştiren
  transaction'ın numarası; yeni kolon eklenmez). İstemci GET ile aldığı `version`'ı PUT/PATCH'te geri gönderir; EF
  `UPDATE ... WHERE id = @id AND xmin = @version` yazar, 0 satır etkilenirse `DbUpdateConcurrencyException` → **409**.
  Denendi: aynı `version` ile iki PUT aynı anda gönderildi → biri 204, diğeri 409; kayıt kaybolan güncellemenin
  üzerine sessizce yazılmadı. Pessimistic kilit (`SELECT ... FOR UPDATE`) yerine optimistic: CRM'de aynı kaydı aynı anda
  düzenlemek nadir, kilit tutmak ise her isteği yavaşlatırdı.
- **Domain event + outbox**: `Deal.ChangeStage` kazanılınca `DealWonEvent`, `Deal.AssignTo` `DealAssignedEvent` üretir.
  `DomainEventsToOutboxInterceptor` olayları SaveChanges sırasında **aynı transaction'da** `outbox_messages`'a yazar;
  `OutboxProcessor` (BackgroundService) 2 sn'de bir `FOR UPDATE SKIP LOCKED` ile mesaj alıp
  `IDomainEventHandler<T>`'lere dağıtır. Handler hata verirse değişiklikleri geri alınır, mesaj 5 kez yeniden denenir.
  Teslim "en az bir kez": aynı olay iki kez işlenebilir, handler'lar buna göre yazılır.

**Adım 10 — Audit log ve soft delete.** Entity tabanları: `Entity` (Id + domain event'ler) → `AuditableEntity`
(`CreatedAt/By`, `UpdatedAt/By`) → `SoftDeletableEntity` (`IsDeleted`, `DeletedAt/By`). Firma, kişi, fırsat, aktivite ve
lead soft-deletable; ürün sadece auditable (silinince gerçekten gider, ama silme loglanır).

- **`AuditInterceptor` (SaveChangesInterceptor)** her `SaveChanges`'te: eklenen kayda oluşturan/zaman, değişene
  güncelleyen/zaman yazar; `Remove` edilen soft-deletable kaydın durumunu `Deleted` → `Modified` yapıp `IsDeleted = true`
  işaretler (veritabanına DELETE değil UPDATE gider); ChangeTracker'daki `OriginalValue`/`CurrentValue`'dan sadece
  **gerçekten değişen** alanları `audit_logs.changes` (jsonb) olarak yazar. Aynı değerle yapılan PUT log üretmez.
  Eklenen kaydın id'si INSERT'ten sonra belli olduğu için log satırları `SavedChanges`'te ikinci bir `SaveChanges` ile
  yazılır; `CrmDbContext.SaveChangesAsync` ikisini tek transaction'a sarar (iş verisi ve log ya birlikte ya hiç).
- **Global query filter**: `SoftDeletableEntity`'den türeyen her entity'ye `WHERE NOT is_deleted` otomatik eklenir
  (döngüyle, tek tek değil). Silinenleri sadece çöp kutusu görür (`IgnoreQueryFilters()`).
- **Sınır:** `ExecuteUpdate`/`ExecuteDelete` change tracker'ı atlar → interceptor çalışmaz. Bu yüzden servislerdeki
  `ExecuteDeleteAsync`'ler `Remove`'a çevrildi. Firma silinince kişileri ve aktiviteleri **aynı `DeletedAt`** ile toplu
  `ExecuteUpdate` ile işaretlenir (veritabanının ON DELETE CASCADE'i artık devreye girmiyor; satır silinmiyor); firma
  geri getirilince "onunla birlikte silinenler" bu zaman damgasıyla bulunur.
- **Vergi no**: unique index kısmi oldu (`WHERE is_deleted = false`): silinen firmanın vergi no'su yeniden kullanılabilir;
  geri getirirken çakışma varsa 409.
- **Endpoint'ler**: `GET /api/companies/{id}/history` (firma silinmiş olsa da), `GET /api/trash?type=companies|contacts|deals|activities|leads`
  ve `POST /api/trash/{type}/{id}/restore` (sadece Admin). Kişi/fırsat/aktivite, firması silinmişken geri getirilemez (422).

Örnek geçmiş (en yeni önce; temsilci oluşturdu ve adı değiştirdi, müdür sektörü değiştirdi, temsilci sildi, admin geri getirdi):

```
Restored  Ada Yönetici   {}
Deleted   Tuna Kaya      {}
Updated   Murat Satıcıoğlu {"Industry": {"old": "Yazılım", "new": "Danışmanlık"}}
Updated   Tuna Kaya      {"Name": {"old": "Audit Deneme A.Ş.", "new": "Audit Deneme Yeni A.Ş."}, "Phone": {"old": null, "new": "0212 555 00 00"}}
Created   Tuna Kaya      {"Name": {"new": "Audit Deneme A.Ş."}, "Industry": {"new": "Yazılım"}, "TaxNumber": {...}, "OwnerId": {...}}
```

**Adım 11 — Dashboard ve caching.**

| Endpoint | İçerik | SQL tekniği |
|---|---|---|
| `GET /api/dashboard/summary?currency=TRY` | Bu ay kazanılan, geçen ayın aynı dönemi ve tamamı, değişim %, son 90 gün kazanma oranı, açık huni | `SUM/COUNT ... FILTER (WHERE ...)`: tek taramada 8 koşullu toplam |
| `GET /api/dashboard/funnel?months=12` | Her aşamaya ulaşan fırsat sayısı, bir öncekine göre dönüşüm % | Aşama geçmişinden en ileri aşama (`MAX`), `SUM() OVER (ORDER BY ord DESC)`, `LAG` |
| `GET /api/dashboard/leaderboard?period=month\|quarter\|year` | Temsilci sıralaması, kazanma oranı, ekipteki payı | `GROUP BY` + `HAVING`, `RANK() OVER`, `SUM(SUM(...)) OVER ()` |
| `GET /api/dashboard/trend` | Son 12 ay: kazanç, önceki aya fark, kümülatif | `generate_series` (boş aylar 0), `LAG`, `SUM() OVER (ORDER BY month)` |

Hepsi kapsama göre (temsilci kendi, müdür ekibi, admin herkes) ve tek para biriminde (TRY ile USD toplanmaz).
"Bu ay" Türkiye saatine göre (`AT TIME ZONE 'Europe/Istanbul'`). Raporlar LINQ değil ham SQL (`Database.SqlQuery<T>`,
parametreler `{x}` ile → injection yok); window function'lar LINQ'te yok. Ham SQL'de global query filter çalışmadığı için
`NOT is_deleted` elle yazıldı. SQL çalışmaları: `sql/04-raporlama-sql.sql`.

- **HybridCache (cache-aside):** `GetOrCreateAsync` önce cache'e bakar, yoksa hesaplar ve saklar. İki katman: L1 bellek
  (2 dk), L2 Redis (10 dk; `docker compose up -d` ile `localhost:6380`). Aynı anahtar için eşzamanlı isteklerde
  veritabanına tek sorgu gider (stampede koruması). Anahtar kapsamı içerir (`dashboard:summary:TRY:o:3`, `...:all`).
  Ölçüm: ilk çağrı 25 ms (veritabanı, logda `Dashboard cache MISS`), sonrakiler 2 ms. Önce `IMemoryCache` adımı
  atlandı: HybridCache L1'de zaten `IMemoryCache` kullanıyor, Redis eklemek sadece bağlantı cümlesi.
- **Invalidation:** `DashboardCacheInvalidationInterceptor` bir `SaveChanges` fırsat eklediyse/değiştirdiyse/sildiyse
  **kayıt başarılı olduktan sonra** `RemoveByTagAsync("dashboard")` çağırır. Denendi: fırsat kazanıldı → sonraki
  dashboard isteği yeniden hesaplandı. Kaba (tüm dashboard) ama doğru; ince taneli invalidation hataya açık.
  `ExecuteUpdate` ve ham SQL tetiklemez → TTL son güvence.
- **Output caching:** `GET /api/products` yanıtının kendisi 5 dk saklanır (3 istekte 1 SQL). Varsayılan politika
  `Authorization` başlıklı istekleri hiç cache'lemez (kullanıcıya özel yanıt başkasına gitmesin); `SharedDataOutputCachePolicy`
  bunu sadece herkese aynı olan ürün kataloğu için gevşetir. Ürün yazılınca `EvictByTagAsync("products")`.
- **Response compression:** 100 firmalık sayfa 20.3 KB → gzip 5.2 KB, brotli 4.8 KB.
- **Rate limiting:** `/api/auth/login|register|refresh` IP başına dakikada 10 (fixed window); diğer her şey kullanıcı
  başına token bucket (200 jeton, saniyede 20). Aşılınca 429 + `Retry-After` + ProblemDetails. `RateLimiting:Enabled=false`
  ile kapatılabilir (testler).

**Adım 12 — Hatırlatıcılar ve canlı bildirimler.** `docker compose up -d` artık Redis (6380) ve Mailpit'i de başlatır:
gönderilen her e-posta http://localhost:8025'te görünür, gerçek kimseye gitmez.

- **Hangfire** (`hangfire` şeması, aynı PostgreSQL): işler kalıcı, başarısız olan yeniden denenir. Panel:
  http://localhost:5018/hangfire (sadece Development ve localhost; "Recurring Jobs" sekmesinden elle tetiklenebilir).

  | İş | Zaman (Europe/Istanbul) | Ne yapar |
  |---|---|---|
  | `daily-agenda` | `0 9 * * *` her gün 09:00 | Her temsilciye o günkü tamamlanmamış aktivitelerini tek e-postayla |
  | `overdue-deals` | `30 0 * * *` her gün 00:30 | Kapanış tarihi geçmiş açık fırsatları `IsOverdue` işaretler (tek `UPDATE`), sahibine tek özet bildirim; tarihi ileri alınanların işaretini kaldırır |
  | `activity-reminders` | her dakika | 15 dk içinde zamanı gelen aktivite için anlık bildirim; `ReminderSentAt` ile bir kez |

  Job sınıfları (`Crm.Application/Jobs`) Hangfire'ı bilmez; sadece `RunAsync` metodu var. Zamanlama
  `Infrastructure/BackgroundJobs/HangfireSetup`'ta. `GET /api/deals?isOverdue=true` gecikenleri listeler.
- **E-posta:** `IEmailSender` (Application) → `SmtpEmailSender` (MailKit). Ayarlar `appsettings.json → Email`;
  yayında şifre ortam değişkeninde (`Email__Password`).
- **SignalR:** `ws://localhost:5018/hubs/notifications?access_token=<JWT>`, istemci `notification` mesajını dinler.
  Tarayıcı WebSocket'e başlık ekleyemediği için token query string'de gelir; bu sadece `/hubs` yolunda kabul edilir.
  `Clients.User(id)` kullanıcının tüm açık bağlantılarına (iki sekme, telefon) gönderir; kimlik `sub` claim'inden.
- **Bildirimler:** `notifications` tablosu (okundu/okunmadı). `GET /api/notifications?unreadOnly=true`,
  `GET /api/notifications/unread-count`, `POST /api/notifications/{id}/read`, `POST /api/notifications/read-all`.
- **Outbox ile tutarlılık:** fırsat ataması `DealAssignedEvent`'i aynı transaction'da outbox'a yazar; handler yeni sahibine
  bildirim + e-posta gönderir. Atama geri alınırsa bildirim hiç gitmez; sunucu tam o an çökerse açılınca gönderilir.
  Kazanılan fırsat temsilcinin müdürüne bildirilir.

Denendi: müdür temsilci1'in fırsatını temsilci2'ye atadı → bağlı Node SignalR istemcisi (WebSocket) bildirimi ~1 sn
içinde aldı, Mailpit'te e-posta göründü; 5 dk sonrasına eklenen toplantı için bir dakika içinde hatırlatma düştü;
`overdue-deals` 100.000 fırsatlık veride 44.639 fırsatı tek SQL ile işaretleyip 4 kullanıcıya özet gönderdi.

**Adım 13 — Teklifler, PDF ve e-posta.** Bir fırsattan teklif oluşturulur; numara, tutar hesabı ve durum kuralları domain'de.

- **Hesap** (`Quote`, `QuoteItem`, `Money.Round`): para her zaman `decimal`, yuvarlama `MidpointRounding.AwayFromZero`
  ile 2 haneye (.NET'in varsayılanı "banker's rounding"dir: 2,345 → 2,34; muhasebede beklenen 2,35).
  Her satırda: brüt = miktar × birim fiyat → iskonto = yuvarla(brüt × oran) → net = brüt − iskonto → KDV = yuvarla(net × KDV oranı).
  Toplamlar **yuvarlanmış satırların toplamıdır** (fatura satırları ile alt toplam kuruşu kuruşuna tutsun diye);
  KDV dökümü oran bazında (%0, %10, %20) PDF'te ayrı satır.
- **Numara** `TKL-2026-0001`: yıl başına sayaç satırı (`quote_number_sequences`), teklifi kaydeden transaction'ın içinde
  `INSERT ... ON CONFLICT (year) DO UPDATE SET last_value = last_value + 1 RETURNING`. PostgreSQL `SEQUENCE` rollback'te
  geri alınmadığı için kullanılmadı (numarada boşluk olurdu). Silinen taslağın numarası yeniden verilmez (unique index filtresiz).
- **Durum:** Taslak → (`send`) Gönderildi → (`accept`) Kabul / (`reject`) Red. Sadece taslak düzenlenir/silinir;
  süresi geçmiş teklif kabul edilemez. `PUT` fırsattaki gibi `version` ister (xmin, eskiyse 409).
- **PDF** (QuestPDF, Community lisansı): `GET /api/quotes/{id}/pdf` (tarayıcıda açılır, `?download=true` indirir).
  Satıcı bilgileri `appsettings.json → Company`. Türkçe karakterler varsayılan gömülü fontta var.
- **Gönderim:** `POST /api/quotes/{id}/send` PDF'i ekleyip muhataba (veya `to` adresine) e-postalar, sonra durumu kaydeder;
  e-posta başarısız olursa teklif "Gönderildi" olmaz.
- **Kabul → fırsat Kazanıldı:** `Accept` `QuoteAcceptedEvent` üretir → outbox → `QuoteAcceptedHandler` fırsatın tutarını
  teklifin net toplamı yapar ve `Deal.ChangeStage(Won)` çağırır (kural atlanmaz) → bu da `DealWonEvent` üretir → dashboard
  önbelleği, müdüre bildirim. Handler idempotent: fırsat zaten kazanılmışsa bir şey yapmaz.

Denendi: 4 kalemli (3 farklı KDV oranı, iskontolu, 2,5 adetli) teklif elle hesapla kuruşu kuruşuna tuttu; PDF'te
"ğüşıöç İ" doğru; Mailpit'e PDF ekli e-posta düştü; kabul sonrası ~2 sn'de fırsat `Won` (tutar 74.479,63 USD) ve müdüre
bildirim; 8 paralel teklif oluşturma → 8 benzersiz, ardışık numara; kapanmış fırsata teklif 422, gönderilmiş teklifi silme 409.

**Adım 14 — Excel ve dosyalar.**

- **Dışa aktarma:** `GET /api/companies/export?...` listedeki filtreler ve sıralamayla aynı (`CompanyListFilters` ortak),
  görünürlük kuralı aynı. ClosedXML; başlık sabit, filtre açık, vergi no/telefon metin hücresi (baştaki sıfır kaybolmasın),
  tarihler İstanbul saatiyle. Senkron üretim 50.000 satırla sınırlı (fazlası 422: "filtreyi daraltın").
  Ölçüm: 11.257 satır → 0,8 sn, 490 KB.
- **İçe aktarma** (arka planda, Hangfire): şablon `GET /api/imports/companies/template` → `POST /api/imports/companies`
  (multipart `file`, `?dryRun=true` sadece doğrular) → **202 Accepted** + iş kaydı → `GET /api/imports/{id}` durum →
  bitince bildirim (SignalR + listede) → `GET /api/imports/{id}/errors` hatalı satırlar Excel olarak.
  - Kontroller: uzantı `.xlsx` + içerik imzası (zip), 10 MB, en fazla 10.000 satır, "Firma Adı" sütunu zorunlu.
  - Satır kuralları API'nin kendi `CreateCompanyRequestValidator`'ı; vergi no hem veritabanında (tek sorgu, `= ANY`) hem
    dosyanın içinde tekrar için kontrol edilir. Kişi sütunları doluysa ad + soyad zorunlu, e-posta geçerli olmalı.
  - Hatalı satır atlanır, geçerliler eklenir. Ekleme **tek transaction**: iş yarıda çökerse hiçbir şey eklenmez, Hangfire
    yeniden denediğinde çift kayıt oluşmaz. 1.000'lik partiler + `ChangeTracker.Clear()`.
  - Dosya iş bitince silinir (kişisel veri). Audit kayıtlarına yükleyen kullanıcı yazılır (arka planda HTTP kullanıcısı yok).
  - Ölçüm: 10.000 firma + 10.000 kişi → 5,3 sn (audit log'larıyla birlikte 20.000 satır daha). Aynı dosya ikinci kez → 0 eklendi,
    10.000 "zaten kayıtlı" hatası (ilk 1.000'i saklanır).
- **Toplu sahip atama:** `POST /api/companies/bulk/assign-owner` (müdür/admin) → `ExecuteUpdate` ile tek `UPDATE`.
  3.000 firma 0,4 sn. `ExecuteUpdate` change tracker'ı ve interceptor'ları atladığı için audit kayıtları ve
  `UpdatedAt/UpdatedBy` serviste elle, aynı transaction'da yazılır.
- **Firma ekleri:** `GET/POST /api/companies/{id}/attachments`, `GET/DELETE .../{attachmentId}`.
  Beyaz liste (pdf, png, jpg, docx, xlsx), **içerik imzası** kontrolü (adı `.pdf` olan bir exe reddedilir), 10 MB
  (`[RequestSizeLimit]` gövdeyi okumadan keser), diskte GUID adla `App_Data/uploads/yyyy/MM/` altında (web kökü dışında,
  `.gitignore`'da), SHA-256 saklanır, indirme her zaman `attachment` + `nosniff`. Dosya adındaki `../../` atılır.
  `IFileStorage` arkasında: S3/Azure Blob'a geçince sadece Infrastructure değişir.

**Adım 15 — Testler.** `dotnet test Crm.slnx` (Docker açık olmalı: integration testleri kendi PostgreSQL konteynerini başlatır).

| Proje | Ne | Nasıl | Sayı / süre |
|---|---|---|---|
| `tests/Crm.UnitTests` | Domain kuralları (fırsat aşama geçişleri, teklif hesabı ve yuvarlama, durum akışı), Application kuralları (sahip atama, bildirim handler'ları), küçük yardımcılar (cursor, LIKE kaçışı, dosya imzası, güvenli dosya adı, validator) | xUnit, NSubstitute ile sahte arayüzler; veritabanı yok | 51 test, ~0,1 sn |
| `tests/Crm.IntegrationTests` | Gerçek HTTP → gerçek middleware/JWT/policy → gerçek EF → **gerçek PostgreSQL 17** | `WebApplicationFactory<Program>` + Testcontainers; e-posta sahte, Hangfire ve rate limit kapalı, outbox açık | 23 test, ~6 sn (+ konteyner açılışı) |

Integration testleri neyi kanıtlıyor:
- **Yetki:** token yok/bozuk → 401; temsilci başkasının firmasını okuyamaz/güncelleyemez/silemez (403), listesinde görmez;
  müdür ekibininkini görür, ekip dışını göremez; temsilci sahip değiştiremez; çöp kutusu sadece admin; başkasının içe
  aktarma işi 404; başkasının teklif PDF'i 403; dışa aktarılan Excel'de sadece görebildiğin firmalar.
- **Transaction:** lead dönüşümünde firma + kişi eklendikten sonra fırsat INSERT'i patlatılıyor (`FaultInjector`, EF
  interceptor) → 500, veritabanında firma da kişi de yok, lead hâlâ "New"; hata kalkınca aynı lead dönüştürülebiliyor.
- **Eşzamanlılık:** aynı `version` ile iki PUT → 204 + 409, ikincisi birincinin üzerine yazmıyor. 8 paralel teklif → boşluksuz numaralar.
- **Uçtan uca:** teklif → PDF (`%PDF`) → e-posta (PDF ekli) → kabul → outbox → fırsat `Won` ve tutarı teklifin net toplamı.
- Soft delete + geri yükleme, Excel içe aktarma (satır numaralı hatalar), sahte uzantılı ek dosya reddi, liste doğrulaması (400).

Neden InMemory/SQLite değil: xmin, jsonb, pg_trgm, filtreli unique index, `ON CONFLICT`, `FOR UPDATE SKIP LOCKED`
PostgreSQL'e özgü; sahte veritabanında bunlar sınanmış olmazdı. Program.cs'in sonundaki `public partial class Program;`
satırı test projesinin uygulamayı başlatabilmesi için.

Testin yakaladığı gerçek hata: teklif kalemi validator'ında `RuleFor(x => x.VatRate!.Value)` hata anahtarını
`Items[0].VatRate.Value` üretiyordu (istemci yanlış alanı işaretlerdi); kural `RuleFor(x => x.VatRate)` olarak düzeltildi.

**Kapsam:** `dotnet test Crm.slnx --settings coverlet.runsettings --collect:"XPlat Code Coverage"` → `TestResults/*/coverage.cobertura.xml`.
HTML rapor için: `dotnet tool install -g dotnet-reportgenerator-globaltool` ve
`reportgenerator -reports:"TestResults/*/coverage.cobertura.xml" -targetdir:coverage-report`.
Ölçülen satır kapsamı (`coverlet.runsettings` ile: migration'lar ve derleyicinin ürettiği kod hariç):
Domain %88, Infrastructure %87, Api %73, Application %62.
Hedef %100 değil: iş kuralları (Domain) ve yetki/transaction gibi riskli yollar test altında; DTO'lar, seed ve
Development'a özel kodlar değil.

**Adım 16 — Docker, CI/CD, yayın.**

- **İmaj:** `Dockerfile` multi-stage (SDK ile derle → sadece ASP.NET runtime'a kopyala), restore katmanı önbellekli,
  hedef mimariye göre (`-a $TARGETARCH`) yayın: QuestPDF'in Windows/macOS native kütüphaneleri imaja girmez
  (uygulama klasörü 121 MB → 48 MB). Root olmayan `app` kullanıcısı; yazılabilir tek yer `/data` (ekler + Data Protection anahtarları).
- **Yerelde container:** `JWT_KEY=... docker compose --profile app up -d --build` → http://localhost:8080
  (`app` profili: düz `docker compose up` eskisi gibi sadece PostgreSQL/Redis/Mailpit'i açar). Denendi: health 200,
  giriş, teklif PDF'i (Türkçe karakterlerle) ve Excel container içinde çalışıyor.
- **Sağlık:** `/health/live` (bağımlılığa bakmaz: orkestratör yeniden başlatsın mı?) ve `/health/ready` (PostgreSQL + Redis;
  JSON). Redis kapalı → `Degraded` (200), yanıt en fazla ~2 sn (Redis istemcisi iptali dinlemediği için `WaitAsync`).
- **Yapılandırma:** `appsettings.Production.json` gizli değer içermez; hepsi ortam değişkeni (`ConnectionStrings__Crm`,
  `Jwt__Key`, `Email__Password`...). `Database:MigrateOnStartup` (varsayılan kapalı), `ReverseProxy:Enabled` (Production'da açık:
  `X-Forwarded-For/Proto` → giriş rate limit'i gerçek istemci IP'sine göre çalışır, yoksa herkes Nginx'in IP'si olurdu).
- **CI/CD:** `.github/workflows/ci.yml`: her push/PR'da Release derleme (`-warnaserror`) + tüm testler (Testcontainers runner'da
  çalışır) + kapsam artefaktı; `main`'de testler geçerse amd64+arm64 imajı `ghcr.io/<repo>/crm-api:{sha,latest}`.
  Yerelde aynı komutlarla denendi (0 uyarı, 74 test geçti); GitHub'da henüz çalıştırılmadı (repo uzak sunucuya push edilmedi).
- **Sunucu:** `deploy/docker-compose.prod.yml` (API portu dışarı kapalı, sadece Nginx 80/443), `deploy/nginx/crm.conf`
  (HTTPS, HSTS, SignalR WebSocket upgrade, 12 MB gövde, /hangfire kapalı), adım adım kurulum, sertifika, migration bundle,
  güncelleme/geri dönüş ve yedekleme: [docs/DEPLOY.md](docs/DEPLOY.md). Gerçek bir sunucuya dağıtım yapılmadı.

**Adım 17 — Arayüz (React + TypeScript).** `crm-web/` (Vite). Ayrıntılar: [crm-web/README.md](crm-web/README.md).
`cd crm-web && npm install && npm run dev` → http://localhost:5173 (API'nin 5018'de çalışıyor olması gerekir; Vite `/api`
ve `/hubs` isteklerini proxy'ler, bu yüzden geliştirmede CORS gerekmez).

- Giriş + token yönetimi (access token bellekte, refresh token localStorage'da, 401'de tek seferlik yenileme),
  firma listesi (arama/filtre/sıralama/sayfalama URL'de, Excel'e aktarma) ve detay, Kanban (sürükle-bırak + klavye ile taşıma,
  iyimser güncelleme, 409/422'de geri alma), panel grafikleri, SignalR bildirim zili.
- API tarafı: `Cors:Origins` ile yapılandırılabilir CORS (arayüz ayrı bir adreste yayınlanırsa; boşsa kapalı).
- Tarayıcıda denendi (müdür hesabıyla): panel verileri ve grafik tooltip'i, Kanban'da kart sürükleme (sunucuya yazıldı),
  firma araması, admin başka bir oturumdan fırsat atayınca zilde bildirimin sayfa yenilenmeden belirmesi.
