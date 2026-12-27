# syntax=docker/dockerfile:1
# CRM API imajı — multi-stage build (Adım 16)
#   docker build -t crm-api .
# 1. aşama (build): SDK imajı (~900 MB) ile derle ve yayınla.
# 2. aşama (runtime): sadece ASP.NET çalışma zamanı (~230 MB) + yayınlanan dosyalar. SDK, kaynak kod, NuGet önbelleği
#    son imaja GİRMEZ → küçük imaj, daha az saldırı yüzeyi.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
# Hedef mimari (docker buildx otomatik verir: amd64 / arm64). RID ile yayınlamak, QuestPDF gibi paketlerin
# Windows/macOS native kütüphanelerini imaja koymaz (ölçüldü: ~75 MB tasarruf).
ARG TARGETARCH
WORKDIR /src

# Önce SADECE proje dosyaları + restore. Docker her satırı katman (layer) olarak önbelleğe alır: kod değişip csproj
# değişmediyse restore katmanı önbellekten gelir, paketler her derlemede yeniden indirilmez.
COPY global.json Directory.Build.props Crm.slnx ./
COPY src/Crm.Domain/Crm.Domain.csproj src/Crm.Domain/
COPY src/Crm.Application/Crm.Application.csproj src/Crm.Application/
COPY src/Crm.Infrastructure/Crm.Infrastructure.csproj src/Crm.Infrastructure/
COPY src/Crm.Api/Crm.Api.csproj src/Crm.Api/
RUN dotnet restore src/Crm.Api/Crm.Api.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/Crm.Api/Crm.Api.csproj -c Release -o /app/publish --no-restore -a $TARGETARCH --self-contained false /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Yazılabilir klasörler: log dosyaları, yüklenen dosyalar ve Data Protection anahtarları (/data volume olarak bağlanır). Uygulama root DEĞİL, imajın
# hazır "app" kullanıcısıyla ($APP_UID) çalışır: container ele geçirilse bile root yetkisi yok.
RUN mkdir -p /app/logs /data/uploads /data/keys && chown -R $APP_UID /app/logs /data

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    Storage__LocalPath=/data/uploads \
    DataProtection__KeysPath=/data/keys \
    DOTNET_gcServer=0
USER $APP_UID
EXPOSE 8080
VOLUME ["/data"]
ENTRYPOINT ["dotnet", "Crm.Api.dll"]
