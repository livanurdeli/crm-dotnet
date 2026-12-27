using Bogus;
using Crm.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Crm.Infrastructure.Persistence.Seed;

// Performans çalışması için büyük veri (Adım 8): N firma + N fırsat. Sadece Development'ta ve açıkça istendiğinde çalışır:
//   dotnet run --project src/Crm.Api -- --Seed:BulkCompanies=100000
//
// Neden EF Core (AddRange + SaveChanges) değil de COPY? EF her satır için INSERT üretir (gruplasa bile parametreli
// çok satırlı INSERT'ler). PostgreSQL'in COPY komutu satırları ikili (binary) akış olarak tek seferde alır:
// 100.000 satır EF ile ~10-20 sn, COPY ile ~1 sn. Bedeli: change tracking, interceptor'lar ve doğrulama YOK; veriyi
// kendin doğru üretmelisin. Toplu yükleme (import, seed, ETL) için doğru araç bu (bkz. Adım 14).
public static class BulkDataSeeder
{
    private const string Marker = "[Toplu]";        // Toplu veriyi tanımak/silmek için ad öneki

    private static readonly string[] Industries =
        ["Tekstil", "Yazılım", "Lojistik", "Gıda", "İnşaat", "Otomotiv", "Sağlık", "Enerji", "Perakende", "Danışmanlık",
         "Turizm", "Eğitim", "Tarım", "Kimya", "Medya", "Finans", "Mobilya", "Elektronik", "Madencilik", "Telekom"];

    private static readonly string[] Suffixes = ["A.Ş.", "Ltd. Şti.", "San. ve Tic. A.Ş.", "Holding A.Ş."];

    private static readonly string[] DealTopics =
        ["CRM kurulumu", "Lisans yenileme", "Yıllık bakım sözleşmesi", "Ek kullanıcı lisansı", "Entegrasyon projesi",
         "Eğitim programı", "Raporlama modülü", "Mobil erişim paketi", "Bulut taşıma", "Danışmanlık paketi"];

    public static async Task SeedAsync(CrmDbContext db, int count, int[] ownerIds, ILogger logger, CancellationToken ct = default)
    {
        var existing = await db.Companies.CountAsync(c => c.Name.StartsWith(Marker), ct);
        if (existing >= count)
        {
            logger.LogInformation("Toplu veri zaten var ({Count} firma); atlandı.", existing);
            return;
        }

        var started = System.Diagnostics.Stopwatch.StartNew();
        var random = new Random(42);
        var faker = new Faker("tr") { Random = new Randomizer(42) };
        var now = DateTime.UtcNow;
        var toAdd = count - existing;

        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            // ---------- Firmalar ----------
            await using (var writer = await conn.BeginBinaryImportAsync(
                "COPY companies (name, industry, tax_number, phone, address, created_at, owner_id) FROM STDIN (FORMAT BINARY)", ct))
            {
                for (var i = 0; i < toAdd; i++)
                {
                    var industry = Industries[random.Next(Industries.Length)];
                    await writer.StartRowAsync(ct);
                    await writer.WriteAsync($"{Marker} {faker.Name.LastName().Trim()} {industry} {Suffixes[random.Next(Suffixes.Length)]} {existing + i + 1}", NpgsqlDbType.Varchar, ct);
                    await writer.WriteAsync(industry, NpgsqlDbType.Varchar, ct);
                    await writer.WriteAsync((9_000_000_000L + existing + i).ToString(), NpgsqlDbType.Varchar, ct);  // Benzersiz 10 hane
                    await writer.WriteAsync($"0{random.Next(200, 599)} {random.Next(100, 999)} {random.Next(10, 99)} {random.Next(10, 99)}", NpgsqlDbType.Varchar, ct);
                    await writer.WriteNullAsync(ct);
                    await writer.WriteAsync(now.AddMinutes(-random.Next(0, 3 * 365 * 24 * 60)), NpgsqlDbType.TimestampTz, ct);  // Son 3 yıl
                    await writer.WriteAsync(ownerIds[i % ownerIds.Length], NpgsqlDbType.Integer, ct);
                }
                await writer.CompleteAsync(ct);         // Complete çağrılmazsa COPY geri alınır (hiç satır yazılmaz)
            }

            // Fırsatlar için az önce eklenen firmaların id ve sahiplerini oku
            var companies = new List<(int Id, int OwnerId, DateTime CreatedAt)>(toAdd);
            await using (var cmd = new NpgsqlCommand(
                "SELECT id, owner_id, created_at FROM companies WHERE name LIKE '[Toplu]%' ORDER BY id DESC LIMIT @n", conn))
            {
                cmd.Parameters.AddWithValue("n", toAdd);
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                    companies.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetDateTime(2)));
            }

            // ---------- Fırsatlar (firma başına ortalama 1) ----------
            var stages = Enum.GetValues<DealStage>();
            string[] currencies = ["TRY", "TRY", "TRY", "TRY", "TRY", "TRY", "TRY", "USD", "USD", "EUR"];   // ~%70 TRY
            await using (var writer = await conn.BeginBinaryImportAsync(
                "COPY deals (title, amount, currency, stage, expected_close_date, created_at, owner_id, company_id, closed_at, lost_reason) FROM STDIN (FORMAT BINARY)", ct))
            {
                for (var i = 0; i < toAdd; i++)
                {
                    var company = companies[random.Next(companies.Count)];
                    var createdAt = company.CreatedAt.AddDays(random.Next(0, 60));
                    if (createdAt > now) createdAt = now;
                    var stage = stages[random.Next(stages.Length)];
                    DateTime? closedAt = stage is DealStage.Won or DealStage.Lost ? createdAt.AddDays(random.Next(1, 90)) : null;
                    if (closedAt > now) closedAt = now;
                    await writer.StartRowAsync(ct);
                    await writer.WriteAsync(DealTopics[random.Next(DealTopics.Length)], NpgsqlDbType.Varchar, ct);
                    await writer.WriteAsync(Math.Round((decimal)(random.NextDouble() * 1_990_000 + 10_000), 2), NpgsqlDbType.Numeric, ct);
                    await writer.WriteAsync(currencies[random.Next(currencies.Length)], NpgsqlDbType.Varchar, ct);
                    await writer.WriteAsync(stage.ToString(), NpgsqlDbType.Varchar, ct);
                    await writer.WriteAsync(DateOnly.FromDateTime(now.AddDays(random.Next(-365, 180))), NpgsqlDbType.Date, ct);
                    await writer.WriteAsync(createdAt, NpgsqlDbType.TimestampTz, ct);
                    await writer.WriteAsync(company.OwnerId, NpgsqlDbType.Integer, ct);   // Fırsatın sahibi = firmanın sahibi
                    await writer.WriteAsync(company.Id, NpgsqlDbType.Integer, ct);
                    if (closedAt is null) await writer.WriteNullAsync(ct); else await writer.WriteAsync(closedAt.Value, NpgsqlDbType.TimestampTz, ct);
                    if (stage == DealStage.Lost) await writer.WriteAsync("Fiyat yüksek bulundu", NpgsqlDbType.Varchar, ct); else await writer.WriteNullAsync(ct);
                }
                await writer.CompleteAsync(ct);
            }

            // Tarihçesi olmayan fırsatlar için ilk satır (oluşturulma) + mevcut aşamaya geçiş: set-based tek SQL
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO deal_stage_history (deal_id, from_stage, to_stage, changed_by_id, changed_at)
                SELECT d.id, NULL, 'New', d.owner_id, d.created_at FROM deals d
                WHERE NOT EXISTS (SELECT 1 FROM deal_stage_history h WHERE h.deal_id = d.id);
                INSERT INTO deal_stage_history (deal_id, from_stage, to_stage, note, changed_by_id, changed_at)
                SELECT d.id, 'New', d.stage, d.lost_reason, d.owner_id, COALESCE(d.closed_at, d.created_at + interval '1 day') FROM deals d
                WHERE d.stage <> 'New' AND NOT EXISTS (SELECT 1 FROM deal_stage_history h WHERE h.deal_id = d.id AND h.from_stage IS NOT NULL);
                """, ct);

            // İstatistikleri güncelle: planlayıcı (query planner) tablonun artık 100.000 satır olduğunu bilsin
            await db.Database.ExecuteSqlRawAsync("ANALYZE companies; ANALYZE deals; ANALYZE deal_stage_history;", ct);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        logger.LogInformation("Toplu veri eklendi: {Companies} firma + {Deals} fırsat, {Elapsed} ms",
            toAdd, toAdd, started.ElapsedMilliseconds);
    }
}
