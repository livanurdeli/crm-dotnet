using Crm.Api.Data;                             // CrmDbContext
using Microsoft.EntityFrameworkCore;            // UseNpgsql
using Scalar.AspNetCore;

// ---------- 1) BUILDER: Uygulamayı yapılandırma aşaması ----------
// CreateBuilder yapılandırmayı şu sırayla okur (sonraki öncekini ezer):
// appsettings.json → appsettings.{Ortam}.json → User Secrets (sadece Development) → ortam değişkenleri → komut satırı
var builder = WebApplication.CreateBuilder(args);

// ---------- 2) SERVİS KAYDI ----------
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Connection string'i yapılandırmadan oku. Şifre içerdiği için appsettings'e DEĞİL, User Secrets'a konur:
//   dotnet user-secrets set "ConnectionStrings:Crm" "Host=...;Password=..." --project src/Crm.Api
var connectionString = builder.Configuration.GetConnectionString("Crm")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:Crm bulunamadı. README'deki 'dotnet user-secrets set' adımını uygula.");

// DbContext'i DI container'a "Scoped" (istek başına bir örnek) olarak kaydet ve PostgreSQL kullanacağını söyle.
builder.Services.AddDbContext<CrmDbContext>(options =>
{
    options.UseNpgsql(connectionString);

    if (builder.Environment.IsDevelopment())
    {
        // Logda SQL parametrelerinin GERÇEK değerlerini gösterir (varsayılan: '?').
        // Hassas veri içerebileceği için sadece geliştirmede açılır.
        options.EnableSensitiveDataLogging();
        options.EnableDetailedErrors();         // Hata mesajlarında hangi kolon/değer olduğunu daha ayrıntılı yazar
    }
});

// ---------- 3) BUILD ----------
var app = builder.Build();

// ---------- 4) MIDDLEWARE PIPELINE ----------
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                           // /openapi/v1.json
    app.MapScalarApiReference();                // /scalar
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

// ---------- 5) RUN ----------
app.Run();
