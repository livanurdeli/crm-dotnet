using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Crm.Api.Common.Errors;

// BEKLENMEYEN hatalar için son savunma hattı (app.UseExceptionHandler()). Beklenen hatalar (bulunamadı, yetki yok,
// iş kuralı) artık exception değil Result olarak dönüyor (bkz. Common/Results/ResultExtensions.cs); buraya sadece
// gerçekten beklenmeyenler düşer: veritabanı çöktü, bir bug, yarış durumunda UNIQUE ihlali.
public class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, title, detail) = exception switch
        {
            // Optimistic concurrency: "UPDATE ... WHERE id = @id AND xmin = @version" 0 satır etkiledi →
            // kayıt, istemci okuduktan sonra başkası tarafından değiştirilmiş. Üzerine yazmak yerine 409.
            DbUpdateConcurrencyException
                => (StatusCodes.Status409Conflict, "Eşzamanlı düzenleme çakışması",
                    "Kayıt siz düzenlerken başka biri tarafından değiştirildi. Güncel hâlini yükleyip tekrar deneyin."),
            // Servisteki "vergi no boş mu?" kontrolü ile kayıt arasında başka bir istek aynı değeri yazarsa
            // veritabanının UNIQUE index'i yakalar; 500 yerine 409 dönelim.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
                => (StatusCodes.Status409Conflict, "Kayıt çakışması", "Aynı değere sahip bir kayıt zaten var."),
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu", (string?)null)
        };

        if (status >= 500)
            logger.LogError(exception, "İşlenmeyen hata: {Method} {Path}", http.Request.Method, http.Request.Path);
        else
            logger.LogWarning("{Title}: {Detail}", title, exception.Message);

        http.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                // İç hata mesajını istemciye gösterme: tablo/kolon adı gibi iç bilgi sızdırabilir.
                Detail = detail
            }
        });
    }
}
