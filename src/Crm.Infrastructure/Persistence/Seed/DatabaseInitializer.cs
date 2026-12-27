using Crm.Application.Common.Security;
using Crm.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Crm.Infrastructure.Persistence.Seed;

public static class DatabaseInitializer
{
    // Uygulama açılırken bir kez çalışır (Program.cs). Migration'ların uygulanmış olması gerekir (dotnet ef database update).
    // - Roller: HER ortamda (yayında da) gerekli; yoksa oluşturulur.
    // - Demo kullanıcılar + örnek veri: sadece Development'ta ve "Seed:DemoPassword" ayarlıysa.
    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();   // DbContext/UserManager Scoped: istek dışında elle scope açıyoruz
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        // Açılışta migration (Adım 16): Database:MigrateOnStartup=true ise. Tek sunuculu kurulumda pratik.
        // Birden çok örnek (replica) aynı anda açılıyorsa veya veritabanı kullanıcısının şema değiştirme yetkisi olmamalıysa
        // bunun yerine dağıtım adımında migration bundle çalıştırılır (bkz. docs/DEPLOY.md).
        if (sp.GetRequiredService<IConfiguration>().GetValue("Database:MigrateOnStartup", false))
        {
            var pending = (await sp.GetRequiredService<CrmDbContext>().Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count > 0)
            {
                logger.LogInformation("{Count} migration uygulanıyor: {Migrations}", pending.Count, string.Join(", ", pending));
                await sp.GetRequiredService<CrmDbContext>().Database.MigrateAsync();
            }
        }

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<int>>>();
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole<int>(role));

        if (!sp.GetRequiredService<IHostEnvironment>().IsDevelopment())
            return;

        var demoPassword = sp.GetRequiredService<IConfiguration>()["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(demoPassword))
        {
            logger.LogWarning("Seed:DemoPassword ayarlı değil; demo kullanıcılar ve örnek veri eklenmedi.");
            return;
        }

        var db = sp.GetRequiredService<CrmDbContext>();
        await DevDataSeeder.SeedAsync(db, sp.GetRequiredService<UserManager<AppUser>>(), demoPassword, logger);

        // Performans çalışması için büyük veri: "--Seed:BulkCompanies=100000" ile açılırsa (bkz. BulkDataSeeder)
        if (int.TryParse(sp.GetRequiredService<IConfiguration>()["Seed:BulkCompanies"], out var bulk) && bulk > 0)
        {
            var ownerIds = await db.Users
                .Where(u => u.Email != "admin@crm.local" && u.Email!.EndsWith("@crm.local"))
                .Select(u => u.Id).ToArrayAsync();
            await BulkDataSeeder.SeedAsync(db, bulk, ownerIds, logger);
        }
    }
}
