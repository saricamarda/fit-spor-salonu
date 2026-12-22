# FIT — Spor Salonu Yönetim Sistemi

Veritabanı Yönetim Sistemleri dersi için hazırladığım spor salonu yönetim sistemi. Proje bilerek en sade hâlde tutulmuştur: **tek C# dosyası** (`Program.cs`) ve **tek SQL dosyası** (`FitDB.sql`). Çalıştırılabilir hâli de depoda hazır duruyor: **`FIT.exe`**.

---

## Depodaki Dosyalar

| Dosya | Ne işe yarar |
|---|---|
| **`FIT.exe`** | Hazır çalıştırılabilir uygulama (Windows 64 bit, tek dosya, **.NET kurulumu gerektirmez**, ~54 MB) |
| **`FitDB.sql`** | Veritabanının tamamı: 10 tablo, kısıtlar, index'ler, view'lar, 65 hazır komut, 6 trigger, örnek veriler |
| **`Program.cs`** | Uygulamanın tamamı: 13 numaralı bölümde giriş noktası, ayarlar, veritabanı erişimi, tema, kontroller, 12 sayfa ve ana pencere |
| `Fit.csproj` | Derleme dosyası (`FitDB.sql` exe'nin içine gömülür) |
| `appsettings.json` | Sunucu/veritabanı bağlantı ayarı (varsayılan: `localhost` / `FitDB`) |
| `.gitignore` | Derleme çıktıları (`bin/`, `obj/`) depoya girmez |

Başka dosya yoktur; ekran görüntüleri, test scriptleri, tanıtım sayfası gibi yardımcılar bu sade depoya konmamıştır.

---

## Hızlı Başlangıç

**1) `FIT.exe`'ye çift tıkla.**

- Veritabanı (`FitDB`) kuruluysa doğrudan **Genel Bakış** ekranı açılır.
- Veritabanı yoksa ekranda *"Veritabanına bağlanılamadı"* paneli çıkar; buradaki **`Veritabanını Kur`** düğmesine bas. Uygulama, kendi içine gömülü olan `FitDB.sql` dosyasını sırayla çalıştırır; `FitDB`'yi ve örnek verileri kendisi kurar. Kurulum bitince sayfalar yenilenir.

İkinci yol (SSMS veya komut satırı):

```powershell
sqlcmd -S localhost -E -C -b -f 65001 -i FitDB.sql
```

**Önemli:** `FIT.exe` her bilgisayarda çalışır ama veritabanı için o bilgisayarda **SQL Server** (SQL Server 2025/2022/2019 veya ücretsiz **SQL Server Express** ya da **LocalDB**) kurulu ve çalışır olmalıdır. Uygulama açılışta `localhost`'a ulaşamazsa `.\SQLEXPRESS` ve `(localdb)\MSSQLLocalDB` sunucularını kendisi dener; birini bulursa `appsettings.json`'a yazar ve oraya bağlanır.

Hiçbiri yoksa elle düzelt: uygulamadaki **Bağlantı Ayarları** penceresinden sunucu adını değiştir ya da `appsettings.json` içindeki `ConnectionString` satırını düzenle. O bilgisayarda hiç SQL Server kurulu değilse önce SQL Server Express'i kur (ücretsiz, Microsoft'tan indirilebilir), servisi başlat, sonra `FIT.exe`'yi açıp **Veritabanını Kur**'a bas. Aynı pencerede **Veritabanını Kur** düğmesi de vardır.

Windows "bilinmeyen yayıncı" uyarısı verirse **Ek bilgi → Yine de çalıştır** demek yeterli (exe imzasızdır).

---

## Uygulamanın Ekranları

Sol menüde 12 sayfa vardır:

| Sayfa | İşi |
|---|---|
| Genel Bakış | 5 istatistik kartı (üye, aktif üyelik, bu ay gelir, yaklaşan bitiş, mağaza geliri), 6 aylık gelir grafiği, süresi yaklaşan üyelikler, son ödemeler |
| Üyeler | Üye kayıtları: arama, ekleme, güncelleme, silme |
| Üyelik Planları | Plan adı, süresi, ücreti |
| Eğitmenler | Eğitmen kadrosu, uzmanlık, maaş |
| Dersler | Haftalık program, kontenjan, kayıtlı öğrenci sayısı |
| Üyelikler | Üye–plan eşleşmesi, tarih aralığı, durum (Aktif / Beklemede / İptal / Süresi Doldu) |
| Ödemeler | Tahsilatlar (Nakit, Kredi Kartı, Havale, Online) |
| Ders Kayıtları | Öğrencilerin derslere kaydı (kapasite kontrollü) |
| **Mağaza** | Supplement vitrini: ürün kartları, kategori filtresi, arama, hızlı satış paneli, son satışlar, aylık mağaza özeti |
| Mağaza Ürünleri | Ürün ekleme/güncelleme/silme (ad, marka, kategori, miktar, fiyat, stok, aktiflik) |
| Mağaza Satışları | Satış kayıtları; satış eklenince/silinince stok otomatik güncellenir |
| Raporlar | 9 rapor: en çok ödeyen üyeler, aylık gelir, eğitmen ders yükü, popüler dersler, süresi yaklaşanlar, en pahalı plan, üye detayı, mağaza satış özeti, en çok satan supplementler + denetim kayıtları |

Sayfalardaki işlemlerin hepsi veritabanındaki **hazır komutlarla (stored procedure)** yapılır; uygulama içinde serbest SQL yoktur. Hatalı işlemlerde kullanıcıya Türkçe uyarı gösterilir.

---

## `FitDB.sql` — Veritabanının Tamamı

Tek dosyada yedi adım sırayla durur:

1. **Veritabanı oluşturma** — `FitDB`, `Turkish_CI_AS`, `RECOVERY SIMPLE`
2. **Tablolar ve kısıtlar** — 10 tablo, 10 birincil anahtar, 8 yabancı anahtar (5 cascade), 4 UNIQUE, 18 CHECK
3. **Index'ler** — 12 nonclustered index
4. **View'lar** — 9 rapor görünümü
5. **Stored procedure'ler** — 65 hazır komut
6. **Trigger'lar** — 6 otomatik işlem
7. **Örnek veriler** — 167 kayıt (57'si denetim kaydı)

Dosya güvenli tekrar çalıştırılabilir: `IF NOT EXISTS` / `CREATE OR ALTER` kullanır, var olan `FitDB`'yi silmez. Tertemiz kurulum için önce veritabanını silmek gerekir (dosyanın başındaki notta komutu var).

### Tablolar ve Örnek Veri Sayıları

| Tablo | Kayıt | İçerik |
|---|---|---|
| Uyeler | 14 | Ad, soyad, telefon (tekrar edemez), e-posta, doğum tarihi, cinsiyet, aktiflik |
| UyelikPlanlari | 4 | Aylık 1.200 TL, 3 Aylık 3.200 TL, 6 Aylık 5.800 TL, Yıllık 9.900 TL |
| Egitmenler | 4 | Uzmanlık, telefon, maaş, işe giriş tarihi, aktiflik |
| Dersler | 8 | Ad, eğitmen, gün, saat, süre, kontenjan, salon, aktiflik |
| Uyelikler | 14 | Üye, plan, başlangıç/bitiş tarihi, durum |
| Odemeler | 19 | Üyelik, tutar, tarih, yöntem, açıklama |
| DersKayitlari | 23 | Üye, ders, kayıt tarihi |
| Supplementler | 10 | Ad, marka, kategori, miktar, fiyat, stok, aktiflik |
| SupplementSatislari | 14 | Üye, ürün, adet, birim fiyat, toplam, satış tarihi |
| DenetimKaydi | 57 | Otomatik işlem geçmişi (hangi tablo, işlem, açıklama, kullanıcı, tarih) |

**Önemli tasarım notu:** `DenetimKaydi` bilerek hiçbir tabloya bağlanmamıştır; silinen kayıtların numarası ve açıklaması geçmişte kaybolmadan kalır.

### Bağlantılar (8 yabancı anahtar)

- `Uyelikler` → `Uyeler` (CASCADE), → `UyelikPlanlari` (engel: plan silinemez)
- `Odemeler` → `Uyelikler` (CASCADE)
- `Dersler` → `Egitmenler` (engel)
- `DersKayitlari` → `Uyeler` (CASCADE), → `Dersler` (CASCADE)
- `SupplementSatislari` → `Uyeler` (CASCADE), → `Supplementler` (engel; satılmış ürün silinmek istenirse pasife alınır)

### Kurallar (18 CHECK + 4 UNIQUE)

- Cinsiyet yalnızca Kadın / Erkek / Belirtilmedi
- Plan süresi 1–36 ay, plan fiyatı ve eğitmen maaşı sıfırdan büyük
- Ders kontenjanı 1–100, süre 15–180 dakika, gün Pazartesi–Pazar
- Üyelik bitiş tarihi başlangıçtan önce olamaz; durum yalnızca 4 değerden biri
- Ödeme tutarı sıfırdan büyük; yöntem yalnızca 4 değerden biri
- Supplement kategorisi 7 değerden biri; miktar ≥ 1, stok ≥ 0, fiyat > 0
- Mağaza satışında adet 1–100, birim fiyat > 0, toplam = birim fiyat × adet
- Tekrar engelleri: aynı telefon, aynı plan adı, aynı üye + ders, aynı ürün adı + marka

### Trigger'lar (6 otomatik işlem)

| Trigger | Tip | Görevi |
|---|---|---|
| `trg_Uyeler_Denetim` | AFTER | Üye ekleme/güncelleme/silme işlemlerini denetim kaydına yazar |
| `trg_Odemeler_Islem` | AFTER | Ödemeyi loglar; ilgili üyelik "Beklemede" ise ve süresi geçmediyse "Aktif" yapar |
| `trg_Dersler_Sil` | INSTEAD OF DELETE | Kayıtlı öğrencisi olan dersi silmez, `Aktif = 0` yapar; yoksa gerçekten siler |
| `trg_SupplementSatis_Stok` | AFTER | Satışta stoğu düşürür, silinince/azalınca geri ekler; stok eksiye düşerse işlemi `THROW` ile geri alır |
| `trg_Supplementler_Sil` | INSTEAD OF DELETE | Satışı olan ürünü silmez, `Aktif = 0` yapar; yoksa gerçekten siler |
| `trg_Supplementler_Denetim` | AFTER | Ürün ekleme/silme ve alan değişimini loglar; yalnızca stok değişimini atlar |

### 65 Stored Procedure

- 36 temel kayıt komutu (9 tablo × Ekle / Listele / Güncelle / Sil)
- 9 tek kayıt getirme (Getir)
- 6 combo/seçim listesi (Uye, Plan, Egitmen, Ders, Uyelik, Supplement)
- 1 denetim listesi (`sp_Denetim_Listele`)
- 3 genel bakış (`sp_Istatistik_Ozet`, `sp_SonOdemeler`, `sp_Saglik_Kontrol`)
- 1 mağaza özeti (`sp_Magaza_Ozet`)
- 9 rapor komutu (`sp_Rapor_*`)

### 9 Rapor View'ı

`vw_UyeDetay`, `vw_AylikGelir`, `vw_EnCokOdeyenUyeler`, `vw_EnPahaliPlan`, `vw_PopulerDersler`, `vw_SuresiYaklasanUyelikler`, `vw_EgitmenDersYuku`, `vw_MagazaSatisOzet`, `vw_EnCokSatanSupplementler`.

---

## Mağaza Modülü (supplement satışı)

- **Veri:** `Supplementler` (ad, marka, kategori, miktar, fiyat, stok, aktif) ve `SupplementSatislari` (ürün, üye, adet, birim fiyat, toplam, tarih)
- **Vitrin:** ürün kartları kategori rengiyle görünür; stok 5 ve altındaysa "Kritik", 0 ise "Tükendi" yazar
- **Hızlı satış:** karttan ürün seçilir, üye ve adet (1–100) belirlenir; `sp_SupplementSatis_Ekle` çalışır
- **Stok:** uygulama stoğu elle değiştirmez; `trg_SupplementSatis_Stok` satış eklenince düşürür, satış silinince veya adet azaltılınca geri ekler
- **Soft delete:** satılmış ürün silinmek istendiğinde pasife alınır, satış geçmişi ve raporlar bozulmaz
- **Üyelik değişimleri:** bir üye silinince mağaza satışları da cascade silinir; trigger silinen adetleri stoğa geri ekler
- **Raporlar:** aylık satış adedi ve geliri (`vw_MagazaSatisOzet`), ürün başına satış sayısı / satılan adet / gelir / kalan stok (`vw_EnCokSatanSupplementler`)

---

## `Program.cs` — Tek C# Dosyası

Dosya yukarıdan aşağıya şu sırayla 13 bölümden oluşur (dosyada yorum satırı yoktur; kod ve SQL sade tutulmuştur):

| # | Bölüm | İçerik |
|---|---|---|
| 1 | Giriş noktası | `Program.Main`: kültür `tr-TR`, ayarlar, `--install-db` komut satırı, `MainForm` açılışı |
| 2 | Uygulama ayarları | `AppSettings`: `appsettings.json` okuma/yazma, `FIT_CONNECTION` ortam değişkeni |
| 3 | Veritabanı erişimi | `Db`: yalnızca `CommandType.StoredProcedure`, komut adı güvenlik kontrolü, `Query` / `Exec` / `P` |
| 4 | Veritabanı kurulumu | `DbSetup`: exe'ye gömülü `FitDB.sql`'i `GO` bloklarına ayırıp sırayla çalıştırır |
| 5 | Tema | `Theme`: koyu arka plan, yeşil vurgu, fontlar |
| 6 | Ortak arayüz kontrolleri | `Ui`: kart, buton, input, label, tablo stilleri, `FriendlyError` (Türkçe hata çevirisi) |
| 7 | Özel kontroller | `DarkDatePicker`, `NavButton`, `RevenueChart`, `StatCard` |
| 8 | Kayıt sayfaları | `IRefreshable`, `CrudConfig`, `CrudConfigs` (9 sayfanın alanları/komutları), `CrudPage` (ortak ekran) |
| 9 | Genel Bakış | `DashboardPage`: 5 istatistik kartı, gelir grafiği, yaklaşan bitişler, son ödemeler |
| 10 | Mağaza vitrini | `StorePage`: ürün kartları, kategori filtresi, arama, hızlı satış, son satışlar, aylık özet |
| 11 | Raporlar | `ReportsPage`: 9 rapor + denetim kayıtları |
| 12 | Bağlantı ayarları | `SettingsDialog`: bağlantı testi (`sp_Saglik_Kontrol`), `Veritabanını Kur` |
| 13 | Ana pencere | `MainForm`: 12 menülü sol çubuk, sayfa önbelleği, `RefreshData`, F5, hata paneli (`Tekrar Dene`, `Bağlantı Ayarları`, `Veritabanını Kur`) |

### Komut satırı seçenekleri

```
FIT.exe                 Normal açılış
FIT.exe --install-db    Veritabanını kurar/günceller ve kapanır (sessiz kurulum)
```

---

## Derleme ve Yayınlama

Gereksinimler: Windows 10/11, .NET SDK 11, SQL Server (geliştirmede SQL Server 2025, `localhost`, Windows kimlik doğrulaması).

```powershell
# Geliştirme derlemesi + çalıştırma
dotnet build Fit.csproj
dotnet run --project Fit.csproj

# Tek dosya, .NET gerektirmeyen exe'yi yeniden üretme
dotnet publish Fit.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
copy publish\FIT.exe .
```

---

## Doğrulama

- Temiz `FitDB` kurulumu: 10 tablo, 8 FK, 18 CHECK, 4 UNIQUE, 12 index, 9 view, 65 SP, 6 trigger, 167 örnek kayıt (57 denetim dahil); toplam stok 202, mağaza satış toplamı ₺15.324.
- 105 SQL testi (şema sayıları, CRUD komutları, iş kuralları, hata kodları, trigger'lar, cascade, soft delete, mağaza stok/soft delete ve raporlar) tek transaction içinde çalıştırılıp geri alındı: **105/105 başarılı**.
- `FIT.exe` doğrudan test edildi: veritabanı silinmişken `--install-db` ve arayüzdeki `Veritabanını Kur` akışı `FitDB`'yi sıfırdan kurdu; normal açılışta Genel Bakış ekranı verilerle geldi.
