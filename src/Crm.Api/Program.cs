using System.Globalization;
using System.Text.Json.Serialization;            // JsonStringEnumConverter
using Crm.Api.Common.Errors;                    // GlobalExceptionHandler
using Crm.Api.Common.Hosting;                   // Reverse proxy, health check endpoint'leri
using Crm.Api.Common.OpenApi;                   // BearerSecuritySchemeTransformer
using Crm.Api.Common.Performance;               // AddApiPerformance
using Crm.Api.Common.Security;                  // AddApiSecurity
using Crm.Api.Common.Validation;                // FluentValidationFilter
using Crm.Application;                          // AddApplication
using Crm.Infrastructure;                       // AddInfrastructure
using Crm.Infrastructure.Persistence.Seed;      // InitializeDatabaseAsync
using Crm.Infrastructure.BackgroundJobs;        // HangfireSetup
using Crm.Api.Hubs;                             // NotificationHub
using Crm.Application.Notifications;            // IRealtimeNotifier
using Hangfire;
using Microsoft.AspNetCore.SignalR;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;                 // ApiBehaviorOptions
using Scalar.AspNetCore;
using Serilog;

// ---------- 0) BOOTSTRAP LOGGER ----------
// Uygulama ayağa kalkmadan (appsettings okunmadan) önce oluşan hataları da loglayabilmek için geçici, basit bir logger.
// Aşağıda UseSerilog asıl yapılandırmayla (appsettings.json → "Serilog") bunun yerini alır.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    // ---------- 1) BUILDER: Uygulamayı yapılandırma aşaması ----------
    // CreateBuilder yapılandırmayı şu sırayla okur (sonraki öncekini ezer):
    // appsettings.json → appsettings.{Ortam}.json → User Secrets (sadece Development) → ortam değişkenleri → komut satırı
    var builder = WebApplication.CreateBuilder(args);

    // Serilog'u ASP.NET'in log sistemi olarak kullan. Seviye, sink'ler (konsol + dosya) appsettings'teki "Serilog" bölümünden gelir.
    // Artık appsettings'teki "Logging" bölümü kullanılmaz.
    builder.Services.AddSerilog((services, config) => config
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());              // İstek bazlı bilgiler (RequestId, TraceId) her log satırına eklenir

    // ---------- 2) SERVİS KAYDI ----------
    builder.Services.AddControllers(options =>
        {
            // Her action'dan önce FluentValidation çalışsın (geçersizse 400, action'a hiç girilmez)
            options.Filters.Add<FluentValidationFilter>();
            // Nullable açıkken MVC "string Name" gibi alanları kendiliğinden [Required] sayar ve kendi İngilizce mesajını üretir.
            // Kapatıyoruz: tüm kurallar tek yerde, validator'larda olsun.
            options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            // Model binding'in hazır İngilizce mesajlarını Türkçeleştir (bozuk JSON, boş gövde, yanlış tipte değer)
            var messages = options.ModelBindingMessageProvider;
            messages.SetMissingRequestBodyRequiredValueAccessor(() => "İstek gövdesi boş olamaz.");
            messages.SetUnknownValueIsInvalidAccessor(field => $"'{field}' alanının değeri geçersiz.");
            messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Gönderilen değer geçersiz.");
            messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"'{value}', '{field}' alanı için geçerli bir değer değil.");
            messages.SetValueMustNotBeNullAccessor(value => $"'{value}' değeri null olamaz.");
        })
        .AddJsonOptions(o =>
        {
            // Enum'ları JSON'da sayı (2) yerine metin ("Proposal") olarak yaz/oku
            o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            // Bozuk JSON'da serileştiricinin ham mesajını ("could not be converted to System.Nullable`1[Crm.Api.Models...]")
            // istemciye gösterme: iç tip adlarını sızdırır. Yerine genel bir mesaj döner.
            o.AllowInputFormatterExceptionMessages = false;
        });

    // [ApiController]'ın kendi otomatik 400'ünü kapat: model binding hataları (bozuk JSON) da FluentValidationFilter'dan
    // geçsin, böylece TÜM 400'ler aynı biçimde ve Türkçe başlıkla döner.
    builder.Services.Configure<ApiBehaviorOptions>(o => o.SuppressModelStateInvalidFilter = true);
    // OpenAPI dokümanı üretici MVC'nin değil Minimal API'nin JSON ayarlarını okur; enum'ların dokümanda da
    // metin olarak görünmesi için aynı converter'ı oraya da ekliyoruz (yoksa Scalar "integer" gösterir).
    builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

    builder.Services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecuritySchemeTransformer>());   // Scalar'da token girilebilsin

    // FluentValidation'ın hazır mesajları Türkçe: "'Name' boş olmamalı." (validator'lar AddApplication'da kaydediliyor)
    ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("tr");

    // Hata yönetimi: yakalanmayan her exception GlobalExceptionHandler'a gider, ProblemDetails JSON'u döner.
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    {
        // UseStatusCodePages'in gövdesiz 401/403'ler için ürettiği başlık İngilizce ("Unauthorized"); Türkçeleştir.
        // Sadece başlık yoksa ya da varsayılan İngilizce başlıksa değiştiriyoruz (servislerin kendi başlığı korunur).
        ctx.ProblemDetails.Title = ctx.ProblemDetails.Status switch
        {
            StatusCodes.Status401Unauthorized when ctx.ProblemDetails.Title is null or "Unauthorized" => "Giriş yapmanız gerekiyor",
            StatusCodes.Status403Forbidden when ctx.ProblemDetails.Title is null or "Forbidden" => "Yetkiniz yok",
            StatusCodes.Status404NotFound when ctx.ProblemDetails.Title is null or "Not Found" => "Bulunamadı",
            _ => ctx.ProblemDetails.Title
        };
    });

    // Katmanlar: her biri kendi servislerini kendisi kaydeder; Program.cs sadece "bağlar" (composition root)
    builder.Services.AddApplication();                                              // Servisler, validator'lar, erişim kapsamı
    builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);  // DbContext, Identity, JWT üretimi
    builder.Services.AddApiSecurity();                                              // JWT doğrulama, policy'ler, mevcut kullanıcı
    builder.Services.AddApiPerformance(builder.Configuration);                      // Output cache, sıkıştırma, rate limiting (Adım 11)
    builder.Services.AddReverseProxySupport(builder.Configuration);                 // Nginx arkasında gerçek IP/şema (Adım 16)
    builder.Services.AddPersistentDataProtection(builder.Configuration);            // Container'da kalıcı şifreleme anahtarları
    builder.Services.AddWebCors(builder.Configuration);                             // Ayrı adresteki arayüz için (Adım 17)

    // SignalR (Adım 12): anlık bildirimler. Application'daki IRealtimeNotifier'ın gerçeği burada (hub Api'de yaşıyor).
    builder.Services.AddSignalR()
        .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddSingleton<IUserIdProvider, SubUserIdProvider>();
    builder.Services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();

    // ---------- 3) BUILD ----------
    // Development'ta ValidateScopes + ValidateOnBuild açıktır: Singleton bir servis Scoped bir servise bağımlıysa
    // (captive dependency) uygulama burada hata verir, sorun yayına çıkmadan yakalanır.
    var app = builder.Build();

    // ---------- 4) MIDDLEWARE PIPELINE ----------
    // Sıra önemli: istek yukarıdan aşağı, yanıt aşağıdan yukarı geçer.
    // İstek loglayıcı EN DIŞTA: exception handler hatayı çevirdikten SONRAKİ son durum kodunu görsün.
    app.UseReverseProxySupport();               // EN BAŞTA: sonraki her şey (log, rate limit, HTTPS) gerçek IP ve şemayı görsün
    app.UseSerilogRequestLogging();             // Her istek için TEK özet satır: "HTTP GET /api/companies responded 200 in 12 ms"
    app.UseResponseCompression();               // Yanıtı yazan her şeyden ÖNCE: altındakilerin çıktısını sıkıştırır
    app.UseExceptionHandler();                  // Altındaki her şeyin exception'larını yakalar
    app.UseStatusCodePages();                   // Gövdesiz 401/403/404'lere de ProblemDetails gövdesi yazar (JwtBearer boş 401 döner)

    if (app.Environment.IsDevelopment())
    {
        // Fallback policy herkesi girişe zorluyor; dokümantasyon sayfaları token'sız açılabilsin
        app.MapOpenApi().AllowAnonymous();                          // /openapi/v1.json
        app.MapScalarApiReference().AllowAnonymous();               // /scalar
    }

    app.UseHttpsRedirection();
    app.UseCors(HostingExtensions.CorsPolicy);  // Authentication'dan ÖNCE: tarayıcının ön kontrol (OPTIONS) isteği token taşımaz
    app.UseAuthentication();                    // Token'ı doğrula → HttpContext.User'ı doldur ("kimsin?")
    app.UseAuthorization();                     // Policy'leri uygula ("buna yetkin var mı?") — Authentication'dan SONRA
    app.UseRateLimiter();                       // Authentication'dan SONRA: kullanıcı başına limit için "sub" claim'i lazım
    app.UseOutputCache();                       // Authorization'dan SONRA: yetkisiz istek cache'ten yanıt alamasın
    app.MapControllers();
    app.MapHub<NotificationHub>(NotificationHub.Path);
    app.MapHealthEndpoints();                   // /health/live, /health/ready (Adım 16; anonim)

    // Hangfire paneli: işler, zamanlamalar, hatalar. Hangfire'ın kendi yetki filtresi var (varsayılan: sadece localhost'tan);
    // JWT tarayıcı gezintisinde gönderilemediği için fallback policy'den muaf tutuyoruz. Yayında açmak için
    // Hangfire:Dashboard=true + kendi IDashboardAuthorizationFilter'ı (ör. cookie/basic auth) gerekir.
    if (app.Environment.IsDevelopment() || app.Configuration.GetValue("Hangfire:Dashboard", false))
        app.MapHangfireDashboard("/hangfire", new DashboardOptions { DashboardTitle = "CRM Arka Plan İşleri" }).AllowAnonymous();
    if (app.Configuration.GetValue("Hangfire:Enabled", true))
        HangfireSetup.RegisterRecurringJobs(app.Services.GetRequiredService<IRecurringJobManager>());

    // ---------- 5) VERİTABANI BAŞLANGIÇ VERİSİ ----------
    // Roller her ortamda; demo kullanıcılar ve örnek veri sadece Development'ta (bkz. Infrastructure/Persistence/Seed)
    await app.Services.InitializeDatabaseAsync();

    // ---------- 6) RUN ----------
    await app.RunAsync();
}
// "dotnet ef" komutları uygulamayı Build()'e kadar çalıştırıp HostAbortedException ile durdurur; bu bir hata değil.
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Uygulama başlatılamadı");
}
finally
{
    Log.CloseAndFlush();                        // Dosyaya yazılmayı bekleyen log satırlarını kaybetme
}

// Integration testlerin (WebApplicationFactory<Program>) bu sınıfa erişebilmesi için. Top-level statements derleyicinin
// ürettiği Program sınıfı "internal"dır; partial ile public yapıyoruz.
public partial class Program;
