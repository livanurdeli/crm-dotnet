-- 02-iliskiler-sql.sql — Adım 3 SQL çalışması: foreign key, cascade delete, JOIN türleri, GROUP BY
-- Çalıştırma (hepsini birden):  docker exec -i crm_postgres psql -U crm -d crm < sql/02-iliskiler-sql.sql
-- Ya da DBeaver/pgAdmin'de parça parça çalıştır. Önce uygulamayı bir kez çalıştır ki seed verisi oluşsun.

-- =====================================================================
-- 1) FOREIGN KEY ve CASCADE — kendi deneme tablolarımızda
-- =====================================================================
DROP TABLE IF EXISTS practice_contacts;
DROP TABLE IF EXISTS practice_firms;

CREATE TABLE practice_firms (
    id    integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name  varchar(200) NOT NULL
);

CREATE TABLE practice_contacts (
    id        integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    full_name varchar(200) NOT NULL,
    -- FOREIGN KEY: firm_id, practice_firms.id'de VAR OLAN bir değer olmak zorunda.
    -- ON DELETE CASCADE: firma silinince ona bağlı kişiler de silinir.
    firm_id   integer NOT NULL REFERENCES practice_firms (id) ON DELETE CASCADE
);

INSERT INTO practice_firms (name) VALUES ('Alfa A.Ş.'), ('Beta Ltd.'), ('Gama A.Ş.');   -- id: 1, 2, 3
INSERT INTO practice_contacts (full_name, firm_id) VALUES
    ('Ali Kaya', 1), ('Ayşe Demir', 1), ('Mehmet Can', 2);                              -- Gama'nın kişisi yok

-- Olmayan firmaya kişi eklemeye çalış → HATA: violates foreign key constraint
-- (Dosyanın geri kalanı çalışsın diye yorum satırı; kendin dene)
-- INSERT INTO practice_contacts (full_name, firm_id) VALUES ('Hayalet', 999);

-- Cascade'i transaction içinde dene, sonra geri al
BEGIN;
DELETE FROM practice_firms WHERE id = 1;                                  -- Alfa silinir...
SELECT count(*) AS alfa_kisileri_kaldi FROM practice_contacts WHERE firm_id = 1;   -- ...kişileri de: 0
ROLLBACK;
SELECT count(*) AS rollback_sonrasi FROM practice_contacts WHERE firm_id = 1;      -- Yine 2

-- =====================================================================
-- 2) JOIN TÜRLERİ — deneme tablolarında, sonuçlar küçük ve tahmin edilebilir
-- =====================================================================

-- INNER JOIN: sadece İKİ tarafta da eşleşmesi olan satırlar. Gama (kişisi yok) GÖRÜNMEZ.
SELECT f.name AS firma, c.full_name AS kisi
FROM practice_firms f
INNER JOIN practice_contacts c ON c.firm_id = f.id
ORDER BY f.name;

-- LEFT JOIN: soldaki (firmalar) HER satır gelir; eşleşme yoksa sağ taraf NULL. Gama görünür, kisi = NULL.
SELECT f.name AS firma, c.full_name AS kisi
FROM practice_firms f
LEFT JOIN practice_contacts c ON c.firm_id = f.id
ORDER BY f.name;

-- LEFT JOIN + IS NULL: "kişisi OLMAYAN firmalar" (anti-join). Sadece Gama.
SELECT f.name AS kisisi_olmayan_firma
FROM practice_firms f
LEFT JOIN practice_contacts c ON c.firm_id = f.id
WHERE c.id IS NULL;

-- RIGHT JOIN: LEFT'in aynası (sağdakilerin hepsi). Pratikte tabloların yerini değiştirip LEFT yazmak daha okunur.
-- FULL OUTER JOIN: iki taraftaki tüm satırlar; FK zorunlu olduğu için burada kişisiz firma dışında fark görmezsin.
SELECT f.name AS firma, c.full_name AS kisi
FROM practice_firms f
FULL OUTER JOIN practice_contacts c ON c.firm_id = f.id;

-- CROSS JOIN: her firma x her kişi (3 x 3 = 9 satır). Koşul yok; nadiren bilerek kullanılır.
SELECT count(*) AS kartezyen_satir FROM practice_firms CROSS JOIN practice_contacts;

-- =====================================================================
-- 3) GERÇEK TABLOLAR — EF Core'un oluşturduğu şema üzerinde (sadece okuma)
-- =====================================================================

-- Firma başına kişi sayısı: LEFT JOIN + GROUP BY. Kişisi olmayan firma 0 ile görünür (INNER JOIN'de kaybolurdu).
SELECT co.name, count(ct.id) AS kisi_sayisi       -- count(*) değil count(ct.id): NULL'ları saymaz → kişisizlerde 0
FROM companies co
LEFT JOIN contacts ct ON ct.company_id = co.id
GROUP BY co.id, co.name
ORDER BY kisi_sayisi DESC, co.name;

-- Açık fırsatlar: firma ve muhatap kişiyle. Kişi opsiyonel olduğu için kişiye LEFT JOIN.
SELECT d.title, d.amount, d.currency, d.stage, co.name AS firma,
       ct.first_name || ' ' || ct.last_name AS muhatap
FROM deals d
INNER JOIN companies co ON co.id = d.company_id
LEFT JOIN contacts ct  ON ct.id = d.contact_id
WHERE d.stage NOT IN ('Won', 'Lost')
ORDER BY d.amount DESC;

-- Aşamaya ve para birimine göre toplam tutar (satış hunisi özeti). HAVING = gruplardan sonra filtre.
SELECT stage, currency, count(*) AS adet, sum(amount) AS toplam
FROM deals
GROUP BY stage, currency
HAVING count(*) >= 1
ORDER BY stage, currency;

-- Hiç aktivitesi olmayan firmalar (NOT EXISTS ile; LEFT JOIN + IS NULL ile aynı sonuç, farklı yazım)
SELECT co.name
FROM companies co
WHERE NOT EXISTS (SELECT 1 FROM activities a WHERE a.company_id = co.id);

-- Tabloların foreign key'lerini ve silme kurallarını şemadan oku (CASCADE / RESTRICT / SET NULL)
SELECT conrelid::regclass AS tablo, conname AS kisit,
       CASE confdeltype WHEN 'c' THEN 'CASCADE' WHEN 'r' THEN 'RESTRICT' WHEN 'n' THEN 'SET NULL' ELSE confdeltype::text END AS on_delete
FROM pg_constraint
WHERE contype = 'f' AND conrelid::regclass::text IN ('contacts', 'deals', 'activities')
ORDER BY tablo, kisit;
