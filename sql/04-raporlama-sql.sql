-- 04-raporlama-sql.sql — Adım 11: GROUP BY, HAVING, SUM/COUNT, FILTER, window function'lar
-- Çalıştırma:  docker exec -i crm_postgres psql -U crm -d crm < sql/04-raporlama-sql.sql
-- Dashboard endpoint'lerinin SQL'leri Crm.Infrastructure/Reporting/DashboardQueries.cs içinde; burada parça parça.

-- =====================================================================
-- 1) GROUP BY + aggregate: aşama başına adet ve toplam
-- =====================================================================
SELECT stage, currency, COUNT(*) AS adet, SUM(amount) AS toplam, ROUND(AVG(amount), 2) AS ortalama
FROM deals
WHERE NOT is_deleted
GROUP BY stage, currency
ORDER BY stage, currency;

-- =====================================================================
-- 2) HAVING: grup üzerinde koşul (WHERE satırları, HAVING grupları süzer)
-- =====================================================================
-- Bu yıl 100'den fazla fırsat kazanan temsilciler
SELECT owner_id, COUNT(*) AS kazanilan
FROM deals
WHERE NOT is_deleted AND stage = 'Won' AND closed_at >= date_trunc('year', now())
GROUP BY owner_id
HAVING COUNT(*) > 100
ORDER BY kazanilan DESC;

-- =====================================================================
-- 3) FILTER: tek taramada birden çok koşullu toplam (CASE WHEN'in okunur hâli)
-- =====================================================================
SELECT
    COUNT(*) FILTER (WHERE stage = 'Won')  AS kazanilan,
    COUNT(*) FILTER (WHERE stage = 'Lost') AS kaybedilen,
    ROUND(100.0 * COUNT(*) FILTER (WHERE stage = 'Won') / NULLIF(COUNT(*) FILTER (WHERE stage IN ('Won', 'Lost')), 0), 1) AS kazanma_orani
FROM deals
WHERE NOT is_deleted AND closed_at >= now() - interval '90 days';

-- =====================================================================
-- 4) WINDOW FUNCTION: satırları gruplamadan "pencere" üzerinde hesap
-- =====================================================================
-- GROUP BY satırları tek satıra indirir; window function her satırı korur ve yanına hesap ekler.

-- RANK / DENSE_RANK / ROW_NUMBER: eşit değerlerde farkı gör
SELECT owner_id, SUM(amount) AS kazanc,
       RANK()       OVER (ORDER BY SUM(amount) DESC) AS rank,        -- 1, 2, 2, 4
       DENSE_RANK() OVER (ORDER BY SUM(amount) DESC) AS dense_rank,  -- 1, 2, 2, 3
       ROW_NUMBER() OVER (ORDER BY SUM(amount) DESC) AS row_number   -- 1, 2, 3, 4
FROM deals WHERE NOT is_deleted AND stage = 'Won' AND currency = 'TRY'
GROUP BY owner_id;

-- Pay: her satırda tüm tablonun toplamı (OVER () = pencere tüm sonuç)
SELECT owner_id, SUM(amount) AS kazanc,
       ROUND(100.0 * SUM(amount) / SUM(SUM(amount)) OVER (), 1) AS pay_yuzde
FROM deals WHERE NOT is_deleted AND stage = 'Won' AND currency = 'TRY'
GROUP BY owner_id;

-- PARTITION BY: her temsilcinin EN BÜYÜK 3 fırsatı ("her gruptan ilk N"; Kanban'daki aşama başına ilk N kart da böyle yazılabilir)
SELECT * FROM (
    SELECT owner_id, id, title, amount,
           ROW_NUMBER() OVER (PARTITION BY owner_id ORDER BY amount DESC) AS sira
    FROM deals WHERE NOT is_deleted AND stage NOT IN ('Won', 'Lost') AND currency = 'TRY'
) t
WHERE sira <= 3
ORDER BY owner_id, sira;

-- =====================================================================
-- 5) Aylık trend: generate_series (boş aylar), LAG (önceki ay), SUM OVER (kümülatif)
-- =====================================================================
WITH months AS (
    SELECT generate_series(date_trunc('month', now()) - interval '11 months', date_trunc('month', now()), interval '1 month') AS month
),
won AS (
    SELECT date_trunc('month', closed_at) AS month, SUM(amount) AS amount
    FROM deals WHERE NOT is_deleted AND stage = 'Won' AND currency = 'TRY'
    GROUP BY 1
)
SELECT m.month::date AS ay,
       COALESCE(w.amount, 0) AS kazanc,
       COALESCE(w.amount, 0) - LAG(COALESCE(w.amount, 0)) OVER (ORDER BY m.month) AS onceki_aya_gore,
       SUM(COALESCE(w.amount, 0)) OVER (ORDER BY m.month) AS kumulatif,
       ROUND(AVG(COALESCE(w.amount, 0)) OVER (ORDER BY m.month ROWS BETWEEN 2 PRECEDING AND CURRENT ROW), 2) AS hareketli_ort_3ay
FROM months m LEFT JOIN won w ON w.month = m.month
ORDER BY m.month;

-- =====================================================================
-- 6) Huni: aşama geçmişinden "bu aşamaya ulaşan" fırsat sayısı
-- =====================================================================
WITH stage_order(stage, ord) AS (VALUES ('New', 1), ('Meeting', 2), ('Proposal', 3), ('Negotiation', 4), ('Won', 5)),
deepest AS (
    SELECT h.deal_id, MAX(so.ord) AS max_ord
    FROM deal_stage_history h JOIN stage_order so ON so.stage = h.to_stage
    GROUP BY h.deal_id
),
per_stage AS (
    SELECT so.stage, so.ord, COUNT(d.deal_id) AS burada_biten
    FROM stage_order so LEFT JOIN deepest d ON d.max_ord = so.ord
    GROUP BY so.stage, so.ord
),
reached AS (
    SELECT stage, ord, burada_biten, SUM(burada_biten) OVER (ORDER BY ord DESC) AS ulasan   -- sondan başa kümülatif
    FROM per_stage
)
-- Window function iç içe yazılamaz (LAG(SUM() OVER ...)): önce bir CTE'de hesapla, sonra üstüne LAG
SELECT stage, burada_biten, ulasan,
       ROUND(100.0 * ulasan / NULLIF(LAG(ulasan) OVER (ORDER BY ord), 0), 1) AS donusum_yuzde
FROM reached ORDER BY ord;

-- Aşamada ortalama kalma süresi: LEAD ile bir sonraki geçişin zamanı
SELECT to_stage AS asama, ROUND(AVG(EXTRACT(epoch FROM sonraki - changed_at) / 86400)::numeric, 1) AS ort_gun
FROM (
    SELECT deal_id, to_stage, changed_at,
           LEAD(changed_at) OVER (PARTITION BY deal_id ORDER BY changed_at) AS sonraki
    FROM deal_stage_history
) t
WHERE sonraki IS NOT NULL
GROUP BY to_stage ORDER BY ort_gun DESC;
