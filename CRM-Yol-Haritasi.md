# CRM Projesi — ASP.NET Core Öğrenme Yol Haritası

Bu dosya, ASP.NET Core'u gerçek bir CRM (Müşteri İlişkileri Yönetimi) sistemi geliştirerek adım adım öğrenmek için hazırlandı. Her adımda projeye yeni bir özellik eklenir ve o özellik üzerinden yeni bir konu öğrenilir.

**Çalışma kuralı:** Her adımın sonunda uygulama çalışır durumda olmalı ve kod GitHub'a commit'lenmeli. Bir adımın "Bitti sayılır" maddelerinin hepsini yapmadan sonrakine geçme.

---

## Teknoloji Yığını

| Alan | Teknoloji |
|---|---|
| Dil / Framework | C# 14, .NET 10 (LTS), ASP.NET Core Web API |
| Veritabanı | PostgreSQL (veya SQL Server) |
| ORM | Entity Framework Core 10 |
| Doğrulama | FluentValidation |
| Kimlik | ASP.NET Core Identity + JWT |
| Cache | IMemoryCache → Redis |
| Arka plan işleri | Hangfire |
| Gerçek zamanlı | SignalR |
| Loglama | Serilog |
| Test | xUnit, NSubstitute, FluentAssertions, Testcontainers |
| PDF / Excel | QuestPDF, ClosedXML |
| DevOps | Docker, docker-compose, GitHub Actions |
| Arayüz (opsiyonel) | ASP.NET Core MVC veya React |

---

## Veri Modeli (Taslak)

```
User (Kullanıcı)        — Ad, e-posta, rol, yöneticisi (ManagerId)
Company (Firma)         — Ad, sektör, vergi no, telefon, adres, sahibi (OwnerId)
Contact (Kişi)          — Ad, soyad, unvan, e-posta, telefon → Company
Lead (Potansiyel)       — Ad, firma adı, kaynak, durum, sahibi
Deal (Fırsat)           — Başlık, tutar, para birimi, aşama, tahmini kapanış tarihi → Company, Contact, Owner
DealStageHistory        — Fırsatın aşama geçmişi (ne zaman, kim, hangi aşamadan hangisine)
Activity (Aktivite)     — Tür (arama/toplantı/e-posta/not), konu, tarih, tamamlandı mı → Deal / Contact / Company
Product (Ürün/Hizmet)   — Ad, birim fiyat, KDV oranı
Quote (Teklif)          — Numara, geçerlilik tarihi, durum, toplam → Deal
QuoteItem (Teklif kalemi) — Ürün, adet, birim fiyat, indirim → Quote
AuditLog                — Tablo, kayıt id, eski değer, yeni değer, kim, ne zaman
```

İlişkiler:
- Bir **Company**'nin birden çok **Contact**, **Deal** ve **Activity**'si olur (1-N).
- Bir **Deal** birden çok **Quote**'a sahip olabilir, bir **Quote** birden çok **QuoteItem** içerir.
- Bir **User** birden çok kayda sahip (owner) olabilir; satış müdürünün altında temsilciler vardır.

---

## Adım 0 — Hazırlık

**Hedef:** Geliştirme ortamını kurmak ve Git düzenini oturtmak.

- [x] .NET 10 SDK'yı kur, `dotnet --version` ile kontrol et
- [x] Editör: Visual Studio 2026 veya VS Code + C# Dev Kit
- [x] Git'i kur, GitHub'da `crm-dotnet` adında bir repo aç
- [x] PostgreSQL'i kur (ya da Docker ile çalıştır), pgAdmin veya DBeaver ile bağlan
- [x] `.gitignore` ekle (`dotnet new gitignore`)

**Öğrenilen:** .NET CLI, Git temel komutları (`add`, `commit`, `push`, `branch`).

**Bitti sayılır:** Boş repo GitHub'da, veritabanına bir istemciyle bağlanabiliyorsun.

---

## Adım 1 — İlk API: Firma Ekleme ve Listeleme

**Hedef:** Bellekte tutulan basit bir Firma API'si yazmak.

- [x] `dotnet new sln -n Crm` ve `dotnet new webapi -n Crm.Api --use-controllers`
- [x] `Program.cs`'i satır satır incele: servis kaydı ve middleware pipeline
- [x] `Company` modeli oluştur (Id, Name, Industry, Phone, CreatedAt)
- [x] `CompaniesController`: `GET /api/companies`, `GET /api/companies/{id}`, `POST`, `PUT`, `DELETE`
- [x] Doğru status code'ları dön: 200, 201, 204, 404
- [x] `.http` dosyasıyla tüm endpoint'leri test et
- [x] Scalar veya Swagger UI ekle (API dokümantasyonu)

**Öğrenilen:** Controller, routing, attribute'lar, model binding, HTTP metotları, status code'lar, REST isimlendirme kuralları.

**Düşün:** Uygulamayı yeniden başlatınca veriler neden kayboluyor? `static List` kullanmanın başka ne sakıncası var? (İpucu: aynı anda gelen istekler.)

**Bitti sayılır:** 5 endpoint çalışıyor ve dokümantasyon sayfasında görünüyor.

---

## Adım 2 — Veritabanı ve EF Core

**Hedef:** Verileri gerçek bir veritabanına taşımak.

- [x] SQL çalışması: `CREATE TABLE`, `SELECT`, `INSERT`, `UPDATE`, `DELETE`, `WHERE`, `ORDER BY` komutlarını elle dene
- [x] `Npgsql.EntityFrameworkCore.PostgreSQL` ve `Microsoft.EntityFrameworkCore.Design` paketlerini ekle
- [x] `CrmDbContext` oluştur, `DbSet<Company>` ekle
- [x] Connection string'i `appsettings.Development.json`'a koy (şifreleri asla commit'leme → User Secrets)
- [x] `dotnet ef migrations add InitialCreate` ve `dotnet ef database update`
- [x] Controller'ı DbContext kullanacak şekilde güncelle, tüm metotları `async` yap
- [x] Oluşan SQL'i logda gör (`LogTo` veya log seviyesi ayarı)

**Öğrenilen:** SQL temelleri, ORM kavramı, DbContext, migration, async/await, configuration, User Secrets.

**Bitti sayılır:** Uygulama yeniden başlatılınca veriler duruyor; migration dosyalarının ne yaptığını açıklayabiliyorsun.

---

## Adım 3 — İlişkiler: Firma, Kişi, Fırsat, Aktivite

**Hedef:** CRM'in çekirdek veri modelini kurmak.

- [x] `Contact`, `Deal`, `Activity`, `Product` entity'lerini ekle
- [x] 1-N ilişkileri kur (Company → Contacts, Company → Deals)
- [x] Fluent API ile konfigürasyon: `IEntityTypeConfiguration<T>` sınıfları
- [x] Alan kısıtları: zorunlu alanlar, max uzunluk, `decimal(18,2)` tutar
- [x] Enum'lar: `DealStage` (Yeni, Görüşme, Teklif, Pazarlık, Kazanıldı, Kaybedildi), `ActivityType`
- [x] `GET /api/companies/{id}/contacts`, `GET /api/companies/{id}/deals` gibi alt kaynak endpoint'leri
- [x] `Include`, `ThenInclude`, `Select` ile projection
- [x] N+1 problemini bilerek oluştur, logda gör, sonra düzelt
- [x] Seed data: test için 10 firma, 30 kişi, 20 fırsat (Bogus kütüphanesi)
- [x] SQL çalışması: `JOIN` türleri, foreign key, cascade delete

**Öğrenilen:** Veritabanı tasarımı, normalizasyon, ilişkiler, LINQ, eager loading, N+1, projection.

**Bitti sayılır:** Bir firmanın detayını kişileri ve açık fırsatlarıyla birlikte tek istekte, tek (veya az) SQL sorgusuyla dönebiliyorsun.

---

## Adım 4 — DTO, Doğrulama ve Hata Yönetimi

**Hedef:** API'yi dış dünyaya güvenli ve düzenli açmak.

- [x] Entity'leri doğrudan dönmeyi bırak: `CreateCompanyRequest`, `UpdateCompanyRequest`, `CompanyResponse` DTO'ları (record kullan)
- [x] Mapping: elle mapping veya Mapster
- [x] FluentValidation ile kurallar (ör. e-posta formatı, vergi no 10 hane, tutar > 0)
- [x] Global exception handler (`IExceptionHandler`) ve `ProblemDetails` formatında hata dönüşü
- [x] Özel exception'lar: `NotFoundException`, `BusinessRuleException`
  _(Adım 5'te Result pattern ile değiştirildi: beklenen hatalar `Error.NotFound` / `Error.BusinessRule` olarak döner.)_
- [x] Serilog ile structured logging (konsol + dosya)

**Öğrenilen:** DTO neden gerekli (over-posting, döngüsel referans), validation, merkezi hata yönetimi, loglama.

**Bitti sayılır:** Hatalı istekte anlamlı ve tutarlı bir hata JSON'u dönüyor; controller'larda try-catch yok.

---

## Adım 5 — Clean Architecture'a Geçiş

**Hedef:** Kodu sürdürülebilir katmanlara ayırmak.

- [x] Projeleri oluştur:
  - `Crm.Domain` — entity'ler, enum'lar, domain kuralları (hiçbir şeye bağımlı değil)
  - `Crm.Application` — servisler/use case'ler, DTO'lar, validator'lar, interface'ler
  - `Crm.Infrastructure` — EF Core, DbContext, e-posta, dosya gibi dış dünya işleri
  - `Crm.Api` — controller'lar, middleware, Program.cs
- [x] Proje referanslarını doğru yöne kur (içe doğru bağımlılık)
- [x] Dependency Injection: Singleton / Scoped / Transient farkını deneyerek öğren
- [x] Her katman için `AddApplication()`, `AddInfrastructure()` extension metotları
- [ ] Opsiyonel: CQRS + MediatR (komut ve sorguları ayırma), pipeline behavior ile otomatik validation
- [x] Result pattern: iş kuralı hatalarında exception yerine `Result<T>` dön

**Öğrenilen:** SOLID, Clean/Onion Architecture, DI yaşam süreleri, CQRS, Repository pattern tartışması.

**Bitti sayılır:** Controller'lar sadece isteği alıp Application katmanına iletiyor; iş mantığı controller'da yok.

---

## Adım 6 — Kullanıcılar, Kayıt ve Giriş

**Hedef:** Sisteme kimlik doğrulama eklemek.

- [x] ASP.NET Core Identity kurulumu (kendi `User` sınıfınla)
- [x] `POST /api/auth/register`, `POST /api/auth/login`
- [x] JWT access token üretimi (claim'ler: id, e-posta, rol)
- [x] Refresh token akışı (veritabanında sakla, süresi dolunca yenile, logout'ta iptal et)
- [x] `[Authorize]` ile endpoint'leri koru
- [x] Şifre politikası, hesap kilitleme (çok fazla hatalı giriş)
- [x] Mevcut kullanıcıyı servislerde alabilmek için `ICurrentUserService`

**Öğrenilen:** Authentication vs authorization, hash'leme, JWT yapısı, token güvenliği, claim'ler.

**Bitti sayılır:** Token olmadan istek 401 dönüyor; token yenileme çalışıyor.

---

## Adım 7 — Roller ve Veri Bazlı Yetkilendirme

**Hedef:** "Herkes sadece görmesi gerekeni görür" kuralını uygulamak.

- [x] Roller: `Admin`, `SalesManager`, `SalesRep`
- [x] Policy-based authorization (`AddAuthorization` + policy'ler)
- [x] Kurallar:
  - Temsilci sadece sahibi olduğu firma ve fırsatları görür/düzenler
  - Müdür kendi ekibinin tüm kayıtlarını görür
  - Admin her şeyi görür, kullanıcı yönetir
- [x] Resource-based authorization (`IAuthorizationHandler`)
- [x] Kayıt sahibini değiştirme (fırsatı başka temsilciye atama)
- [x] Yetkisiz erişimde 403 dön

**Öğrenilen:** Rol vs policy, resource-based yetkilendirme, multi-user sistemlerde veri izolasyonu.

**Bitti sayılır:** İki farklı temsilci hesabıyla giriş yapınca birbirlerinin verisini göremiyorlar.

---

## Adım 8 — Arama, Filtreleme, Sıralama, Sayfalama

**Hedef:** Binlerce kayıtla hızlı çalışan listeler.

- [x] Ortak `PagedResult<T>` yapısı (items, page, pageSize, totalCount)
- [x] Firma listesinde: ada göre arama, sektöre göre filtre, tarihe göre sıralama
- [x] Fırsat listesinde: aşama, tutar aralığı, kapanış tarihi, sahibi filtreleri
- [x] Seed ile 100.000 kayıt üret, sorgu süresini ölç
- [x] Index ekle (`HasIndex`), execution plan'a bak (`EXPLAIN ANALYZE`), farkı ölç
- [x] `AsNoTracking`, offset vs keyset (cursor) pagination farkı
- [ ] Opsiyonel: PostgreSQL full-text search (trigram araması yeterli görüldü)

**Öğrenilen:** Sorgu optimizasyonu, index türleri, execution plan, IQueryable ile dinamik sorgu.

**Bitti sayılır:** 100.000 kayıtta filtreli liste 100 ms'nin altında dönüyor.

---

## Adım 9 — Satış Hunisi ve Lead Dönüştürme

**Hedef:** CRM'in iş mantığının kalbi.

- [x] Fırsat aşama geçişi endpoint'i: `PATCH /api/deals/{id}/stage`
- [x] Geçiş kuralları (ör. "Kazanıldı"dan geri dönülemez, "Kaybedildi" için sebep zorunlu)
- [x] Her geçişi `DealStageHistory`'ye kaydet
- [x] Lead → Müşteri dönüşümü: tek işlemde Company + Contact + Deal oluştur (transaction)
- [x] Kanban için endpoint: aşamalara göre gruplanmış fırsatlar ve toplam tutarlar
- [x] Concurrency: iki kişi aynı fırsatı aynı anda düzenlerse? (`RowVersion` / concurrency token, 409 Conflict)
- [x] Domain event: `DealWonEvent` (ileride bildirim ve rapor için)

**Öğrenilen:** Domain kuralları, state machine mantığı, transaction, optimistic concurrency, domain event'ler.

**Bitti sayılır:** Lead dönüşümü yarıda hata alırsa hiçbir kayıt oluşmuyor; aynı anda düzenleme çakışması yakalanıyor.

---

## Adım 10 — Audit Log ve Soft Delete

**Hedef:** Kurumsal sistemlerde zorunlu olan izlenebilirlik.

- [x] Ortak `BaseEntity`: `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`
- [x] Bu alanları otomatik dolduran `SaveChangesInterceptor`
- [x] Soft delete: `IsDeleted` alanı, silme yerine işaretleme
- [x] Global query filter ile silinenleri otomatik gizle
- [x] Admin için "çöp kutusu" ve geri getirme endpoint'i
- [x] Audit log: değişen alanların eski/yeni değerlerini JSON olarak sakla
- [x] `GET /api/companies/{id}/history` — kaydın değişiklik geçmişi

**Öğrenilen:** EF Core interceptor'ları, ChangeTracker, global query filter, cross-cutting concern'ler.

**Bitti sayılır:** Bir firmanın adını kimin, ne zaman, neyden neye değiştirdiği görülebiliyor.

---

## Adım 11 — Dashboard ve Caching

**Hedef:** Raporlar ve performans.

- [x] Dashboard endpoint'leri:
  - Bu ayki kazanılan satış toplamı ve geçen ayla karşılaştırma
  - Kazanma oranı (kazanılan / kapanan fırsat)
  - Aşamalara göre huni raporu
  - Temsilci bazlı performans sıralaması
  - Aylık satış trendi (son 12 ay)
- [x] SQL çalışması: `GROUP BY`, `HAVING`, `SUM`, `COUNT`, window function'lar
- [x] Önce `IMemoryCache` ile cache'le, sonra Redis'e geç (`IDistributedCache` / `HybridCache`)
- [x] Cache invalidation: fırsat güncellenince ilgili cache'i temizle
- [x] Output caching ve response compression
- [x] Rate limiting (yerleşik `RateLimiter` middleware)

**Öğrenilen:** Aggregate sorgular, caching stratejileri (cache-aside, TTL), invalidation, Redis.

**Bitti sayılır:** Dashboard ilk çağrıda veritabanından, sonrakilerde cache'ten geliyor; veri değişince güncelleniyor.

---

## Adım 12 — Hatırlatıcılar ve Canlı Bildirimler

**Hedef:** Arka plan işleri ve gerçek zamanlı iletişim.

- [x] Hangfire kurulumu ve dashboard'u
- [x] Her sabah 09:00: o gün yapılacak aktiviteleri temsilcilere e-postayla gönder (recurring job)
- [x] Kapanış tarihi geçmiş fırsatları işaretle
- [x] E-posta servisi: `IEmailService` + geliştirmede Mailpit/Papercut ile test
- [x] SignalR hub: fırsat sana atanınca ya da aktivite zamanı gelince anlık bildirim
- [x] Bildirimleri veritabanında da sakla (okundu/okunmadı)
- [x] Outbox pattern: e-posta/bildirim işlemleri ana işlemle tutarlı olsun

**Öğrenilen:** Background service, Hangfire, cron ifadeleri, SignalR, WebSocket, outbox pattern.

**Bitti sayılır:** Bir fırsatı başka kullanıcıya atayınca, onun ekranına anında bildirim düşüyor.

---

## Adım 13 — Teklif Hazırlama, PDF ve E-posta

**Hedef:** Gerçek bir iş belgesi üretmek.

- [x] `Quote` ve `QuoteItem` entity'leri; otomatik teklif numarası (ör. TKL-2027-0001)
- [x] Ara toplam, indirim, KDV ve genel toplam hesaplama (domain'de, test edilebilir şekilde)
- [x] QuestPDF ile kurumsal görünümlü teklif PDF'i
- [x] Teklifi PDF ekiyle müşteriye e-postayla gönderme
- [x] Teklif durumu: Taslak → Gönderildi → Kabul/Red
- [x] Teklif kabul edilince fırsatı otomatik "Kazanıldı" yap (domain event)

**Öğrenilen:** Para hesaplamalarında `decimal`, yuvarlama, belge üretimi, servisler arası akış.

**Bitti sayılır:** Bir fırsattan teklif oluşturup PDF olarak indirebiliyor ve e-postayla gönderebiliyorsun.

---

## Adım 14 — Excel İçe/Dışa Aktarma ve Dosyalar

**Hedef:** Toplu veri işlemleri.

- [x] Firma listesini filtrelere göre Excel'e aktar (ClosedXML)
- [x] Excel'den toplu firma/kişi yükleme; satır satır doğrulama ve hata raporu
- [x] Büyük dosyayı arka planda işle (Hangfire) ve bitince bildir
- [x] Toplu ekleme performansı (`AddRange`, `ExecuteUpdate`/`ExecuteDelete`, bulk insert)
- [x] Firmaya dosya ekleme (sözleşme vb.): boyut ve tür kontrolü, güvenli saklama

**Öğrenilen:** Dosya yükleme güvenliği, stream'ler, toplu veri işleme, uzun süren işler.

**Bitti sayılır:** 5.000 satırlık Excel'i yükleyince hatalı satırlar raporlanıyor, doğrular ekleniyor.

---

## Adım 15 — Testler

**Hedef:** Kodun doğru çalıştığını otomatik kanıtlamak.

- [x] Unit test: domain kuralları (aşama geçişleri, teklif hesaplamaları)
- [x] Unit test: Application servisleri (NSubstitute ile mock)
- [x] Integration test: `WebApplicationFactory` ile gerçek HTTP istekleri
- [x] Testcontainers ile gerçek PostgreSQL'e karşı test
- [x] Yetki testleri: temsilci başkasının verisine erişemiyor mu?
- [x] Code coverage raporu

**Öğrenilen:** Test piramidi, AAA deseni, mocking, integration test, testlerin tasarımı nasıl iyileştirdiği.

**Bitti sayılır:** `dotnet test` ile tüm testler geçiyor; kritik iş kuralları test altında.

---

## Adım 16 — Docker, CI/CD ve Yayına Alma

**Hedef:** Projeyi canlıya çıkarmak.

- [x] API için multi-stage `Dockerfile`
- [x] `docker-compose.yml`: API + PostgreSQL + Redis + Mailpit
- [x] Health check endpoint'leri (`/health`)
- [x] Ortam değişkenleriyle yapılandırma (Development / Production)
- [x] GitHub Actions: her push'ta build + test; main'e merge'de Docker image üret
- [ ] Bir VPS'e (veya ücretsiz bir platforma) deploy, Nginx reverse proxy, HTTPS (Let's Encrypt)
  _(Nginx yapılandırması, prod compose ve adım adım kılavuz hazır: docs/DEPLOY.md. Gerçek sunucuya dağıtım henüz yapılmadı.)_
- [ ] Opsiyonel: .NET Aspire ile local orkestrasyon, OpenTelemetry ile izleme

**Öğrenilen:** Containerization, CI/CD, ortam yönetimi, reverse proxy, temel DevOps.

**Bitti sayılır:** Proje herkesin erişebileceği bir adreste çalışıyor ve push'la otomatik güncelleniyor.

---

## Adım 17 — Arayüz (Opsiyonel)

**Hedef:** API'yi kullanan bir ön yüz.

Seçenek A — **ASP.NET Core MVC / Razor:** C# içinde kalırsın, öğrenmesi daha hızlı.
Seçenek B — **React + TypeScript:** _(seçildi: `crm-web/`)_ sektörde daha çok aranıyor, API ile frontend'i tamamen ayırırsın.

- [x] Giriş ekranı ve token yönetimi
- [x] Firma listesi (arama, filtre, sayfalama) ve detay sayfası
- [x] Satış hunisi Kanban'ı (sürükle-bırak ile aşama değiştirme)
- [x] Dashboard grafikleri
- [x] Bildirim zili (SignalR)

---

## Bonus — Yapay Zeka Özellikleri

- [ ] Görüşme notlarını özetleme (OpenAI veya Claude API)
- [ ] Müşteriye e-posta taslağı üretme
- [ ] Doğal dille arama ("İzmir'deki tekstil firmalarının açık fırsatları")
- [ ] Fırsat kazanma ihtimali tahmini (ML.NET ile basit model)

---

## Portföy İçin Son Dokunuşlar

- [ ] README: proje amacı, ekran görüntüleri, mimari diyagram, kullanılan teknolojiler, nasıl çalıştırılır
- [ ] Demo hesapları ve canlı link
- [ ] Anlamlı commit geçmişi (her adım ayrı branch + pull request)
- [ ] Mülakat hazırlığı: her adım için "bunu neden böyle yaptım?" sorusuna 2-3 cümlelik cevap yaz

---

## Tahmini Süre

Haftada 10–15 saat ile:

| Adımlar | Süre |
|---|---|
| 0–4 (temel) | 4–5 hafta |
| 5–9 (mimari ve iş mantığı) | 5–6 hafta |
| 10–14 (ileri özellikler) | 5–6 hafta |
| 15–16 (test ve yayın) | 2–3 hafta |
| 17 (arayüz) | 3–4 hafta |

Toplam yaklaşık **4–6 ay**.
