/* ==============================================================================
   FIT - SPOR SALONU YÖNETİM SİSTEMİ
   TEK SQL DOSYASI  ·  FitDB  ·  SQL Server

   Veritabanının TAMAMI bu dosyadadır. Baştan sona sırayla çalıştırıldığında
   FitDB'yi sıfırdan kurar:

     1. Veritabanı oluşturma    (FitDB, Turkish_CI_AS, RECOVERY SIMPLE)
     2. Tablolar ve kısıtlar    (10 tablo, 8 FK, 4 UNIQUE, 18 CHECK)
     3. Index'ler               (12 nonclustered index)
     4. View'lar                (9 rapor görünümü)
     5. Stored procedure'ler    (65 hazır komut)
     6. Trigger'lar             (6 otomatik işlem)
     7. Örnek veriler           (167 kayıt: 10 supplement + 14 mağaza satışı dahil)

   ÇALIŞTIRMA
     SSMS   : dosyayı açıp Execute (F5)
     sqlcmd : sqlcmd -S localhost -E -C -b -f 65001 -i FitDB.sql
     FIT.exe: program açılmazsa 'Veritabanını Kur' düğmesi ya da
              FIT.exe --install-db  (bu dosya exe'nin içine gömülüdür)

   NOT: Var olan bir FitDB'yi silmez; nesneler varsa dokunmadan geçer
   (CREATE OR ALTER / IF NOT EXISTS). Tertemiz kurulum için önce silin:

     IF DB_ID(N'FitDB') IS NOT NULL
     BEGIN
         ALTER DATABASE FitDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
         DROP DATABASE FitDB;
     END
   ============================================================================== */

/* ==============================================================================
   1 / 7 - VERİTABANI OLUŞTURMA
   ============================================================================== */

USE master;
GO

IF DB_ID(N'FitDB') IS NULL
BEGIN
    CREATE DATABASE FitDB COLLATE Turkish_CI_AS;
END
GO

ALTER DATABASE FitDB SET RECOVERY SIMPLE;
GO

PRINT N'FitDB hazır.';
GO

/* ==============================================================================
   2 / 7 - TABLOLAR VE KISITLAR
   ============================================================================== */


USE FitDB;
GO
SET NOCOUNT ON;
GO


IF OBJECT_ID(N'dbo.Uyeler', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Uyeler
    (
        UyeID       INT IDENTITY(1,1) NOT NULL,
        Ad          NVARCHAR(50)      NOT NULL,
        Soyad       NVARCHAR(50)      NOT NULL,
        Telefon     NVARCHAR(20)      NOT NULL,
        Email       NVARCHAR(120)     NULL,
        DogumTarihi DATE              NULL,
        Cinsiyet    NVARCHAR(15)      NOT NULL CONSTRAINT DF_Uyeler_Cinsiyet DEFAULT N'Belirtilmedi',
        KayitTarihi DATETIME2(0)      NOT NULL CONSTRAINT DF_Uyeler_KayitTarihi DEFAULT SYSDATETIME(),
        Aktif       BIT               NOT NULL CONSTRAINT DF_Uyeler_Aktif DEFAULT 1,
        CONSTRAINT PK_Uyeler PRIMARY KEY CLUSTERED (UyeID),
        CONSTRAINT UQ_Uyeler_Telefon UNIQUE (Telefon),
        CONSTRAINT CK_Uyeler_Cinsiyet CHECK (Cinsiyet IN (N'Kadın', N'Erkek', N'Belirtilmedi'))
    );
END
GO


IF OBJECT_ID(N'dbo.UyelikPlanlari', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UyelikPlanlari
    (
        PlanID    INT IDENTITY(1,1) NOT NULL,
        PlanAdi   NVARCHAR(60)      NOT NULL,
        SureAy    TINYINT           NOT NULL,
        Fiyat     DECIMAL(10,2)     NOT NULL,
        Aciklama  NVARCHAR(250)     NULL,
        Aktif     BIT               NOT NULL CONSTRAINT DF_Planlar_Aktif DEFAULT 1,
        CONSTRAINT PK_UyelikPlanlari PRIMARY KEY CLUSTERED (PlanID),
        CONSTRAINT UQ_Planlar_PlanAdi UNIQUE (PlanAdi),
        CONSTRAINT CK_Planlar_SureAy CHECK (SureAy BETWEEN 1 AND 36),
        CONSTRAINT CK_Planlar_Fiyat CHECK (Fiyat >= 0)
    );
END
GO


IF OBJECT_ID(N'dbo.Egitmenler', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Egitmenler
    (
        EgitmenID     INT IDENTITY(1,1) NOT NULL,
        Ad            NVARCHAR(50)      NOT NULL,
        Soyad         NVARCHAR(50)      NOT NULL,
        Uzmanlik      NVARCHAR(80)      NOT NULL,
        Telefon       NVARCHAR(20)      NULL,
        Maas          DECIMAL(10,2)     NOT NULL,
        IseGirisTarihi DATE             NOT NULL,
        Aktif         BIT               NOT NULL CONSTRAINT DF_Egitmenler_Aktif DEFAULT 1,
        CONSTRAINT PK_Egitmenler PRIMARY KEY CLUSTERED (EgitmenID),
        CONSTRAINT CK_Egitmenler_Maas CHECK (Maas >= 0)
    );
END
GO


IF OBJECT_ID(N'dbo.Dersler', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Dersler
    (
        DersID         INT IDENTITY(1,1) NOT NULL,
        DersAdi        NVARCHAR(80)      NOT NULL,
        EgitmenID      INT               NOT NULL,
        Salon          NVARCHAR(40)      NOT NULL,
        Kapasite       INT               NOT NULL,
        Gun            NVARCHAR(15)      NOT NULL,
        BaslangicSaati TIME(0)           NOT NULL,
        SureDk         INT               NOT NULL,
        Aktif          BIT               NOT NULL CONSTRAINT DF_Dersler_Aktif DEFAULT 1,
        CONSTRAINT PK_Dersler PRIMARY KEY CLUSTERED (DersID),
        CONSTRAINT FK_Dersler_Egitmenler FOREIGN KEY (EgitmenID)
            REFERENCES dbo.Egitmenler (EgitmenID),
        CONSTRAINT CK_Dersler_Kapasite CHECK (Kapasite BETWEEN 1 AND 100),
        CONSTRAINT CK_Dersler_Sure CHECK (SureDk BETWEEN 15 AND 180),
        CONSTRAINT CK_Dersler_Gun CHECK (Gun IN
            (N'Pazartesi', N'Salı', N'Çarşamba', N'Perşembe', N'Cuma', N'Cumartesi', N'Pazar'))
    );
END
GO


IF OBJECT_ID(N'dbo.Uyelikler', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Uyelikler
    (
        UyelikID        INT IDENTITY(1,1) NOT NULL,
        UyeID           INT               NOT NULL,
        PlanID          INT               NOT NULL,
        BaslangicTarihi DATE              NOT NULL,
        BitisTarihi     DATE              NOT NULL,
        Durum           NVARCHAR(20)      NOT NULL CONSTRAINT DF_Uyelikler_Durum DEFAULT N'Aktif',
        OlusturmaTarihi DATETIME2(0)      NOT NULL CONSTRAINT DF_Uyelikler_Olusturma DEFAULT SYSDATETIME(),
        CONSTRAINT PK_Uyelikler PRIMARY KEY CLUSTERED (UyelikID),
        CONSTRAINT FK_Uyelikler_Uyeler FOREIGN KEY (UyeID)
            REFERENCES dbo.Uyeler (UyeID) ON DELETE CASCADE,
        CONSTRAINT FK_Uyelikler_Planlar FOREIGN KEY (PlanID)
            REFERENCES dbo.UyelikPlanlari (PlanID),
        CONSTRAINT CK_Uyelikler_Tarih CHECK (BitisTarihi >= BaslangicTarihi),
        CONSTRAINT CK_Uyelikler_Durum CHECK (Durum IN
            (N'Aktif', N'Beklemede', N'İptal', N'Süresi Doldu'))
    );
END
GO


IF OBJECT_ID(N'dbo.Odemeler', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Odemeler
    (
        OdemeID      INT IDENTITY(1,1) NOT NULL,
        UyelikID     INT               NOT NULL,
        Tutar        DECIMAL(10,2)     NOT NULL,
        OdemeTarihi  DATETIME2(0)      NOT NULL CONSTRAINT DF_Odemeler_Tarih DEFAULT SYSDATETIME(),
        OdemeYontemi NVARCHAR(20)      NOT NULL,
        Aciklama     NVARCHAR(250)     NULL,
        CONSTRAINT PK_Odemeler PRIMARY KEY CLUSTERED (OdemeID),
        CONSTRAINT FK_Odemeler_Uyelikler FOREIGN KEY (UyelikID)
            REFERENCES dbo.Uyelikler (UyelikID) ON DELETE CASCADE,
        CONSTRAINT CK_Odemeler_Tutar CHECK (Tutar > 0),
        CONSTRAINT CK_Odemeler_Yontem CHECK (OdemeYontemi IN
            (N'Nakit', N'Kredi Kartı', N'Havale', N'Online'))
    );
END
GO


IF OBJECT_ID(N'dbo.DersKayitlari', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DersKayitlari
    (
        KayitID     INT IDENTITY(1,1) NOT NULL,
        UyeID       INT               NOT NULL,
        DersID      INT               NOT NULL,
        KayitTarihi DATETIME2(0)      NOT NULL CONSTRAINT DF_Kayitlar_Tarih DEFAULT SYSDATETIME(),
        CONSTRAINT PK_DersKayitlari PRIMARY KEY CLUSTERED (KayitID),
        CONSTRAINT FK_Kayitlar_Uyeler FOREIGN KEY (UyeID)
            REFERENCES dbo.Uyeler (UyeID) ON DELETE CASCADE,
        CONSTRAINT FK_Kayitlar_Dersler FOREIGN KEY (DersID)
            REFERENCES dbo.Dersler (DersID) ON DELETE CASCADE,
        CONSTRAINT UQ_Kayitlar_UyeDers UNIQUE (UyeID, DersID)
    );
END
GO


IF OBJECT_ID(N'dbo.DenetimKaydi', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DenetimKaydi
    (
        DenetimID INT IDENTITY(1,1) NOT NULL,
        TabloAdi  NVARCHAR(50)      NOT NULL,
        Islem     NVARCHAR(20)      NOT NULL,
        KayitID   INT               NULL,
        Aciklama  NVARCHAR(400)     NULL,
        Kullanici NVARCHAR(100)     NOT NULL CONSTRAINT DF_Denetim_Kullanici DEFAULT SUSER_SNAME(),
        Tarih     DATETIME2(0)      NOT NULL CONSTRAINT DF_Denetim_Tarih DEFAULT SYSDATETIME(),
        CONSTRAINT PK_DenetimKaydi PRIMARY KEY CLUSTERED (DenetimID)
    );
END
GO

IF OBJECT_ID(N'dbo.Supplementler', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Supplementler
    (
        SupplementID INT IDENTITY(1,1) NOT NULL,
        Ad           NVARCHAR(80)      NOT NULL,
        Marka        NVARCHAR(50)      NOT NULL,
        Kategori     NVARCHAR(30)      NOT NULL,
        Miktar       INT               NOT NULL,
        Fiyat        DECIMAL(10,2)     NOT NULL,
        Stok         INT               NOT NULL CONSTRAINT DF_Supplementler_Stok DEFAULT 0,
        Aktif        BIT               NOT NULL CONSTRAINT DF_Supplementler_Aktif DEFAULT 1,
        CONSTRAINT PK_Supplementler PRIMARY KEY CLUSTERED (SupplementID),
        CONSTRAINT UQ_Supplementler_AdMarka UNIQUE (Ad, Marka),
        CONSTRAINT CK_Supplementler_Kategori CHECK (Kategori IN
            (N'Protein', N'Kreatin', N'Amino Asit', N'Vitamin', N'Pre-Workout', N'Yağ Yakıcı', N'Enerji Barı')),
        CONSTRAINT CK_Supplementler_Miktar CHECK (Miktar BETWEEN 10 AND 10000),
        CONSTRAINT CK_Supplementler_Fiyat CHECK (Fiyat > 0),
        CONSTRAINT CK_Supplementler_Stok CHECK (Stok >= 0)
    );
END
GO

IF OBJECT_ID(N'dbo.SupplementSatislari', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SupplementSatislari
    (
        SatisID      INT IDENTITY(1,1) NOT NULL,
        SupplementID INT               NOT NULL,
        UyeID        INT               NOT NULL,
        Adet         INT               NOT NULL,
        BirimFiyat   DECIMAL(10,2)     NOT NULL,
        ToplamTutar  DECIMAL(10,2)     NOT NULL,
        SatisTarihi  DATETIME2(0)      NOT NULL CONSTRAINT DF_SupplementSatis_Tarih DEFAULT SYSDATETIME(),
        CONSTRAINT PK_SupplementSatislari PRIMARY KEY CLUSTERED (SatisID),
        CONSTRAINT FK_SupplementSatis_Supplementler FOREIGN KEY (SupplementID)
            REFERENCES dbo.Supplementler (SupplementID),
        CONSTRAINT FK_SupplementSatis_Uyeler FOREIGN KEY (UyeID)
            REFERENCES dbo.Uyeler (UyeID) ON DELETE CASCADE,
        CONSTRAINT CK_SupplementSatis_Adet CHECK (Adet BETWEEN 1 AND 100),
        CONSTRAINT CK_SupplementSatis_BirimFiyat CHECK (BirimFiyat > 0),
        CONSTRAINT CK_SupplementSatis_Toplam CHECK (ToplamTutar > 0)
    );
END
GO

PRINT N'Tablolar hazır.';
GO

/* ==============================================================================
   3 / 7 - INDEX'LER
   ============================================================================== */


USE FitDB;
GO
SET NOCOUNT ON;
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Uyeler_AdSoyad' AND object_id = OBJECT_ID(N'dbo.Uyeler'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Uyeler_AdSoyad
        ON dbo.Uyeler (Soyad, Ad)
        INCLUDE (Telefon, Email, Aktif);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Odemeler_OdemeTarihi' AND object_id = OBJECT_ID(N'dbo.Odemeler'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Odemeler_OdemeTarihi
        ON dbo.Odemeler (OdemeTarihi)
        INCLUDE (UyelikID, Tutar, OdemeYontemi);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Uyelikler_BitisTarihi' AND object_id = OBJECT_ID(N'dbo.Uyelikler'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Uyelikler_BitisTarihi
        ON dbo.Uyelikler (BitisTarihi)
        INCLUDE (UyeID, PlanID, Durum);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Uyelikler_UyeID' AND object_id = OBJECT_ID(N'dbo.Uyelikler'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Uyelikler_UyeID
        ON dbo.Uyelikler (UyeID)
        INCLUDE (PlanID, BaslangicTarihi, BitisTarihi, Durum);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Dersler_EgitmenID' AND object_id = OBJECT_ID(N'dbo.Dersler'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Dersler_EgitmenID
        ON dbo.Dersler (EgitmenID)
        INCLUDE (DersAdi, Gun, BaslangicSaati, Aktif);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Kayitlar_DersID' AND object_id = OBJECT_ID(N'dbo.DersKayitlari'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Kayitlar_DersID
        ON dbo.DersKayitlari (DersID)
        INCLUDE (UyeID, KayitTarihi);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Kayitlar_UyeID' AND object_id = OBJECT_ID(N'dbo.DersKayitlari'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Kayitlar_UyeID
        ON dbo.DersKayitlari (UyeID)
        INCLUDE (DersID, KayitTarihi);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Odemeler_UyelikID' AND object_id = OBJECT_ID(N'dbo.Odemeler'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Odemeler_UyelikID
        ON dbo.Odemeler (UyelikID)
        INCLUDE (Tutar, OdemeTarihi);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Denetim_Tarih' AND object_id = OBJECT_ID(N'dbo.DenetimKaydi'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Denetim_Tarih
        ON dbo.DenetimKaydi (Tarih DESC)
        INCLUDE (TabloAdi, Islem, KayitID);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Supplementler_AdMarka' AND object_id = OBJECT_ID(N'dbo.Supplementler'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Supplementler_AdMarka
        ON dbo.Supplementler (Ad, Marka)
        INCLUDE (Kategori, Miktar, Fiyat, Stok, Aktif);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SupplementSatis_Tarih' AND object_id = OBJECT_ID(N'dbo.SupplementSatislari'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_SupplementSatis_Tarih
        ON dbo.SupplementSatislari (SatisTarihi DESC)
        INCLUDE (SupplementID, UyeID, Adet, ToplamTutar);
END
GO


IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SupplementSatis_UyeID' AND object_id = OBJECT_ID(N'dbo.SupplementSatislari'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_SupplementSatis_UyeID
        ON dbo.SupplementSatislari (UyeID)
        INCLUDE (SupplementID, Adet, ToplamTutar, SatisTarihi);
END
GO

PRINT N'Index''ler hazır.';
GO

/* ==============================================================================
   4 / 7 - VIEW'LAR
   ============================================================================== */


USE FitDB;
GO
SET NOCOUNT ON;
GO


CREATE OR ALTER VIEW dbo.vw_UyeDetay
AS
SELECT  m.UyeID,
        m.Ad + N' ' + m.Soyad AS AdSoyad,
        m.Telefon,
        m.Email,
        p.PlanAdi,
        u.BaslangicTarihi,
        u.BitisTarihi,
        u.Durum,
        ISNULL((SELECT SUM(o.Tutar)
                FROM dbo.Odemeler o
                INNER JOIN dbo.Uyelikler ux ON ux.UyelikID = o.UyelikID
                WHERE ux.UyeID = m.UyeID), 0) AS ToplamOdeme
FROM dbo.Uyeler m
OUTER APPLY (
    SELECT TOP (1) x.*
    FROM dbo.Uyelikler x
    WHERE x.UyeID = m.UyeID
    ORDER BY CASE WHEN x.Durum = N'Aktif' THEN 0 ELSE 1 END, x.BitisTarihi DESC
) u
LEFT JOIN dbo.UyelikPlanlari p ON p.PlanID = u.PlanID;
GO


CREATE OR ALTER VIEW dbo.vw_AylikGelir
AS
SELECT  YEAR(o.OdemeTarihi)  AS Yil,
        MONTH(o.OdemeTarihi) AS Ay,
        COUNT(*)             AS OdemeSayisi,
        SUM(o.Tutar)         AS ToplamGelir
FROM dbo.Odemeler o
WHERE o.OdemeTarihi >= DATEADD(MONTH, -11, DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1))
GROUP BY YEAR(o.OdemeTarihi), MONTH(o.OdemeTarihi);
GO


CREATE OR ALTER VIEW dbo.vw_EnCokOdeyenUyeler
AS
SELECT  m.UyeID,
        m.Ad + N' ' + m.Soyad AS UyeAdSoyad,
        m.Telefon,
        COUNT(o.OdemeID) AS OdemeSayisi,
        SUM(o.Tutar)     AS ToplamOdeme
FROM dbo.Uyeler m
INNER JOIN dbo.Uyelikler u ON u.UyeID = m.UyeID
INNER JOIN dbo.Odemeler o ON o.UyelikID = u.UyelikID
GROUP BY m.UyeID, m.Ad, m.Soyad, m.Telefon;
GO


CREATE OR ALTER VIEW dbo.vw_EnPahaliPlan
AS
SELECT TOP (1)
        p.PlanID,
        p.PlanAdi,
        p.SureAy,
        p.Fiyat,
        (SELECT COUNT(*) FROM dbo.Uyelikler u WHERE u.PlanID = p.PlanID) AS UyeSayisi
FROM dbo.UyelikPlanlari p
ORDER BY p.Fiyat DESC;
GO


CREATE OR ALTER VIEW dbo.vw_PopulerDersler
AS
SELECT  d.DersID,
        d.DersAdi,
        e.Ad + N' ' + e.Soyad AS Egitmen,
        d.Gun,
        d.BaslangicSaati,
        d.Kapasite,
        COUNT(k.KayitID) AS Kayitli,
        CAST(CASE WHEN d.Kapasite = 0 THEN 0
                  ELSE COUNT(k.KayitID) * 100.0 / d.Kapasite END AS DECIMAL(5,1)) AS DolulukYuzde
FROM dbo.Dersler d
INNER JOIN dbo.Egitmenler e ON e.EgitmenID = d.EgitmenID
LEFT JOIN dbo.DersKayitlari k ON k.DersID = d.DersID
GROUP BY d.DersID, d.DersAdi, e.Ad, e.Soyad, d.Gun, d.BaslangicSaati, d.Kapasite;
GO


CREATE OR ALTER VIEW dbo.vw_SuresiYaklasanUyelikler
AS
SELECT  u.UyelikID,
        m.Ad + N' ' + m.Soyad AS UyeAdSoyad,
        m.Telefon,
        p.PlanAdi,
        u.BitisTarihi,
        DATEDIFF(DAY, CAST(GETDATE() AS DATE), u.BitisTarihi) AS KalanGun
FROM dbo.Uyelikler u
INNER JOIN dbo.Uyeler m ON m.UyeID = u.UyeID
INNER JOIN dbo.UyelikPlanlari p ON p.PlanID = u.PlanID
WHERE u.Durum = N'Aktif'
  AND u.BitisTarihi >= CAST(GETDATE() AS DATE)
  AND u.BitisTarihi <= DATEADD(DAY, 15, CAST(GETDATE() AS DATE));
GO


CREATE OR ALTER VIEW dbo.vw_EgitmenDersYuku
AS
SELECT  e.EgitmenID,
        e.Ad + N' ' + e.Soyad AS EgitmenAdSoyad,
        e.Uzmanlik,
        COUNT(DISTINCT d.DersID) AS DersSayisi,
        COUNT(k.KayitID)         AS ToplamKayit
FROM dbo.Egitmenler e
LEFT JOIN dbo.Dersler d ON d.EgitmenID = e.EgitmenID
LEFT JOIN dbo.DersKayitlari k ON k.DersID = d.DersID
GROUP BY e.EgitmenID, e.Ad, e.Soyad, e.Uzmanlik;
GO

CREATE OR ALTER VIEW dbo.vw_MagazaSatisOzet
AS
SELECT  YEAR(x.SatisTarihi)  AS Yil,
        MONTH(x.SatisTarihi) AS Ay,
        COUNT(*)             AS SatisSayisi,
        SUM(x.ToplamTutar)   AS ToplamGelir
FROM dbo.SupplementSatislari x
WHERE x.SatisTarihi >= DATEADD(MONTH, -11, DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1))
GROUP BY YEAR(x.SatisTarihi), MONTH(x.SatisTarihi);
GO


CREATE OR ALTER VIEW dbo.vw_EnCokSatanSupplementler
AS
SELECT  s.SupplementID,
        s.Ad + N' · ' + s.Marka AS Urun,
        s.Kategori,
        COUNT(x.SatisID)        AS SatisSayisi,
        ISNULL(SUM(x.Adet), 0)  AS SatilanAdet,
        ISNULL(SUM(x.ToplamTutar), 0) AS ToplamGelir,
        s.Stok
FROM dbo.Supplementler s
LEFT JOIN dbo.SupplementSatislari x ON x.SupplementID = s.SupplementID
GROUP BY s.SupplementID, s.Ad, s.Marka, s.Kategori, s.Stok;
GO

PRINT N'View''lar hazır.';
GO

/* ==============================================================================
   5 / 7 - STORED PROCEDURE'LER
   ============================================================================== */


USE FitDB;
GO
SET NOCOUNT ON;
GO


CREATE OR ALTER PROCEDURE dbo.sp_Uye_Ekle
    @Ad         NVARCHAR(50),
    @Soyad      NVARCHAR(50),
    @Telefon    NVARCHAR(20),
    @Email      NVARCHAR(120) = NULL,
    @DogumTarihi DATE         = NULL,
    @Cinsiyet   NVARCHAR(15)  = N'Belirtilmedi',
    @Aktif      BIT           = 1
AS
BEGIN
    SET NOCOUNT ON;

    IF LTRIM(RTRIM(ISNULL(@Ad, N''))) = N'' OR LTRIM(RTRIM(ISNULL(@Soyad, N''))) = N''
        THROW 50001, N'Ad ve soyad alanları zorunludur.', 1;
    IF LTRIM(RTRIM(ISNULL(@Telefon, N''))) = N''
        THROW 50002, N'Telefon numarası zorunludur.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Uyeler WHERE Telefon = @Telefon)
        THROW 50003, N'Bu telefon numarası zaten kayıtlı.', 1;

    INSERT INTO dbo.Uyeler (Ad, Soyad, Telefon, Email, DogumTarihi, Cinsiyet, Aktif)
    VALUES (@Ad, @Soyad, @Telefon, NULLIF(@Email, N''), @DogumTarihi, @Cinsiyet, @Aktif);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uye_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT  UyeID,
            Ad,
            Soyad,
            Ad + N' ' + Soyad AS AdSoyad,
            Telefon,
            Email,
            DogumTarihi,
            Cinsiyet,
            KayitTarihi,
            Aktif
    FROM dbo.Uyeler
    WHERE ISNULL(@Arama, N'') = N''
       OR Ad      LIKE N'%' + @Arama + N'%'
       OR Soyad   LIKE N'%' + @Arama + N'%'
       OR Telefon LIKE N'%' + @Arama + N'%'
       OR Email   LIKE N'%' + @Arama + N'%'
    ORDER BY Ad, Soyad;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uye_Getir
    @UyeID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.Uyeler WHERE UyeID = @UyeID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uye_Guncelle
    @UyeID      INT,
    @Ad         NVARCHAR(50),
    @Soyad      NVARCHAR(50),
    @Telefon    NVARCHAR(20),
    @Email      NVARCHAR(120) = NULL,
    @DogumTarihi DATE         = NULL,
    @Cinsiyet   NVARCHAR(15)  = N'Belirtilmedi',
    @Aktif      BIT           = 1
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50004, N'Güncellenecek üye bulunamadı.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Uyeler WHERE Telefon = @Telefon AND UyeID <> @UyeID)
        THROW 50003, N'Bu telefon numarası başka bir üyede kayıtlı.', 1;

    UPDATE dbo.Uyeler
       SET Ad = @Ad, Soyad = @Soyad, Telefon = @Telefon,
           Email = NULLIF(@Email, N''), DogumTarihi = @DogumTarihi,
           Cinsiyet = @Cinsiyet, Aktif = @Aktif
     WHERE UyeID = @UyeID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uye_Sil
    @UyeID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50004, N'Silinecek üye bulunamadı.', 1;

    DELETE FROM dbo.Uyeler WHERE UyeID = @UyeID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uye_Kombo
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UyeID,
           Ad + N' ' + Soyad + CASE WHEN Aktif = 0 THEN N' (Pasif)' ELSE N'' END AS AdSoyad
    FROM dbo.Uyeler
    ORDER BY Ad, Soyad;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Plan_Ekle
    @PlanAdi  NVARCHAR(60),
    @SureAy   TINYINT,
    @Fiyat    DECIMAL(10,2),
    @Aciklama NVARCHAR(250) = NULL,
    @Aktif    BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF LTRIM(RTRIM(ISNULL(@PlanAdi, N''))) = N''
        THROW 50010, N'Plan adı zorunludur.', 1;
    IF EXISTS (SELECT 1 FROM dbo.UyelikPlanlari WHERE PlanAdi = @PlanAdi)
        THROW 50011, N'Bu isimde bir plan zaten var.', 1;

    INSERT INTO dbo.UyelikPlanlari (PlanAdi, SureAy, Fiyat, Aciklama, Aktif)
    VALUES (@PlanAdi, @SureAy, @Fiyat, NULLIF(@Aciklama, N''), @Aktif);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Plan_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT PlanID, PlanAdi, SureAy, Fiyat, Aciklama, Aktif
    FROM dbo.UyelikPlanlari
    WHERE ISNULL(@Arama, N'') = N''
       OR PlanAdi LIKE N'%' + @Arama + N'%'
    ORDER BY Fiyat;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Plan_Getir
    @PlanID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.UyelikPlanlari WHERE PlanID = @PlanID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Plan_Guncelle
    @PlanID   INT,
    @PlanAdi  NVARCHAR(60),
    @SureAy   TINYINT,
    @Fiyat    DECIMAL(10,2),
    @Aciklama NVARCHAR(250) = NULL,
    @Aktif    BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.UyelikPlanlari WHERE PlanID = @PlanID)
        THROW 50012, N'Güncellenecek plan bulunamadı.', 1;
    IF EXISTS (SELECT 1 FROM dbo.UyelikPlanlari WHERE PlanAdi = @PlanAdi AND PlanID <> @PlanID)
        THROW 50011, N'Bu isimde başka bir plan var.', 1;

    UPDATE dbo.UyelikPlanlari
       SET PlanAdi = @PlanAdi, SureAy = @SureAy, Fiyat = @Fiyat,
           Aciklama = NULLIF(@Aciklama, N''), Aktif = @Aktif
     WHERE PlanID = @PlanID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Plan_Sil
    @PlanID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.UyelikPlanlari WHERE PlanID = @PlanID)
        THROW 50012, N'Silinecek plan bulunamadı.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Uyelikler WHERE PlanID = @PlanID)
        THROW 50013, N'Bu plana bağlı üyelikler var. Önce üyelikleri silin.', 1;

    DELETE FROM dbo.UyelikPlanlari WHERE PlanID = @PlanID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Plan_Kombo
AS
BEGIN
    SET NOCOUNT ON;
    SELECT PlanID,
           PlanAdi + N' · ' + CONVERT(NVARCHAR(10), SureAy) + N' ay · ' +
           CONVERT(NVARCHAR(20), CAST(Fiyat AS DECIMAL(10,0))) + N' ₺' +
           CASE WHEN Aktif = 0 THEN N' (Pasif)' ELSE N'' END AS Etiket
    FROM dbo.UyelikPlanlari
    ORDER BY Fiyat;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Egitmen_Ekle
    @Ad       NVARCHAR(50),
    @Soyad    NVARCHAR(50),
    @Uzmanlik NVARCHAR(80),
    @Telefon  NVARCHAR(20)  = NULL,
    @Maas     DECIMAL(10,2),
    @IseGirisTarihi DATE,
    @Aktif    BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF LTRIM(RTRIM(ISNULL(@Ad, N''))) = N'' OR LTRIM(RTRIM(ISNULL(@Soyad, N''))) = N''
        THROW 50020, N'Eğitmen adı ve soyadı zorunludur.', 1;

    INSERT INTO dbo.Egitmenler (Ad, Soyad, Uzmanlik, Telefon, Maas, IseGirisTarihi, Aktif)
    VALUES (@Ad, @Soyad, @Uzmanlik, NULLIF(@Telefon, N''), @Maas, @IseGirisTarihi, @Aktif);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Egitmen_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT EgitmenID, Ad, Soyad, Ad + N' ' + Soyad AS AdSoyad,
           Uzmanlik, Telefon, Maas, IseGirisTarihi, Aktif
    FROM dbo.Egitmenler
    WHERE ISNULL(@Arama, N'') = N''
       OR Ad LIKE N'%' + @Arama + N'%'
       OR Soyad LIKE N'%' + @Arama + N'%'
       OR Uzmanlik LIKE N'%' + @Arama + N'%'
    ORDER BY Ad, Soyad;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Egitmen_Getir
    @EgitmenID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.Egitmenler WHERE EgitmenID = @EgitmenID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Egitmen_Guncelle
    @EgitmenID INT,
    @Ad        NVARCHAR(50),
    @Soyad     NVARCHAR(50),
    @Uzmanlik  NVARCHAR(80),
    @Telefon   NVARCHAR(20) = NULL,
    @Maas      DECIMAL(10,2),
    @IseGirisTarihi DATE,
    @Aktif     BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Egitmenler WHERE EgitmenID = @EgitmenID)
        THROW 50021, N'Güncellenecek eğitmen bulunamadı.', 1;

    UPDATE dbo.Egitmenler
       SET Ad = @Ad, Soyad = @Soyad, Uzmanlik = @Uzmanlik,
           Telefon = NULLIF(@Telefon, N''), Maas = @Maas,
           IseGirisTarihi = @IseGirisTarihi, Aktif = @Aktif
     WHERE EgitmenID = @EgitmenID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Egitmen_Sil
    @EgitmenID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Egitmenler WHERE EgitmenID = @EgitmenID)
        THROW 50021, N'Silinecek eğitmen bulunamadı.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Dersler WHERE EgitmenID = @EgitmenID)
        THROW 50022, N'Bu eğitmene atanmış dersler var. Önce dersleri silin veya eğitmeni pasife alın.', 1;

    DELETE FROM dbo.Egitmenler WHERE EgitmenID = @EgitmenID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Egitmen_Kombo
AS
BEGIN
    SET NOCOUNT ON;
    SELECT EgitmenID,
           Ad + N' ' + Soyad + N' · ' + Uzmanlik +
           CASE WHEN Aktif = 0 THEN N' (Pasif)' ELSE N'' END AS Etiket
    FROM dbo.Egitmenler
    ORDER BY Ad, Soyad;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Ders_Ekle
    @DersAdi        NVARCHAR(80),
    @EgitmenID      INT,
    @Salon          NVARCHAR(40),
    @Kapasite       INT,
    @Gun            NVARCHAR(15),
    @BaslangicSaati TIME(0),
    @SureDk         INT,
    @Aktif          BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF LTRIM(RTRIM(ISNULL(@DersAdi, N''))) = N''
        THROW 50030, N'Ders adı zorunludur.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Egitmenler WHERE EgitmenID = @EgitmenID)
        THROW 50031, N'Seçilen eğitmen bulunamadı.', 1;

    INSERT INTO dbo.Dersler (DersAdi, EgitmenID, Salon, Kapasite, Gun, BaslangicSaati, SureDk, Aktif)
    VALUES (@DersAdi, @EgitmenID, @Salon, @Kapasite, @Gun, @BaslangicSaati, @SureDk, @Aktif);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Ders_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT  d.DersID, d.DersAdi, d.EgitmenID,
            e.Ad + N' ' + e.Soyad AS EgitmenAdSoyad,
            d.Salon, d.Kapasite, d.Gun, d.BaslangicSaati, d.SureDk, d.Aktif,
            (SELECT COUNT(*) FROM dbo.DersKayitlari k WHERE k.DersID = d.DersID) AS Kayitli
    FROM dbo.Dersler d
    INNER JOIN dbo.Egitmenler e ON e.EgitmenID = d.EgitmenID
    WHERE ISNULL(@Arama, N'') = N''
       OR d.DersAdi LIKE N'%' + @Arama + N'%'
       OR e.Ad LIKE N'%' + @Arama + N'%'
       OR e.Soyad LIKE N'%' + @Arama + N'%'
    ORDER BY d.Gun, d.BaslangicSaati;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Ders_Getir
    @DersID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.Dersler WHERE DersID = @DersID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Ders_Guncelle
    @DersID         INT,
    @DersAdi        NVARCHAR(80),
    @EgitmenID      INT,
    @Salon          NVARCHAR(40),
    @Kapasite       INT,
    @Gun            NVARCHAR(15),
    @BaslangicSaati TIME(0),
    @SureDk         INT,
    @Aktif          BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Dersler WHERE DersID = @DersID)
        THROW 50032, N'Güncellenecek ders bulunamadı.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Egitmenler WHERE EgitmenID = @EgitmenID)
        THROW 50031, N'Seçilen eğitmen bulunamadı.', 1;

    UPDATE dbo.Dersler
       SET DersAdi = @DersAdi, EgitmenID = @EgitmenID, Salon = @Salon,
           Kapasite = @Kapasite, Gun = @Gun, BaslangicSaati = @BaslangicSaati,
           SureDk = @SureDk, Aktif = @Aktif
     WHERE DersID = @DersID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Ders_Sil
    @DersID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Dersler WHERE DersID = @DersID)
        THROW 50032, N'Silinecek ders bulunamadı.', 1;

    
    DELETE FROM dbo.Dersler WHERE DersID = @DersID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Ders_Kombo
AS
BEGIN
    SET NOCOUNT ON;
    SELECT DersID,
           DersAdi + N' · ' + Gun + N' ' + CONVERT(NVARCHAR(5), BaslangicSaati, 108) +
           CASE WHEN Aktif = 0 THEN N' (Pasif)' ELSE N'' END AS Etiket
    FROM dbo.Dersler
    ORDER BY Gun, BaslangicSaati;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Uyelik_Ekle
    @UyeID           INT,
    @PlanID          INT,
    @BaslangicTarihi DATE = NULL,
    @Durum           NVARCHAR(20) = N'Aktif'
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50040, N'Seçilen üye bulunamadı.', 1;

    DECLARE @SureAy TINYINT;
    SELECT @SureAy = SureAy FROM dbo.UyelikPlanlari WHERE PlanID = @PlanID AND Aktif = 1;
    IF @SureAy IS NULL
        THROW 50041, N'Seçilen üyelik planı aktif değil.', 1;

    IF @BaslangicTarihi IS NULL
        SET @BaslangicTarihi = CAST(GETDATE() AS DATE);

    DECLARE @BitisTarihi DATE = DATEADD(MONTH, @SureAy, @BaslangicTarihi);

    IF @Durum = N'Aktif' AND @BitisTarihi < CAST(GETDATE() AS DATE)
        SET @Durum = N'Süresi Doldu';

    INSERT INTO dbo.Uyelikler (UyeID, PlanID, BaslangicTarihi, BitisTarihi, Durum)
    VALUES (@UyeID, @PlanID, @BaslangicTarihi, @BitisTarihi, @Durum);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uyelik_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT  u.UyelikID, u.UyeID,
            m.Ad + N' ' + m.Soyad AS UyeAdSoyad,
            u.PlanID, p.PlanAdi,
            u.BaslangicTarihi, u.BitisTarihi, u.Durum,
            DATEDIFF(DAY, CAST(GETDATE() AS DATE), u.BitisTarihi) AS KalanGun
    FROM dbo.Uyelikler u
    INNER JOIN dbo.Uyeler m ON m.UyeID = u.UyeID
    INNER JOIN dbo.UyelikPlanlari p ON p.PlanID = u.PlanID
    WHERE ISNULL(@Arama, N'') = N''
       OR m.Ad LIKE N'%' + @Arama + N'%'
       OR m.Soyad LIKE N'%' + @Arama + N'%'
       OR p.PlanAdi LIKE N'%' + @Arama + N'%'
       OR u.Durum LIKE N'%' + @Arama + N'%'
    ORDER BY u.BitisTarihi DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uyelik_Getir
    @UyelikID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.Uyelikler WHERE UyelikID = @UyelikID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uyelik_Guncelle
    @UyelikID        INT,
    @UyeID           INT,
    @PlanID          INT,
    @BaslangicTarihi DATE,
    @Durum           NVARCHAR(20) = N'Aktif'
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Uyelikler WHERE UyelikID = @UyelikID)
        THROW 50042, N'Güncellenecek üyelik bulunamadı.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50040, N'Seçilen üye bulunamadı.', 1;

    DECLARE @SureAy TINYINT;
    SELECT @SureAy = SureAy FROM dbo.UyelikPlanlari WHERE PlanID = @PlanID AND Aktif = 1;
    IF @SureAy IS NULL
        THROW 50041, N'Seçilen üyelik planı aktif değil.', 1;

    DECLARE @BitisTarihi DATE = DATEADD(MONTH, @SureAy, @BaslangicTarihi);

    UPDATE dbo.Uyelikler
       SET UyeID = @UyeID, PlanID = @PlanID,
           BaslangicTarihi = @BaslangicTarihi,
           BitisTarihi = @BitisTarihi, Durum = @Durum
     WHERE UyelikID = @UyelikID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uyelik_Sil
    @UyelikID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Uyelikler WHERE UyelikID = @UyelikID)
        THROW 50042, N'Silinecek üyelik bulunamadı.', 1;

    DELETE FROM dbo.Uyelikler WHERE UyelikID = @UyelikID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Uyelik_Kombo
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.UyelikID,
           m.Ad + N' ' + m.Soyad + N' · ' + p.PlanAdi + N' · ' +
           CONVERT(NVARCHAR(10), u.BitisTarihi, 104) AS Etiket
    FROM dbo.Uyelikler u
    INNER JOIN dbo.Uyeler m ON m.UyeID = u.UyeID
    INNER JOIN dbo.UyelikPlanlari p ON p.PlanID = u.PlanID
    ORDER BY m.Ad, m.Soyad, u.BitisTarihi DESC;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Odeme_Ekle
    @UyelikID     INT,
    @Tutar        DECIMAL(10,2),
    @OdemeTarihi  DATETIME2(0) = NULL,
    @OdemeYontemi NVARCHAR(20),
    @Aciklama     NVARCHAR(250) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Uyelikler WHERE UyelikID = @UyelikID)
        THROW 50050, N'Seçilen üyelik bulunamadı.', 1;
    IF @Tutar <= 0
        THROW 50051, N'Ödeme tutarı sıfırdan büyük olmalıdır.', 1;
    IF @OdemeTarihi IS NULL
        SET @OdemeTarihi = SYSDATETIME();

    INSERT INTO dbo.Odemeler (UyelikID, Tutar, OdemeTarihi, OdemeYontemi, Aciklama)
    VALUES (@UyelikID, @Tutar, @OdemeTarihi, @OdemeYontemi, NULLIF(@Aciklama, N''));

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Odeme_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT  o.OdemeID, o.UyelikID,
            m.Ad + N' ' + m.Soyad AS UyeAdSoyad,
            p.PlanAdi,
            o.Tutar, o.OdemeTarihi, o.OdemeYontemi, o.Aciklama
    FROM dbo.Odemeler o
    INNER JOIN dbo.Uyelikler u ON u.UyelikID = o.UyelikID
    INNER JOIN dbo.Uyeler m ON m.UyeID = u.UyeID
    INNER JOIN dbo.UyelikPlanlari p ON p.PlanID = u.PlanID
    WHERE ISNULL(@Arama, N'') = N''
       OR m.Ad LIKE N'%' + @Arama + N'%'
       OR m.Soyad LIKE N'%' + @Arama + N'%'
       OR o.OdemeYontemi LIKE N'%' + @Arama + N'%'
       OR p.PlanAdi LIKE N'%' + @Arama + N'%'
    ORDER BY o.OdemeTarihi DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Odeme_Getir
    @OdemeID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.Odemeler WHERE OdemeID = @OdemeID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Odeme_Guncelle
    @OdemeID      INT,
    @UyelikID     INT,
    @Tutar        DECIMAL(10,2),
    @OdemeTarihi  DATETIME2(0),
    @OdemeYontemi NVARCHAR(20),
    @Aciklama     NVARCHAR(250) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Odemeler WHERE OdemeID = @OdemeID)
        THROW 50052, N'Güncellenecek ödeme bulunamadı.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Uyelikler WHERE UyelikID = @UyelikID)
        THROW 50050, N'Seçilen üyelik bulunamadı.', 1;
    IF @Tutar <= 0
        THROW 50051, N'Ödeme tutarı sıfırdan büyük olmalıdır.', 1;

    UPDATE dbo.Odemeler
       SET UyelikID = @UyelikID, Tutar = @Tutar, OdemeTarihi = @OdemeTarihi,
           OdemeYontemi = @OdemeYontemi, Aciklama = NULLIF(@Aciklama, N'')
     WHERE OdemeID = @OdemeID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Odeme_Sil
    @OdemeID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Odemeler WHERE OdemeID = @OdemeID)
        THROW 50052, N'Silinecek ödeme bulunamadı.', 1;

    DELETE FROM dbo.Odemeler WHERE OdemeID = @OdemeID;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Kayit_Ekle
    @UyeID  INT,
    @DersID INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50060, N'Seçilen üye bulunamadı.', 1;

    DECLARE @Kapasite INT;
    SELECT @Kapasite = Kapasite FROM dbo.Dersler WHERE DersID = @DersID AND Aktif = 1;
    IF @Kapasite IS NULL
        THROW 50061, N'Seçilen ders aktif değil.', 1;

    IF EXISTS (SELECT 1 FROM dbo.DersKayitlari WHERE UyeID = @UyeID AND DersID = @DersID)
        THROW 50062, N'Üye bu derse zaten kayıtlı.', 1;

    IF (SELECT COUNT(*) FROM dbo.DersKayitlari WHERE DersID = @DersID) >= @Kapasite
        THROW 50063, N'Ders kapasitesi dolu.', 1;

    INSERT INTO dbo.DersKayitlari (UyeID, DersID)
    VALUES (@UyeID, @DersID);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Kayit_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT  k.KayitID, k.UyeID,
            m.Ad + N' ' + m.Soyad AS UyeAdSoyad,
            k.DersID, d.DersAdi, d.Gun, d.BaslangicSaati,
            k.KayitTarihi
    FROM dbo.DersKayitlari k
    INNER JOIN dbo.Uyeler m ON m.UyeID = k.UyeID
    INNER JOIN dbo.Dersler d ON d.DersID = k.DersID
    WHERE ISNULL(@Arama, N'') = N''
       OR m.Ad LIKE N'%' + @Arama + N'%'
       OR m.Soyad LIKE N'%' + @Arama + N'%'
       OR d.DersAdi LIKE N'%' + @Arama + N'%'
    ORDER BY k.KayitTarihi DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Kayit_Getir
    @KayitID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.DersKayitlari WHERE KayitID = @KayitID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Kayit_Guncelle
    @KayitID INT,
    @UyeID   INT,
    @DersID  INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.DersKayitlari WHERE KayitID = @KayitID)
        THROW 50064, N'Güncellenecek kayıt bulunamadı.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50060, N'Seçilen üye bulunamadı.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Dersler WHERE DersID = @DersID AND Aktif = 1)
        THROW 50061, N'Seçilen ders aktif değil.', 1;
    IF EXISTS (SELECT 1 FROM dbo.DersKayitlari WHERE UyeID = @UyeID AND DersID = @DersID AND KayitID <> @KayitID)
        THROW 50062, N'Üye bu derse zaten kayıtlı.', 1;

    DECLARE @Kapasite INT = (SELECT Kapasite FROM dbo.Dersler WHERE DersID = @DersID);
    IF (SELECT COUNT(*) FROM dbo.DersKayitlari WHERE DersID = @DersID AND KayitID <> @KayitID) >= @Kapasite
        THROW 50063, N'Ders kapasitesi dolu.', 1;

    UPDATE dbo.DersKayitlari
       SET UyeID = @UyeID, DersID = @DersID
     WHERE KayitID = @KayitID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Kayit_Sil
    @KayitID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.DersKayitlari WHERE KayitID = @KayitID)
        THROW 50064, N'Silinecek kayıt bulunamadı.', 1;

    DELETE FROM dbo.DersKayitlari WHERE KayitID = @KayitID;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Denetim_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (300) DenetimID, TabloAdi, Islem, KayitID, Aciklama, Kullanici, Tarih
    FROM dbo.DenetimKaydi
    WHERE ISNULL(@Arama, N'') = N''
       OR TabloAdi LIKE N'%' + @Arama + N'%'
       OR Islem LIKE N'%' + @Arama + N'%'
       OR Aciklama LIKE N'%' + @Arama + N'%'
    ORDER BY DenetimID DESC;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Istatistik_Ozet
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        (SELECT COUNT(*) FROM dbo.Uyeler WHERE Aktif = 1) AS ToplamUye,
        (SELECT COUNT(*) FROM dbo.Uyelikler
          WHERE Durum = N'Aktif' AND BitisTarihi >= CAST(GETDATE() AS DATE)) AS AktifUyelik,
        (SELECT ISNULL(SUM(Tutar), 0) FROM dbo.Odemeler
          WHERE OdemeTarihi >= DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1)) AS AylikGelir,
        (SELECT COUNT(*) FROM dbo.Uyelikler
          WHERE Durum = N'Aktif'
            AND BitisTarihi BETWEEN CAST(GETDATE() AS DATE) AND DATEADD(DAY, 15, CAST(GETDATE() AS DATE))) AS YaklasanBitis,
        (SELECT COUNT(*) FROM dbo.Dersler WHERE Aktif = 1) AS AktifDers,
        (SELECT COUNT(*) FROM dbo.Egitmenler WHERE Aktif = 1) AS AktifEgitmen;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_SonOdemeler
    @Top INT = 8
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (@Top)
           o.OdemeID,
           m.Ad + N' ' + m.Soyad AS Uye,
           p.PlanAdi,
           o.Tutar,
           o.OdemeTarihi,
           o.OdemeYontemi
    FROM dbo.Odemeler o
    INNER JOIN dbo.Uyelikler u ON u.UyelikID = o.UyelikID
    INNER JOIN dbo.Uyeler m ON m.UyeID = u.UyeID
    INNER JOIN dbo.UyelikPlanlari p ON p.PlanID = u.PlanID
    ORDER BY o.OdemeTarihi DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_AylikGelir
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Yil, Ay, OdemeSayisi, ToplamGelir
    FROM dbo.vw_AylikGelir
    ORDER BY Yil, Ay;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_EnCokOdeyenUyeler
    @Top INT = 5
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (@Top) UyeID, UyeAdSoyad, Telefon, OdemeSayisi, ToplamOdeme
    FROM dbo.vw_EnCokOdeyenUyeler
    ORDER BY ToplamOdeme DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_EnPahaliPlan
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (1) PlanID, PlanAdi, SureAy, Fiyat, UyeSayisi
    FROM dbo.vw_EnPahaliPlan;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_PopulerDersler
AS
BEGIN
    SET NOCOUNT ON;
    SELECT DersID, DersAdi, Egitmen, Gun, BaslangicSaati, Kapasite, Kayitli, DolulukYuzde
    FROM dbo.vw_PopulerDersler
    ORDER BY Kayitli DESC, DersAdi;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_SuresiYaklasanlar
    @Gun INT = 15
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UyelikID, UyeAdSoyad, Telefon, PlanAdi, BitisTarihi, KalanGun
    FROM dbo.vw_SuresiYaklasanUyelikler
    WHERE KalanGun BETWEEN 0 AND @Gun
    ORDER BY KalanGun;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_EgitmenYuku
AS
BEGIN
    SET NOCOUNT ON;
    SELECT EgitmenID, EgitmenAdSoyad, Uzmanlik, DersSayisi, ToplamKayit
    FROM dbo.vw_EgitmenDersYuku
    ORDER BY DersSayisi DESC, EgitmenAdSoyad;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_UyeDetay
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UyeID, AdSoyad, Telefon, Email, PlanAdi, BaslangicTarihi,
           BitisTarihi, Durum, ToplamOdeme
    FROM dbo.vw_UyeDetay
    ORDER BY AdSoyad;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Saglik_Kontrol
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 1 AS Durum, DB_NAME() AS Veritabani, SUSER_SNAME() AS Kullanici;
END
GO

/* =====================================================================
   MAĞAZA (SUPPLEMENT) — ürün yönetimi, satış ve rapor komutları
   ===================================================================== */

CREATE OR ALTER PROCEDURE dbo.sp_Supplement_Ekle
    @Ad       NVARCHAR(80),
    @Marka    NVARCHAR(50),
    @Kategori NVARCHAR(30),
    @Miktar   INT,
    @Fiyat    DECIMAL(10,2),
    @Stok     INT = 0,
    @Aktif    BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF LTRIM(RTRIM(ISNULL(@Ad, N''))) = N'' OR LTRIM(RTRIM(ISNULL(@Marka, N''))) = N''
        THROW 50101, N'Ürün adı ve marka zorunludur.', 1;
    IF LTRIM(RTRIM(ISNULL(@Kategori, N''))) = N''
        THROW 50103, N'Kategori seçilmelidir.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Supplementler WHERE Ad = @Ad AND Marka = @Marka)
        THROW 50102, N'Bu adda ve markada bir ürün zaten kayıtlı.', 1;

    INSERT INTO dbo.Supplementler (Ad, Marka, Kategori, Miktar, Fiyat, Stok, Aktif)
    VALUES (@Ad, @Marka, @Kategori, @Miktar, @Fiyat, @Stok, @Aktif);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Supplement_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT  SupplementID, Ad, Marka, Kategori, Miktar, Fiyat, Stok, Aktif,
            CASE WHEN Aktif = 0 THEN N'Pasif'
                 WHEN Stok = 0 THEN N'Tükendi'
                 WHEN Stok <= 5 THEN N'Kritik'
                 ELSE N'Stokta' END AS StokDurumu
    FROM dbo.Supplementler
    WHERE ISNULL(@Arama, N'') = N''
       OR Ad LIKE N'%' + @Arama + N'%'
       OR Marka LIKE N'%' + @Arama + N'%'
       OR Kategori LIKE N'%' + @Arama + N'%'
    ORDER BY Kategori, Ad, Marka;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Supplement_Getir
    @SupplementID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.Supplementler WHERE SupplementID = @SupplementID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Supplement_Guncelle
    @SupplementID INT,
    @Ad           NVARCHAR(80),
    @Marka        NVARCHAR(50),
    @Kategori     NVARCHAR(30),
    @Miktar       INT,
    @Fiyat        DECIMAL(10,2),
    @Stok         INT = 0,
    @Aktif        BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Supplementler WHERE SupplementID = @SupplementID)
        THROW 50104, N'Güncellenecek ürün bulunamadı.', 1;
    IF LTRIM(RTRIM(ISNULL(@Ad, N''))) = N'' OR LTRIM(RTRIM(ISNULL(@Marka, N''))) = N''
        THROW 50101, N'Ürün adı ve marka zorunludur.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Supplementler WHERE Ad = @Ad AND Marka = @Marka AND SupplementID <> @SupplementID)
        THROW 50102, N'Bu adda ve markada başka bir ürün var.', 1;

    UPDATE dbo.Supplementler
       SET Ad = @Ad, Marka = @Marka, Kategori = @Kategori, Miktar = @Miktar,
           Fiyat = @Fiyat, Stok = @Stok, Aktif = @Aktif
     WHERE SupplementID = @SupplementID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Supplement_Sil
    @SupplementID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Supplementler WHERE SupplementID = @SupplementID)
        THROW 50104, N'Silinecek ürün bulunamadı.', 1;

    DELETE FROM dbo.Supplementler WHERE SupplementID = @SupplementID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Supplement_Kombo
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SupplementID,
           Ad + N' · ' + Marka + N' · ' + CONVERT(NVARCHAR(20), CAST(Fiyat AS DECIMAL(10,0))) + N' ₺' +
           CASE WHEN Aktif = 0 THEN N' (Pasif)'
                WHEN Stok = 0 THEN N' (Tükendi)'
                ELSE N' (Stok: ' + CONVERT(NVARCHAR(10), Stok) + N')' END AS Etiket
    FROM dbo.Supplementler
    ORDER BY Ad, Marka;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_SupplementSatis_Ekle
    @UyeID        INT,
    @SupplementID INT,
    @Adet         INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50120, N'Seçilen üye bulunamadı.', 1;
    IF @Adet IS NULL OR @Adet < 1 OR @Adet > 100
        THROW 50122, N'Satış adedi 1 ile 100 arasında olmalıdır.', 1;

    DECLARE @Fiyat DECIMAL(10,2), @Stok INT, @Aktif BIT;
    SELECT @Fiyat = Fiyat, @Stok = Stok, @Aktif = Aktif
    FROM dbo.Supplementler WHERE SupplementID = @SupplementID;
    IF @Fiyat IS NULL
        THROW 50121, N'Seçilen ürün bulunamadı.', 1;
    IF @Aktif = 0
        THROW 50121, N'Seçilen ürün pasif durumda; satışı yapılamaz.', 1;
    IF @Stok < @Adet
        THROW 50123, N'Stok yetersiz: satış adedi mevcut stoktan fazla olamaz.', 1;

    INSERT INTO dbo.SupplementSatislari (SupplementID, UyeID, Adet, BirimFiyat, ToplamTutar)
    VALUES (@SupplementID, @UyeID, @Adet, @Fiyat, @Fiyat * @Adet);

    SELECT SCOPE_IDENTITY() AS YeniID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_SupplementSatis_Listele
    @Arama NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT  x.SatisID, x.UyeID,
            m.Ad + N' ' + m.Soyad AS UyeAdSoyad,
            x.SupplementID,
            s.Ad + N' · ' + s.Marka AS SupplementAd,
            s.Kategori,
            x.Adet, x.BirimFiyat, x.ToplamTutar, x.SatisTarihi
    FROM dbo.SupplementSatislari x
    INNER JOIN dbo.Supplementler s ON s.SupplementID = x.SupplementID
    INNER JOIN dbo.Uyeler m ON m.UyeID = x.UyeID
    WHERE ISNULL(@Arama, N'') = N''
       OR m.Ad LIKE N'%' + @Arama + N'%'
       OR m.Soyad LIKE N'%' + @Arama + N'%'
       OR s.Ad LIKE N'%' + @Arama + N'%'
       OR s.Marka LIKE N'%' + @Arama + N'%'
       OR s.Kategori LIKE N'%' + @Arama + N'%'
    ORDER BY x.SatisTarihi DESC, x.SatisID DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_SupplementSatis_Getir
    @SatisID INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.SupplementSatislari WHERE SatisID = @SatisID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_SupplementSatis_Guncelle
    @SatisID      INT,
    @UyeID        INT,
    @SupplementID INT,
    @Adet         INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @EskiUrun INT, @EskiAdet INT;
    SELECT @EskiUrun = SupplementID, @EskiAdet = Adet
    FROM dbo.SupplementSatislari WHERE SatisID = @SatisID;
    IF @EskiUrun IS NULL
        THROW 50124, N'Güncellenecek satış kaydı bulunamadı.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler WHERE UyeID = @UyeID)
        THROW 50120, N'Seçilen üye bulunamadı.', 1;
    IF @Adet IS NULL OR @Adet < 1 OR @Adet > 100
        THROW 50122, N'Satış adedi 1 ile 100 arasında olmalıdır.', 1;

    DECLARE @Fiyat DECIMAL(10,2), @Stok INT, @Aktif BIT;
    SELECT @Fiyat = Fiyat, @Stok = Stok, @Aktif = Aktif
    FROM dbo.Supplementler WHERE SupplementID = @SupplementID;
    IF @Fiyat IS NULL OR (@Aktif = 0 AND @SupplementID <> @EskiUrun)
        THROW 50121, N'Seçilen ürün pasif ya da bulunamadı; satışı yapılamaz.', 1;

    DECLARE @Kullanilabilir INT = @Stok + CASE WHEN @EskiUrun = @SupplementID THEN @EskiAdet ELSE 0 END;
    IF @Kullanilabilir < @Adet
        THROW 50123, N'Stok yetersiz: satış adedi mevcut stoktan fazla olamaz.', 1;

    UPDATE dbo.SupplementSatislari
       SET UyeID = @UyeID, SupplementID = @SupplementID, Adet = @Adet,
           BirimFiyat = @Fiyat, ToplamTutar = @Fiyat * @Adet
     WHERE SatisID = @SatisID;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_SupplementSatis_Sil
    @SatisID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.SupplementSatislari WHERE SatisID = @SatisID)
        THROW 50124, N'Silinecek satış kaydı bulunamadı.', 1;

    DELETE FROM dbo.SupplementSatislari WHERE SatisID = @SatisID;
END
GO


CREATE OR ALTER PROCEDURE dbo.sp_Magaza_Ozet
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @AyBas DATE = DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1);
    SELECT
        (SELECT COUNT(*) FROM dbo.Supplementler WHERE Aktif = 1) AS AktifUrun,
        (SELECT COUNT(*) FROM dbo.SupplementSatislari WHERE SatisTarihi >= @AyBas) AS BuAySatis,
        (SELECT ISNULL(SUM(ToplamTutar), 0) FROM dbo.SupplementSatislari WHERE SatisTarihi >= @AyBas) AS BuAyGelir,
        (SELECT COUNT(*) FROM dbo.Supplementler WHERE Aktif = 1 AND Stok <= 5) AS KritikStok,
        (SELECT ISNULL(SUM(Stok), 0) FROM dbo.Supplementler WHERE Aktif = 1) AS ToplamStok;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_MagazaSatisOzet
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Yil, Ay, SatisSayisi, ToplamGelir
    FROM dbo.vw_MagazaSatisOzet
    ORDER BY Yil, Ay;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_Rapor_EnCokSatanSupplementler
    @Top INT = 10
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (@Top) SupplementID, Urun, Kategori, SatisSayisi, SatilanAdet, ToplamGelir, Stok
    FROM dbo.vw_EnCokSatanSupplementler
    ORDER BY SatilanAdet DESC, ToplamGelir DESC, Urun;
END
GO

PRINT N'Stored procedure''ler hazır.';
GO

/* ==============================================================================
   6 / 7 - TRIGGER'LAR
   ============================================================================== */


USE FitDB;
GO
SET NOCOUNT ON;
GO


CREATE OR ALTER TRIGGER dbo.trg_Uyeler_Denetim
ON dbo.Uyeler
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'Uyeler',
            CASE WHEN d.UyeID IS NULL THEN N'INSERT'
                 WHEN i.UyeID IS NULL THEN N'DELETE'
                 ELSE N'UPDATE' END,
            COALESCE(i.UyeID, d.UyeID),
            CONCAT(N'Üye: ',
                   COALESCE(i.Ad + N' ' + i.Soyad, d.Ad + N' ' + d.Soyad),
                   N' / Tel: ',
                   COALESCE(i.Telefon, d.Telefon))
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.UyeID = i.UyeID;
END
GO


CREATE OR ALTER TRIGGER dbo.trg_Odemeler_Islem
ON dbo.Odemeler
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'Odemeler',
            CASE WHEN d.OdemeID IS NULL THEN N'INSERT'
                 WHEN i.OdemeID IS NULL THEN N'DELETE'
                 ELSE N'UPDATE' END,
            COALESCE(i.OdemeID, d.OdemeID),
            CONCAT(N'Ödeme tutarı: ',
                   CONVERT(NVARCHAR(30), COALESCE(i.Tutar, d.Tutar)),
                   N' ₺ / Üyelik No: ',
                   COALESCE(i.UyelikID, d.UyelikID))
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.OdemeID = i.OdemeID;

    
    UPDATE u
       SET u.Durum = N'Aktif'
    FROM dbo.Uyelikler u
    INNER JOIN inserted i ON i.UyelikID = u.UyelikID
    WHERE u.BitisTarihi >= CAST(GETDATE() AS DATE)
      AND u.Durum = N'Beklemede';
END
GO


CREATE OR ALTER TRIGGER dbo.trg_Dersler_Sil
ON dbo.Dersler
INSTEAD OF DELETE
AS
BEGIN
    SET NOCOUNT ON;

    
    UPDATE d
       SET d.Aktif = 0
    FROM dbo.Dersler d
    INNER JOIN deleted del ON del.DersID = d.DersID
    WHERE EXISTS (SELECT 1 FROM dbo.DersKayitlari k WHERE k.DersID = del.DersID);

    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'Dersler', N'SOFT DELETE', del.DersID,
            N'Kayıtlı üyesi olduğu için pasife alındı: ' + del.DersAdi
    FROM deleted del
    WHERE EXISTS (SELECT 1 FROM dbo.DersKayitlari k WHERE k.DersID = del.DersID);

    
    DELETE d
    FROM dbo.Dersler d
    INNER JOIN deleted del ON del.DersID = d.DersID
    WHERE NOT EXISTS (SELECT 1 FROM dbo.DersKayitlari k WHERE k.DersID = del.DersID);

    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'Dersler', N'DELETE', del.DersID,
            N'Ders silindi: ' + del.DersAdi
    FROM deleted del
    WHERE NOT EXISTS (SELECT 1 FROM dbo.DersKayitlari k WHERE k.DersID = del.DersID);
END
GO

CREATE OR ALTER TRIGGER dbo.trg_Supplementler_Denetim
ON dbo.Supplementler
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'Supplementler',
            CASE WHEN d.SupplementID IS NULL THEN N'INSERT' ELSE N'UPDATE' END,
            i.SupplementID,
            CONCAT(N'Ürün: ', i.Ad, N' / ', i.Marka, N' / Fiyat: ',
                   CONVERT(NVARCHAR(30), i.Fiyat), N' ₺ / Stok: ', i.Stok)
    FROM inserted i
    LEFT JOIN deleted d ON d.SupplementID = i.SupplementID
    -- Yalnızca stok değişimi (satış trigger'ının stok düşüşü) ürün güncellemesi olarak loglanmaz
    WHERE d.SupplementID IS NULL
       OR i.Ad <> d.Ad OR i.Marka <> d.Marka OR i.Kategori <> d.Kategori
       OR i.Miktar <> d.Miktar OR i.Fiyat <> d.Fiyat OR i.Aktif <> d.Aktif;
END
GO


CREATE OR ALTER TRIGGER dbo.trg_Supplementler_Sil
ON dbo.Supplementler
INSTEAD OF DELETE
AS
BEGIN
    SET NOCOUNT ON;

    
    UPDATE s
       SET s.Aktif = 0
    FROM dbo.Supplementler s
    INNER JOIN deleted del ON del.SupplementID = s.SupplementID
    WHERE EXISTS (SELECT 1 FROM dbo.SupplementSatislari x WHERE x.SupplementID = del.SupplementID);

    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'Supplementler', N'SOFT DELETE', del.SupplementID,
            N'Satışı olduğu için pasife alındı: ' + del.Ad + N' · ' + del.Marka
    FROM deleted del
    WHERE EXISTS (SELECT 1 FROM dbo.SupplementSatislari x WHERE x.SupplementID = del.SupplementID);

    
    DELETE s
    FROM dbo.Supplementler s
    INNER JOIN deleted del ON del.SupplementID = s.SupplementID
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SupplementSatislari x WHERE x.SupplementID = del.SupplementID);

    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'Supplementler', N'DELETE', del.SupplementID,
            N'Ürün silindi: ' + del.Ad + N' · ' + del.Marka
    FROM deleted del
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SupplementSatislari x WHERE x.SupplementID = del.SupplementID);
END
GO


CREATE OR ALTER TRIGGER dbo.trg_SupplementSatis_Stok
ON dbo.SupplementSatislari
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    -- Çok satırlı ekleme/güncellemede aynı ürün için adetler önce toplanır
    UPDATE s
       SET s.Stok = s.Stok + d.Toplam
    FROM dbo.Supplementler s
    INNER JOIN (SELECT SupplementID, SUM(Adet) AS Toplam FROM deleted GROUP BY SupplementID) d
        ON d.SupplementID = s.SupplementID;

    UPDATE s
       SET s.Stok = s.Stok - i.Toplam
    FROM dbo.Supplementler s
    INNER JOIN (SELECT SupplementID, SUM(Adet) AS Toplam FROM inserted GROUP BY SupplementID) i
        ON i.SupplementID = s.SupplementID;

    
    IF EXISTS (SELECT 1 FROM dbo.Supplementler s
               INNER JOIN inserted i ON i.SupplementID = s.SupplementID
               WHERE s.Stok < 0)
        THROW 50130, N'Stok yetersiz: satış adedi mevcut stoktan fazla olamaz.', 1;

    
    INSERT INTO dbo.DenetimKaydi (TabloAdi, Islem, KayitID, Aciklama)
    SELECT  N'SupplementSatislari',
            CASE WHEN d.SatisID IS NULL THEN N'INSERT'
                 WHEN i.SatisID IS NULL THEN N'DELETE'
                 ELSE N'UPDATE' END,
            COALESCE(i.SatisID, d.SatisID),
            CONCAT(N'Mağaza satışı: ', COALESCE(i.Adet, d.Adet), N' adet × ',
                   CONVERT(NVARCHAR(30), COALESCE(i.BirimFiyat, d.BirimFiyat)), N' ₺ = ',
                   CONVERT(NVARCHAR(30), COALESCE(i.ToplamTutar, d.ToplamTutar)),
                   N' ₺ / Üye No: ', COALESCE(i.UyeID, d.UyeID))
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.SatisID = i.SatisID;
END
GO

PRINT N'Trigger''lar hazır.';
GO

/* ==============================================================================
   7 / 7 - ÖRNEK VERİLER
   ============================================================================== */


USE FitDB;
GO
SET NOCOUNT ON;
GO


IF NOT EXISTS (SELECT 1 FROM dbo.UyelikPlanlari)
BEGIN
    INSERT INTO dbo.UyelikPlanlari (PlanAdi, SureAy, Fiyat, Aciklama, Aktif) VALUES
        (N'Aylık',     1,  1200.00, N'Esnek başlangıç; tüm salon alanları ve grup dersleri.', 1),
        (N'3 Aylık',   3,  3200.00, N'Popüler seçim; 3 ay boyunca sınırsız kullanım.', 1),
        (N'6 Aylık',   6,  5800.00, N'Düzenli antrenman yapanlar için ideal paket.', 1),
        (N'Yıllık',   12,  9900.00, N'En avantajlı paket; 12 ay sınırsız üyelik.', 1);
END
GO


IF NOT EXISTS (SELECT 1 FROM dbo.Egitmenler)
BEGIN
    INSERT INTO dbo.Egitmenler (Ad, Soyad, Uzmanlik, Telefon, Maas, IseGirisTarihi, Aktif) VALUES
        (N'Arda',  N'Tunç',  N'Kuvvet & Kondisyon', N'05002000001', 42000.00, '2021-03-01', 1),
        (N'Melis', N'Doğan', N'Yoga & Pilates',      N'05002000002', 38000.00, '2022-06-15', 1),
        (N'Kerem', N'Aksoy', N'CrossFit',            N'05002000003', 40000.00, '2020-09-10', 1),
        (N'Sinan', N'Bulut', N'Boks',                N'05002000004', 36000.00, '2023-01-20', 1);
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Uyeler)
BEGIN
    
    INSERT INTO dbo.Uyeler (Ad, Soyad, Telefon, Email, DogumTarihi, Cinsiyet, Aktif) VALUES
        (N'Ayşe',  N'Yılmaz',  N'05001000001', N'ayse.yilmaz@example.com',  '1994-03-12', N'Kadın',       1),
        (N'Mehmet',N'Demir',   N'05001000002', N'mehmet.demir@example.com', '1988-07-21', N'Erkek',       1),
        (N'Zeynep',N'Kaya',    N'05001000003', N'zeynep.kaya@example.com',  '1996-11-02', N'Kadın',       1),
        (N'Emre',  N'Çelik',   N'05001000004', N'emre.celik@example.com',   '1992-01-30', N'Erkek',       1),
        (N'Elif',  N'Şahin',   N'05001000005', N'elif.sahin@example.com',   '1999-05-18', N'Kadın',       1),
        (N'Burak', N'Aydın',   N'05001000006', N'burak.aydin@example.com',  '1990-09-09', N'Erkek',       1),
        (N'Selin', N'Koç',     N'05001000007', N'selin.koc@example.com',    '1997-12-25', N'Kadın',       1),
        (N'Mert',  N'Arslan',  N'05001000008', N'mert.arslan@example.com',  '1993-04-14', N'Erkek',       1),
        (N'Deniz', N'Yıldız',  N'05001000009', N'deniz.yildiz@example.com', '2000-08-08', N'Belirtilmedi',1),
        (N'Cansu', N'Öztürk',  N'05001000010', N'cansu.ozturk@example.com', '1995-06-03', N'Kadın',       1),
        (N'Arda',  N'Yalçın',  N'05001000011', N'arda.yalcin@example.com',  '1987-02-17', N'Erkek',       1),
        (N'Ece',   N'Aksu',    N'05001000012', N'ece.aksu@example.com',     '2001-10-11', N'Kadın',       1),
        (N'Kaan',  N'Erdem',   N'05001000013', N'kaan.erdem@example.com',   '1985-03-27', N'Erkek',       1),
        (N'Lara',  N'Şen',     N'05001000014', N'lara.sen@example.com',     '1998-09-23', N'Kadın',       1);

    
    IF NOT EXISTS (SELECT 1 FROM dbo.Dersler)
    BEGIN
        INSERT INTO dbo.Dersler (DersAdi, EgitmenID, Salon, Kapasite, Gun, BaslangicSaati, SureDk, Aktif)
        SELECT s.DersAdi, e.EgitmenID, s.Salon, s.Kapasite, s.Gun, s.Saat, s.Sure, 1
        FROM (VALUES
            (N'Full Body Antrenman', N'Arda',  N'Tunç',  N'Salon A', 15, N'Pazartesi', CAST('18:30' AS TIME(0)), 60),
            (N'Fonksiyonel Fit',     N'Arda',  N'Tunç',  N'Salon A', 12, N'Çarşamba', CAST('19:00' AS TIME(0)), 45),
            (N'Yoga & Esneklik',     N'Melis', N'Doğan', N'Stüdyo',  20, N'Salı',     CAST('10:00' AS TIME(0)), 60),
            (N'Pilates',             N'Melis', N'Doğan', N'Stüdyo',  15, N'Perşembe', CAST('11:00' AS TIME(0)), 50),
            (N'CrossFit',            N'Kerem', N'Aksoy', N'Box',     10, N'Cuma',     CAST('20:00' AS TIME(0)), 60),
            (N'Kardiyo Blok',        N'Kerem', N'Aksoy', N'Salon B', 18, N'Cumartesi',CAST('09:00' AS TIME(0)), 45),
            (N'Boks Kondisyon',      N'Sinan', N'Bulut', N'Ring',    12, N'Cumartesi',CAST('17:00' AS TIME(0)), 60),
            (N'Yoga & Esneklik',     N'Melis', N'Doğan', N'Stüdyo',  20, N'Pazar',    CAST('11:00' AS TIME(0)), 60)
        ) AS s (DersAdi, EAd, ESoyad, Salon, Kapasite, Gun, Saat, Sure)
        INNER JOIN dbo.Egitmenler e ON e.Ad = s.EAd AND e.Soyad = s.ESoyad;
    END

    
    DECLARE @UyelikSeed TABLE (Telefon NVARCHAR(20), PlanAdi NVARCHAR(60), GunOnce INT, Durum NVARCHAR(20));
    INSERT INTO @UyelikSeed (Telefon, PlanAdi, GunOnce, Durum) VALUES
        (N'05001000001', N'3 Aylık',  40, N'Aktif'),
        (N'05001000002', N'Aylık',    28, N'Aktif'),
        (N'05001000003', N'Yıllık',  120, N'Aktif'),
        (N'05001000004', N'Aylık',    25, N'Aktif'),
        (N'05001000005', N'6 Aylık', 100, N'Aktif'),
        (N'05001000006', N'3 Aylık',  80, N'Aktif'),
        (N'05001000007', N'Aylık',    33, N'Süresi Doldu'),
        (N'05001000008', N'6 Aylık',  20, N'Aktif'),
        (N'05001000009', N'Aylık',     5, N'Aktif'),
        (N'05001000010', N'3 Aylık',  60, N'Aktif'),
        (N'05001000011', N'Yıllık',  200, N'Aktif'),
        (N'05001000012', N'Aylık',     0, N'Aktif'),
        (N'05001000013', N'3 Aylık', 150, N'Süresi Doldu'),
        (N'05001000014', N'6 Aylık',  10, N'Beklemede');

    INSERT INTO dbo.Uyelikler (UyeID, PlanID, BaslangicTarihi, BitisTarihi, Durum)
    SELECT  m.UyeID,
            p.PlanID,
            DATEADD(DAY, -s.GunOnce, CAST(GETDATE() AS DATE)),
            DATEADD(MONTH, p.SureAy, DATEADD(DAY, -s.GunOnce, CAST(GETDATE() AS DATE))),
            s.Durum
    FROM @UyelikSeed s
    INNER JOIN dbo.Uyeler m ON m.Telefon = s.Telefon
    INNER JOIN dbo.UyelikPlanlari p ON p.PlanAdi = s.PlanAdi;

    
    DECLARE @OdemeSeed TABLE (Telefon NVARCHAR(20), PlanAdi NVARCHAR(60), GunOnce INT,
                              Tutar DECIMAL(10,2), Yontem NVARCHAR(20), Aciklama NVARCHAR(250));
    INSERT INTO @OdemeSeed (Telefon, PlanAdi, GunOnce, Tutar, Yontem, Aciklama) VALUES
        (N'05001000001', N'3 Aylık',  40, 3200.00, N'Kredi Kartı', N'3 aylık üyelik başlangıç ödemesi'),
        (N'05001000002', N'Aylık',    28, 1200.00, N'Nakit',       N'Aylık üyelik ödemesi'),
        (N'05001000003', N'Yıllık',  120, 9900.00, N'Havale',      N'Yıllık üyelik ödemesi'),
        (N'05001000004', N'Aylık',    25, 1200.00, N'Online',      N'Aylık üyelik ödemesi'),
        (N'05001000005', N'6 Aylık', 100, 5800.00, N'Kredi Kartı', N'6 aylık üyelik ödemesi'),
        (N'05001000006', N'3 Aylık',  80, 3200.00, N'Nakit',       N'3 aylık üyelik ödemesi'),
        (N'05001000007', N'Aylık',    33, 1200.00, N'Online',      N'Aylık üyelik ödemesi'),
        (N'05001000008', N'6 Aylık',  20, 5800.00, N'Kredi Kartı', N'6 aylık üyelik ödemesi'),
        (N'05001000009', N'Aylık',     5, 1200.00, N'Online',      N'Aylık üyelik ödemesi'),
        (N'05001000010', N'3 Aylık',  60, 3200.00, N'Havale',      N'3 aylık üyelik ödemesi'),
        (N'05001000011', N'Yıllık',  200, 9900.00, N'Havale',      N'Yıllık üyelik ödemesi'),
        (N'05001000012', N'Aylık',     0, 1200.00, N'Kredi Kartı', N'Aylık üyelik ödemesi'),
        (N'05001000013', N'3 Aylık', 150, 3200.00, N'Nakit',       N'3 aylık üyelik ödemesi'),
        (N'05001000001', N'3 Aylık',  15,  750.00, N'Kredi Kartı', N'Kişisel antrenman - 3 seans'),
        (N'05001000008', N'6 Aylık',   7,  900.00, N'Nakit',       N'Kişisel antrenman - 4 seans'),
        (N'05001000003', N'Yıllık',    2,  500.00, N'Online',      N'Ek ders paketi'),
        (N'05001000009', N'Aylık',     1,  350.00, N'Kredi Kartı', N'Ek hizmet paketi'),
        (N'05001000006', N'3 Aylık',  12,  600.00, N'Havale',      N'Beslenme danışmanlığı'),
        (N'05001000010', N'3 Aylık',  30,  750.00, N'Kredi Kartı', N'Kişisel antrenman - 3 seans');

    INSERT INTO dbo.Odemeler (UyelikID, Tutar, OdemeTarihi, OdemeYontemi, Aciklama)
    SELECT  u.UyelikID,
            s.Tutar,
            DATEADD(DAY, -s.GunOnce, SYSDATETIME()),
            s.Yontem,
            s.Aciklama
    FROM @OdemeSeed s
    INNER JOIN dbo.Uyeler m ON m.Telefon = s.Telefon
    INNER JOIN dbo.UyelikPlanlari p ON p.PlanAdi = s.PlanAdi
    INNER JOIN dbo.Uyelikler u ON u.UyeID = m.UyeID AND u.PlanID = p.PlanID;

    
    DECLARE @KayitSeed TABLE (Telefon NVARCHAR(20), DersAdi NVARCHAR(80), Gun NVARCHAR(15), GunOnce INT);
    INSERT INTO @KayitSeed (Telefon, DersAdi, Gun, GunOnce) VALUES
        (N'05001000001', N'Full Body Antrenman', N'Pazartesi', 30),
        (N'05001000001', N'Yoga & Esneklik',     N'Salı',      25),
        (N'05001000002', N'Fonksiyonel Fit',     N'Çarşamba',  20),
        (N'05001000002', N'Kardiyo Blok',        N'Cumartesi', 18),
        (N'05001000003', N'Yoga & Esneklik',     N'Salı',      60),
        (N'05001000003', N'Pilates',             N'Perşembe',  55),
        (N'05001000004', N'CrossFit',            N'Cuma',      22),
        (N'05001000004', N'Full Body Antrenman', N'Pazartesi', 15),
        (N'05001000005', N'Pilates',             N'Perşembe',  70),
        (N'05001000005', N'Yoga & Esneklik',     N'Pazar',     65),
        (N'05001000006', N'Boks Kondisyon',      N'Cumartesi', 45),
        (N'05001000006', N'Kardiyo Blok',        N'Cumartesi', 40),
        (N'05001000007', N'Yoga & Esneklik',     N'Salı',      30),
        (N'05001000008', N'CrossFit',            N'Cuma',      15),
        (N'05001000008', N'Full Body Antrenman', N'Pazartesi', 12),
        (N'05001000008', N'Fonksiyonel Fit',     N'Çarşamba',  10),
        (N'05001000009', N'Kardiyo Blok',        N'Cumartesi',  4),
        (N'05001000010', N'Pilates',             N'Perşembe',  35),
        (N'05001000010', N'Boks Kondisyon',      N'Cumartesi', 28),
        (N'05001000011', N'CrossFit',            N'Cuma',     120),
        (N'05001000012', N'Yoga & Esneklik',     N'Pazar',      0),
        (N'05001000013', N'Boks Kondisyon',      N'Cumartesi', 90),
        (N'05001000014', N'Pilates',             N'Perşembe',   8);

    INSERT INTO dbo.DersKayitlari (UyeID, DersID, KayitTarihi)
    SELECT  m.UyeID,
            d.DersID,
            DATEADD(DAY, -s.GunOnce, SYSDATETIME())
    FROM @KayitSeed s
    INNER JOIN dbo.Uyeler m ON m.Telefon = s.Telefon
    INNER JOIN dbo.Dersler d ON d.DersAdi = s.DersAdi AND d.Gun = s.Gun;

    
    IF NOT EXISTS (SELECT 1 FROM dbo.Supplementler)
    BEGIN
        INSERT INTO dbo.Supplementler (Ad, Marka, Kategori, Miktar, Fiyat, Stok, Aktif) VALUES
            (N'Whey Protein 2280 g',      N'Hardline',     N'Protein',     2280, 1899.00, 24, 1),
            (N'Whey Protein 900 g',       N'Bigjoy',       N'Protein',      900,  799.00, 35, 1),
            (N'Whey Isolate 1600 g',      N'Proteinocean', N'Protein',     1600, 1499.00, 12, 1),
            (N'Kreatin Monohidrat 300 g', N'Proteinocean', N'Kreatin',      300,  349.00, 40, 1),
            (N'BCAA 2:1:1 500 g',         N'SSN',          N'Amino Asit',   500,  549.00, 18, 1),
            (N'Pre-Workout 510 g',        N'HIQ',          N'Pre-Workout',  510,  699.00, 15, 1),
            (N'L-Carnitine 1000 ml',      N'Olimp',        N'Yağ Yakıcı',  1000,  459.00, 22, 1),
            (N'Multivitamin 120 Tablet',  N'Hardline',     N'Vitamin',      120,  289.00, 30, 1),
            (N'Protein Bar 12''li',       N'Bigjoy',       N'Enerji Barı',  720,  420.00, 26, 1),
            (N'Omega 3 200 Kapsül',       N'Nutrend',      N'Vitamin',      200,  379.00,  0, 1);

        
        DECLARE @SatisSeed TABLE (Telefon NVARCHAR(20), Urun NVARCHAR(80), Marka NVARCHAR(50), Adet INT, GunOnce INT);
        INSERT INTO @SatisSeed (Telefon, Urun, Marka, Adet, GunOnce) VALUES
            (N'05001000001', N'Whey Protein 2280 g',      N'Hardline',     1,  9),
            (N'05001000002', N'Kreatin Monohidrat 300 g', N'Proteinocean', 2, 12),
            (N'05001000002', N'Protein Bar 12''li',       N'Bigjoy',       1, 12),
            (N'05001000003', N'Whey Protein 900 g',       N'Bigjoy',       1, 20),
            (N'05001000004', N'Pre-Workout 510 g',        N'HIQ',          1,  6),
            (N'05001000004', N'BCAA 2:1:1 500 g',         N'SSN',          1,  6),
            (N'05001000005', N'L-Carnitine 1000 ml',      N'Olimp',        2, 15),
            (N'05001000006', N'Whey Isolate 1600 g',      N'Proteinocean', 1, 25),
            (N'05001000007', N'Multivitamin 120 Tablet',  N'Hardline',     1,  5),
            (N'05001000008', N'Whey Protein 2280 g',      N'Hardline',     2,  3),
            (N'05001000009', N'Kreatin Monohidrat 300 g', N'Proteinocean', 1,  2),
            (N'05001000010', N'Protein Bar 12''li',       N'Bigjoy',       3,  8),
            (N'05001000011', N'Whey Protein 900 g',       N'Bigjoy',       2, 14),
            (N'05001000012', N'BCAA 2:1:1 500 g',         N'SSN',          1,  1);

        
        INSERT INTO dbo.SupplementSatislari (SupplementID, UyeID, Adet, BirimFiyat, ToplamTutar, SatisTarihi)
        SELECT  s.SupplementID,
                m.UyeID,
                x.Adet,
                s.Fiyat,
                s.Fiyat * x.Adet,
                DATEADD(DAY, -x.GunOnce, SYSDATETIME())
        FROM @SatisSeed x
        INNER JOIN dbo.Uyeler m ON m.Telefon = x.Telefon
        INNER JOIN dbo.Supplementler s ON s.Ad = x.Urun AND s.Marka = x.Marka;
    END
END
GO

PRINT N'Demo verileri hazır.';
GO

