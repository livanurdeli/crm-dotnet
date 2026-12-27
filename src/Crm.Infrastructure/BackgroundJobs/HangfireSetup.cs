using Crm.Application.Jobs;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Infrastructure.BackgroundJobs;

// HANGFIRE: arka plan işlerini veritabanında (PostgreSQL, "hangfire" şeması) saklayan iş kuyruğu.
// BackgroundService'ten (OutboxProcessor) farkı: işler kalıcıdır (uygulama çökse de kaybolmaz), başarısız olan
// otomatik yeniden denenir, cron ile zamanlanabilir ve /hangfire panelinden izlenir.
public static class HangfireSetup
{
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration, string connectionString)
    {
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions { SchemaName = "hangfire", PrepareSchemaIfNecessary = true }));

        // İşleri çalıştıran sunucu (aynı süreç içinde). Testlerde kapatılır: Hangfire:Enabled=false
        if (configuration.GetValue("Hangfire:Enabled", true))
            services.AddHangfireServer(o =>
            {
                o.WorkerCount = 2;                      // Paralel iş sayısı; küçük bir CRM için yeterli
                o.SchedulePollingInterval = TimeSpan.FromSeconds(15);
            });
        return services;
    }

    // Tekrarlayan işler. Cron: "dakika saat gün ay haftanın-günü". AddOrUpdate idempotent: her açılışta aynı id ile günceller.
    public static void RegisterRecurringJobs(IRecurringJobManager jobs)
    {
        var istanbul = new RecurringJobOptions { TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul") };

        jobs.AddOrUpdate<DailyAgendaJob>("daily-agenda", j => j.RunAsync(CancellationToken.None), "0 9 * * *", istanbul);       // Her gün 09:00
        jobs.AddOrUpdate<OverdueDealsJob>("overdue-deals", j => j.RunAsync(CancellationToken.None), "30 0 * * *", istanbul);    // Her gün 00:30
        jobs.AddOrUpdate<ActivityReminderJob>("activity-reminders", j => j.RunAsync(CancellationToken.None), Cron.Minutely(), istanbul);
    }
}
