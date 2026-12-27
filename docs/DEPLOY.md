# Yayına alma (Adım 16)

Bu belge, CRM API'sini tek bir Linux VPS'te (Ubuntu 24.04, 2 GB RAM yeterli) Docker + Nginx + Let's Encrypt ile
çalıştırmayı anlatır. CI imajı GitHub Container Registry'ye (ghcr.io) koyar; sunucu oradan çeker.

## 0. Önkoşullar

- Bir alan adı ve `crm.ornek.com → sunucu IP` A kaydı
- Sunucuda Docker: `curl -fsSL https://get.docker.com | sh`
- Güvenlik duvarı: sadece 22, 80, 443 açık (`ufw allow OpenSSH && ufw allow 80,443/tcp && ufw enable`)
- GitHub'da repo; `main`'e push edildiğinde `.github/workflows/ci.yml` imajı `ghcr.io/<kullanici>/<repo>/crm-api` olarak yayınlar.
  İmaj özel (private) ise sunucuda bir kez: `docker login ghcr.io -u <kullanici>` (şifre: `read:packages` yetkili token)

## 1. Dosyalar

```bash
sudo mkdir -p /opt/crm && cd /opt/crm
# Repodan sadece deploy/ klasörü gerekir:
#   deploy/docker-compose.prod.yml → /opt/crm/docker-compose.yml
#   deploy/nginx/crm.conf          → /opt/crm/nginx/crm.conf   (içindeki crm.example.com'u değiştir)
```

`/opt/crm/.env` (izinler: `chmod 600 .env`):

```dotenv
GHCR_REPOSITORY=kullanici/repo
API_TAG=latest
POSTGRES_PASSWORD=<openssl rand -base64 32>
JWT_KEY=<openssl rand -base64 48>
SMTP_HOST=smtp.saglayici.com
SMTP_PORT=587
SMTP_USER=...
SMTP_PASSWORD=...
SMTP_FROM=crm@ornek.com
MIGRATE_ON_STARTUP=true
```

Ortam değişkeni ↔ appsettings eşlemesi: `__` (çift alt çizgi) = `:`. Örn. `Email__Password` → `Email:Password`.
Diğer ayarlanabilirler: `Company__Name/Address/...` (PDF başlığı), `ReverseProxy__KnownNetwork` (ör. `172.18.0.0/16`),
`Hangfire__Dashboard`, `Serilog__MinimumLevel__Default`.

## 2. HTTPS sertifikası (Let's Encrypt)

Nginx sertifika olmadan 443 bloğunu açamaz; ilk sertifikayı almak için 443 bloğunu geçici olarak yorum satırı yap:

```bash
docker compose up -d nginx
docker run --rm -v ./certbot/conf:/etc/letsencrypt -v ./certbot/www:/var/www/certbot certbot/certbot \
  certonly --webroot -w /var/www/certbot -d crm.ornek.com --email sen@ornek.com --agree-tos --no-eff-email
# 443 bloğunu geri aç
docker compose up -d
```

Yenileme (90 günde bir; cron ile ayda bir):
`0 4 1 * * cd /opt/crm && docker run --rm -v ./certbot/conf:/etc/letsencrypt -v ./certbot/www:/var/www/certbot certbot/certbot renew && docker compose exec nginx nginx -s reload`

## 3. Veritabanı migration'ları

İki yol:

1. **Açılışta** (`MIGRATE_ON_STARTUP=true`): API başlarken bekleyen migration'ları uygular. Tek sunucu için en basiti.
2. **Ayrı adım (önerilen, çok sunuculu kurulumda şart):** migration bundle tek başına çalışan bir dosyadır:
   ```bash
   dotnet ef migrations bundle -p src/Crm.Infrastructure -s src/Crm.Api -r linux-x64 -o efbundle
   ./efbundle --connection "Host=...;Database=crm;Username=crm;Password=..."
   ```
   Bunu CI'da veya dağıtım betiğinde, yeni imajı başlatmadan ÖNCE çalıştırırsın; uygulamanın veritabanı kullanıcısına
   şema değiştirme yetkisi vermek de gerekmez.

## 4. Güncelleme

```bash
cd /opt/crm && docker compose pull api && docker compose up -d api
```

Geri dönüş: `.env`'de `API_TAG=<önceki kısa sha>` (ghcr'deki etiket) ve aynı komut.

## 5. Kontrol

- `curl https://crm.ornek.com/health/live` → `Healthy`
- `curl https://crm.ornek.com/health/ready` → `{"status":"Healthy","checks":{"postgres":...,"redis":...}}`
  (Redis kapalıysa `Degraded` ama 200: API önbelleksiz de çalışır)
- Loglar: `docker compose logs -f api`
- Hangfire paneli dışarıya kapalı. SSH tüneliyle: API'ye geçici `ports: ["127.0.0.1:8080:8080"]` ekleyip
  `ssh -L 8080:localhost:8080 sunucu`, `Hangfire__Dashboard=true` → http://localhost:8080/hangfire

## 6. Yedekleme

```bash
# Her gece 03:00, 14 gün sakla
0 3 * * * cd /opt/crm && docker compose exec -T postgres pg_dump -U crm -Fc crm > /opt/backup/crm-$(date +\%F).dump && find /opt/backup -name 'crm-*.dump' -mtime +14 -delete
```

Geri yükleme: `docker compose exec -T postgres pg_restore -U crm -d crm --clean < crm-2027-01-15.dump`.
`appdata` volume'unu da (firma ekleri, Data Protection anahtarları) yedekle.

## Bilinen eksikler / sonraki adımlar

- Data Protection anahtarları volume'da şifrelenmeden duruyor (log'daki "No XML encryptor configured" uyarısı).
  Gerekirse `ProtectKeysWithCertificate` ile bir sertifikayla şifrelenir.
- Tek sunucu: dosya ekleri yerel diskte. Birden fazla API örneğine çıkılırsa `IFileStorage` için S3/Azure Blob
  uygulaması ve SignalR için Redis backplane (`AddStackExchangeRedis`) gerekir.
- İzleme: OpenTelemetry (iz, metrik) ve .NET Aspire bu adımda yapılmadı (yol haritasında opsiyonel).
