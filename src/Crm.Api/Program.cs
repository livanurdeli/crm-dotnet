using Scalar.AspNetCore;                        // MapScalarApiReference() için

// ---------- 1) BUILDER: Uygulamayı yapılandırma aşaması ----------
// CreateBuilder; appsettings.json, ortam değişkenleri, loglama ve Kestrel web sunucusunu hazırlar.
var builder = WebApplication.CreateBuilder(args);

// ---------- 2) SERVİS KAYDI (Dependency Injection container'ı) ----------
// Burada eklenen servisler uygulama boyunca "istenince verilecek" nesnelerdir.
builder.Services.AddControllers();              // Controller sınıflarını bulur, JSON serileştirmeyi ekler
builder.Services.AddOpenApi();                  // OpenAPI (Swagger) dokümanı üretimini ekler

// ---------- 3) BUILD: Servisler kilitlenir, uygulama nesnesi oluşur ----------
var app = builder.Build();

// ---------- 4) MIDDLEWARE PIPELINE: Her HTTP isteği bu sırayla geçer ----------
// Sıra önemlidir! İstek yukarıdan aşağı, cevap aşağıdan yukarı akar.
if (app.Environment.IsDevelopment())            // Sadece geliştirme ortamında dokümantasyonu aç
{
    app.MapOpenApi();                           // /openapi/v1.json adresinde OpenAPI dokümanı
    app.MapScalarApiReference();                // /scalar adresinde etkileşimli API dokümantasyonu
}

app.UseHttpsRedirection();                      // http isteklerini https'e yönlendirir (https profiliyle çalışırken)

app.UseAuthorization();                         // [Authorize] attribute'larını işler (Adım 6'da kullanacağız)

app.MapControllers();                           // Controller'lardaki [Route]/[HttpGet] tanımlarını endpoint olarak ekler

// ---------- 5) RUN: Sunucu başlar ve istekleri dinler (uygulama kapanana kadar burada bekler) ----------
app.Run();
