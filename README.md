# crm-dotnet

ASP.NET Core (.NET 10) ile adım adım geliştirilen bir CRM (Müşteri İlişkileri Yönetimi) API'si.
Yol haritası: `../CRM-Yol-Haritasi.md`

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

dotnet ef database update --project src/Crm.Api   # tabloları oluşturur
dotnet run --project src/Crm.Api                  # http://localhost:5018
```

- API dokümantasyonu (Scalar): http://localhost:5018/scalar
- OpenAPI JSON: http://localhost:5018/openapi/v1.json
- Endpoint testleri: `src/Crm.Api/Crm.Api.http` (VS Code REST Client veya Visual Studio)

## Veritabanına bağlanma (DBeaver / pgAdmin)

Host `localhost`, Port `5433`, Database `crm`, User `crm`, Password `.env` içindeki değer.
