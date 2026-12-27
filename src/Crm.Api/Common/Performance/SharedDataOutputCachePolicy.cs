using Microsoft.AspNetCore.OutputCaching;

namespace Crm.Api.Common.Performance;

// OUTPUT CACHING: endpoint'in ürettiği HTTP YANITININ kendisi (JSON baytları) saklanır; sonraki istekte controller,
// servis, veritabanı hiç çalışmaz. HybridCache'ten farkı: o veriyi saklar (servis içinde), bu tüm yanıtı (pipeline'da).
//
// ASP.NET'in varsayılan politikası "Authorization" başlığı olan istekleri ASLA cache'lemez: kullanıcıya özel yanıtı
// başkasına göstermek güvenlik açığıdır. Bu politika o kuralı SADECE herkese aynı olan veriler için gevşetir
// (ürün kataloğu: her giriş yapmış kullanıcı aynı listeyi görür). Kullanıcıya/kapsama göre değişen bir endpoint'e
// (firmalar, dashboard) bu politika ASLA uygulanmamalı.
public sealed class SharedDataOutputCachePolicy : IOutputCachePolicy
{
    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken ct)
    {
        var request = context.HttpContext.Request;
        var cacheable = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
        context.EnableOutputCaching = true;
        context.AllowCacheLookup = cacheable;
        context.AllowCacheStorage = cacheable;
        context.AllowLocking = true;                                    // Aynı anda gelen istekler tek hesaplamayı bekler
        context.CacheVaryByRules.QueryKeys = "*";                       // ?page=2 ile ?page=3 ayrı girdiler
        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken ct) => ValueTask.CompletedTask;

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken ct)
    {
        // Sadece başarılı yanıtları sakla (bir hata yanıtı 5 dk boyunca herkese dönmesin)
        if (context.HttpContext.Response.StatusCode != StatusCodes.Status200OK)
            context.AllowCacheStorage = false;
        return ValueTask.CompletedTask;
    }
}
