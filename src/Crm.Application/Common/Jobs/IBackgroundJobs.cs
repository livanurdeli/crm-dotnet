using System.Linq.Expressions;

namespace Crm.Application.Common.Jobs;

// "Bu işi arka planda çalıştır" demek için. Application Hangfire'ı tanımaz; gerçeği Infrastructure'da.
// İfade (Expression) olarak verilir: Hangfire metodu ve argümanlarını veritabanına yazar, sonra bir worker çalıştırır.
// Bu yüzden argümanlar küçük ve serileştirilebilir olmalı (id ver, nesnenin kendisini değil).
public interface IBackgroundJobs
{
    string Enqueue<TJob>(Expression<Func<TJob, Task>> job);
}
