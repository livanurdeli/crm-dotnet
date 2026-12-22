-- 01-temel-sql.sql — Adım 2 SQL çalışması: CREATE, INSERT, SELECT, UPDATE, DELETE, WHERE, ORDER BY
-- Çalıştırma (hepsini birden):  docker exec -i crm_postgres psql -U crm -d crm < sql/01-temel-sql.sql
-- Ya da DBeaver/pgAdmin'de satır satır seçip çalıştır, her komutun sonucunu gözlemle.
-- EF'in yönettiği "companies" tablosuna dokunmamak için ayrı bir "practice_companies" tablosu kullanıyoruz.

DROP TABLE IF EXISTS practice_companies;          -- Dosya tekrar çalıştırılabilsin diye önce eski tabloyu sil

-- CREATE TABLE: yeni tablo tanımla
CREATE TABLE practice_companies (
    id          integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,  -- Otomatik artan birincil anahtar
    name        varchar(200) NOT NULL,                             -- Zorunlu alan
    industry    varchar(100),                                      -- NULL olabilir
    city        varchar(50),
    employees   integer CHECK (employees >= 0),                    -- CHECK kısıtı: negatif çalışan sayısı olamaz
    created_at  timestamptz NOT NULL DEFAULT now()                 -- Değer verilmezse şu anki zaman
);

-- INSERT: satır ekle (id ve created_at'i veritabanı dolduruyor)
INSERT INTO practice_companies (name, industry, city, employees) VALUES
    ('Ege Tekstil',       'Tekstil',  'İzmir',    120),
    ('Anadolu Yazılım',   'Yazılım',  'Ankara',    45),
    ('Marmara Lojistik',  'Lojistik', 'İstanbul', 300),
    ('Aydın Pamuk',       'Tekstil',  'Aydın',     60),
    ('Boğaziçi Danışman', NULL,       'İstanbul',   8);           -- Sektörü bilinmiyor → NULL

-- SELECT: tüm satırlar ve tüm kolonlar
SELECT * FROM practice_companies;

-- SELECT + WHERE: sadece İzmir'dekiler, sadece iki kolon
SELECT name, employees FROM practice_companies WHERE city = 'İzmir';

-- WHERE ile birden çok koşul: AND / OR
SELECT name FROM practice_companies WHERE industry = 'Tekstil' AND employees > 100;

-- NULL karşılaştırması "= NULL" ile değil "IS NULL" ile yapılır ( = NULL hiçbir zaman true olmaz)
SELECT name FROM practice_companies WHERE industry IS NULL;

-- LIKE / ILIKE: metin arama (% = herhangi karakterler; ILIKE büyük/küçük harf duyarsız, PostgreSQL'e özgü)
SELECT name FROM practice_companies WHERE name ILIKE '%tekstil%';

-- ORDER BY: sıralama (DESC = büyükten küçüğe), LIMIT: ilk N satır
SELECT name, employees FROM practice_companies ORDER BY employees DESC LIMIT 3;

-- UPDATE: satır güncelle. WHERE'i UNUTMA — unutursan TÜM satırlar güncellenir!
UPDATE practice_companies SET employees = employees + 10 WHERE name = 'Anadolu Yazılım';
SELECT name, employees FROM practice_companies WHERE name = 'Anadolu Yazılım';   -- 55 olmalı

-- UPDATE ... RETURNING: güncellenen satırı hemen geri döndürür (PostgreSQL özelliği)
UPDATE practice_companies SET industry = 'Danışmanlık' WHERE industry IS NULL RETURNING id, name, industry;

-- DELETE: satır sil. Yine WHERE şart!
DELETE FROM practice_companies WHERE employees < 50;              -- Boğaziçi Danışman (8) silinir
SELECT count(*) AS kalan_firma FROM practice_companies;          -- 4 olmalı

-- Güvenli deneme: transaction içinde sil, sonucu gör, sonra geri al
BEGIN;                                                            -- Transaction başlat
DELETE FROM practice_companies;                                   -- Hepsini sil (!)
SELECT count(*) AS transaction_icinde FROM practice_companies;   -- 0
ROLLBACK;                                                         -- Geri al: hiçbir şey silinmemiş olur
SELECT count(*) AS rollback_sonrasi FROM practice_companies;     -- Yine 4

-- EF Core'un oluşturduğu tabloya bakmak (sadece okuma):
SELECT * FROM companies ORDER BY id;                              -- API'den eklediğin firmalar
SELECT * FROM "__EFMigrationsHistory";                            -- Hangi migration'lar uygulandı (EF bu tabloyu tutar)
