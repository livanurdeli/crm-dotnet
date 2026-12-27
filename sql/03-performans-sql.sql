-- 03-performans-sql.sql — Adım 8: index türleri, execution plan (EXPLAIN ANALYZE), offset vs keyset
-- Önce büyük veriyi üret:  dotnet run --project src/Crm.Api -- --Seed:BulkCompanies=100000
-- Çalıştırma:  docker exec -i crm_postgres psql -U crm -d crm < sql/03-performans-sql.sql
--
-- EXPLAIN ANALYZE sorguyu GERÇEKTEN çalıştırır ve planın her adımında harcanan süreyi yazar. Okurken bak:
--   Seq Scan            → tablonun tamamı okundu (küçük tabloda sorun değil, 100.000 satırda pahalı)
--   Index Scan          → index'te doğru yere gidildi, sonra tablodan satır okundu
--   Index Only Scan     → gereken her kolon index'te var, tabloya hiç gidilmedi (en hızlı)
--   Bitmap Index/Heap   → index'ten eşleşen satırların haritası çıkarıldı, sonra toplu okundu (çok satır eşleşince)
--   Sort Method: external merge Disk → sıralama belleğe sığmadı, diske taştı
--   Rows Removed by Filter → okunup ATILAN satır sayısı; büyükse index eksik demektir

\timing on

-- =====================================================================
-- 1) Tablo ve index boyutları
-- =====================================================================
SELECT relname AS tablo, n_live_tup AS satir,
       pg_size_pretty(pg_relation_size(relid)) AS tablo_boyutu,
       pg_size_pretty(pg_indexes_size(relid)) AS index_boyutu
FROM pg_stat_user_tables WHERE relname IN ('companies', 'deals') ORDER BY relname;

SELECT indexname, indexdef FROM pg_indexes WHERE tablename IN ('companies', 'deals') ORDER BY tablename, indexname;

-- =====================================================================
-- 2) B-TREE: eşitlik, aralık ve sıralama
-- =====================================================================
-- Bileşik index (industry, name): önce sektör eşitliği, sonra ada göre sıralı → sıralama adımı yok
EXPLAIN ANALYZE
SELECT id, name FROM companies WHERE industry = 'Lojistik' ORDER BY name LIMIT 20;

-- Aynı index sadece İKİNCİ kolonla (name) kullanılamaz: soldan sağa okunur (telefon rehberi soyad-ad gibi)
EXPLAIN ANALYZE
SELECT id FROM companies WHERE name = 'x';

-- =====================================================================
-- 3) TRIGRAM (GIN): metnin içinde arama
-- =====================================================================
-- B-tree "LIKE 'abc%'" (baştan eşleşme) için işe yarar, "LIKE '%abc%'" için yaramaz. pg_trgm metni
-- 3 harflik parçalara böler; GIN index "bu parça hangi satırlarda geçiyor" listesini tutar.
SELECT show_trgm('yazılım');

EXPLAIN ANALYZE
SELECT count(*) FROM companies WHERE lower(name) LIKE '%yazılım%';

-- İfade index'i lower(name) üzerinde: sorgu "name ILIKE" yazarsa bu index KULLANILMAZ (ifade aynı olmalı)
EXPLAIN ANALYZE
SELECT count(*) FROM companies WHERE name ILIKE '%yazılım%';

-- Index'i geçici olarak devre dışı bırakıp farkı gör (transaction geri alınır, index silinmez)
BEGIN;
DROP INDEX ix_companies_name_trgm;
EXPLAIN ANALYZE SELECT count(*) FROM companies WHERE lower(name) LIKE '%yazılım%';
ROLLBACK;

-- =====================================================================
-- 4) OFFSET vs KEYSET
-- =====================================================================
-- OFFSET 80000: veritabanı 80.020 satırı okuyup ilk 80.000'ini atar. Sayfa derinleştikçe yavaşlar.
EXPLAIN ANALYZE
SELECT id, name FROM companies ORDER BY created_at DESC, id DESC LIMIT 20 OFFSET 80000;

-- Keyset: son görülen satırdan devam. Index'te doğrudan o noktaya gidilir; derinlik fark etmez.
-- Satır karşılaştırması (row value) en temiz hâli:
EXPLAIN ANALYZE
SELECT id, name FROM companies
WHERE (created_at, id) < (now() - interval '2 years', 50000)
ORDER BY created_at DESC, id DESC LIMIT 20;

-- EF Core'un ürettiği OR biçimi index aralığına çevrilemiyor → yavaş:
EXPLAIN ANALYZE
SELECT id FROM companies
WHERE created_at < now() - interval '2 years' OR (created_at = now() - interval '2 years' AND id < 50000)
ORDER BY created_at DESC, id DESC LIMIT 20;

-- Başına "created_at <= x" eklenince index aralığı olur (CompanyService.GetFeedAsync bunu yapar):
EXPLAIN ANALYZE
SELECT id FROM companies
WHERE created_at <= now() - interval '2 years'
  AND (created_at < now() - interval '2 years' OR id < 50000)
ORDER BY created_at DESC, id DESC LIMIT 20;

-- =====================================================================
-- 5) SELECT listesindeki alt sorgu + OFFSET tuzağı
-- =====================================================================
-- Alt sorgular atlanan 80.000 satır için de çalışır:
EXPLAIN ANALYZE
SELECT c.id, (SELECT count(*) FROM deals d WHERE d.company_id = c.id) AS deal_count
FROM companies c ORDER BY c.created_at DESC, c.id DESC LIMIT 20 OFFSET 80000;

-- Önce sayfalayıp sonra sayınca ("deferred join") sadece 20 satır için çalışır:
EXPLAIN ANALYZE
SELECT c.id, (SELECT count(*) FROM deals d WHERE d.company_id = c.id) AS deal_count
FROM (SELECT id, created_at FROM companies ORDER BY created_at DESC, id DESC LIMIT 20 OFFSET 80000) c
ORDER BY c.created_at DESC, c.id DESC;

-- =====================================================================
-- 6) Fırsat filtreleri: hangi index seçiliyor?
-- =====================================================================
EXPLAIN ANALYZE
SELECT count(*) FROM deals
WHERE stage = ANY ('{Proposal,Negotiation}') AND amount BETWEEN 500000 AND 900000
  AND expected_close_date BETWEEN '2027-01-01' AND '2027-03-31';

EXPLAIN ANALYZE
SELECT id, amount FROM deals WHERE owner_id = 3 AND stage = 'Proposal' ORDER BY created_at DESC LIMIT 20;

-- Toplu veriyi silmek istersen (fırsatlar önce: RESTRICT):
-- DELETE FROM deals WHERE company_id IN (SELECT id FROM companies WHERE name LIKE '[Toplu]%');
-- DELETE FROM companies WHERE name LIKE '[Toplu]%';
