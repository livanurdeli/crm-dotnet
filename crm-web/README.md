# CRM arayüzü (Adım 17)

React 19 + TypeScript + Vite. API'yi (`../src/Crm.Api`) kullanan tek sayfalık uygulama.

```bash
# 1) API çalışıyor olmalı (http://localhost:5018): cd .. && dotnet run --project src/Crm.Api
npm install
npm run dev        # http://localhost:5173  — /api ve /hubs istekleri Vite tarafından API'ye proxy'lenir
npm run build      # Tip kontrolü + üretim derlemesi → dist/
npm run lint       # oxlint
```

Farklı API adresi: `CRM_API_URL=http://localhost:8080 npm run dev` (ör. Docker'daki API).
Demo hesapları API'nin seed'inden gelir (README → Adım 4).

## Sayfalar

| Sayfa | Ne yapar | API |
|---|---|---|
| Giriş | E-posta + şifre; yönlendirildiğin sayfaya geri döner | `POST /api/auth/login` |
| Panel | Bu ayın kazancı (önceki ayın aynı dönemiyle), kazanma oranı, açık fırsatlar; aylık trend grafiği (hover + tablo görünümü), huni, liderlik tablosu; para birimi ve dönem seçimi | `/api/dashboard/*` |
| Firmalar | Arama (300 ms debounce), sektör, sıralama, sayfalama — hepsi URL'de; Excel'e aktar | `GET /api/companies`, `/export` |
| Firma detayı | Bilgiler, kişiler, açık fırsatlar; 403/404 ayrı mesaj | `GET /api/companies/{id}` |
| Satış hunisi | Kanban; kartı sürükleyip bırak (veya klavye için "Taşı…" menüsü). Kaybedildi → sebep sorulur | `GET /api/deals/board`, `PATCH /api/deals/{id}/stage` |
| Bildirim zili | Okunmamış sayısı, son 10 bildirim, anlık (SignalR); yeşil nokta = canlı bağlantı | `/api/notifications`, `/hubs/notifications` |

## Tasarım kararları

- **Token'lar** (`src/api/client.ts`): access token sadece bellekte, refresh token `localStorage`'da (sayfa yenilense de
  oturum açık kalsın). 401 → bir kez refresh + isteği tekrarla; eşzamanlı 401'ler tek refresh isteğini paylaşır
  (refresh token tek kullanımlık, iki paralel refresh ikincisini geçersiz kılardı). Çıkışta refresh token sunucuda da iptal edilir.
  Daha güvenli seçenek: refresh token'ı httpOnly cookie'de tutmak (JS hiç göremez, XSS çalamaz) — API tarafında değişiklik ister.
- **İyimser güncelleme** (Kanban): kart hemen taşınır; sunucu reddederse (kural ihlali 422, eşzamanlı değişiklik 409)
  eski yerine döner ve sebep gösterilir. Kurallar sunucuda; arayüz sadece kolaylaştırır.
- **Grafik:** kütüphane yok, SVG. Tek seri → tek renk, legend yok, 0'dan başlayan tek eksen, en yüksek ay doğrudan
  etiketli, her ay için tam yükseklikte hover hedefi; aynı veri "Tablo" ile tablo olarak. Kapsayıcının gerçek piksel
  genişliğinde çizilir (viewBox ile ölçeklemek yazıları da büyütür). Açık/koyu tema `prefers-color-scheme` ile, renkler CSS değişkenlerinde.
- **Erişilebilirlik:** aşama rozetleri renk + metin, sürükle-bırakın klavye karşılığı, odak çerçeveleri, `aria-label`'lar.

## Bilinen eksikler

- Geliştirmede (React StrictMode efektleri iki kez çalıştırır) konsolda bir kez "connection was stopped during negotiation"
  görünür; ilk SignalR bağlantısı hemen kapatılıp yenisi açıldığı içindir, üretim derlemesinde olmaz.
- Kaybedildi sebebi için tarayıcının `prompt` penceresi kullanılıyor; yerine düzgün bir modal yapılabilir.
- Firma oluşturma/düzenleme, kişi/aktivite ekranları, teklif ve içe aktarma arayüzleri yok (API'de var).
- Test yok (Vitest + Testing Library ve Playwright ile uçtan uca test sonraki adım).
