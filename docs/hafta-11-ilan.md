# Hafta 11: İlan (Oda/Ev) Modülü

Öğrenci oda veya ev ilanı verir, diğer öğrenciler ilanları şehir, kira aralığı ve oda tipine göre arayıp başvurur. İlan sahibi başvuruları başvuranın bölümü ve uyum yüzdesiyle birlikte görür, kabul veya ret eder. Başvuru gelince ve yanıtlanınca 9. haftadaki bildirim sistemiyle bildirim gider. Modül masaüstü, web (sunucu ve demo) ve API'de aynı iş katmanı koduyla çalışır.

## Modüller

| Katman | Dosya | Görev |
| --- | --- | --- |
| Domain | [`Varliklar.cs`](../src/UyumEslestirme.Domain/Varliklar.cs), [`Enumlar.cs`](../src/UyumEslestirme.Domain/Enumlar.cs) | `Ilan` tablosuna `OdaTipi` ve `GuncellemeTarihi`; yeni `IlanBasvurusu` varlığı; `OdaTipi`, `BasvuruDurumu` enum'ları |
| Data | [`Depolar.cs`](../src/UyumEslestirme.Data/Depolar.cs) | `IlanDeposu` (aktif ilanlar, sahibin ilanları, kapatma), `IlanBasvuruDeposu` (gelen/giden başvurular, bekleyen sayıları) |
| Data | Migration `Hafta11Ilan` | Yeni sütunlar, `IlanBasvurulari` tablosu, benzersiz indeks, `CK_Ilan_OdaTipi` kısıtı |
| Business | [`IlanServisi.cs`](../src/UyumEslestirme.Business/IlanServisi.cs) | Tüm iş kuralları: doğrulama, sahiplik, başvuru kuralları, bildirim tetikleyicileri |
| API | [`Uclar.cs`](../src/UyumEslestirme.Api/Uclar.cs) | `/api/ilanlar`, `/api/basvurular` uçları (ince katman, kural yok) |
| Web | `IlanlarSayfasi`, `IlanlarimSayfasi`, `IlanKarti` | Arama, başvuru, ilan formu, gelen başvurular |
| Masaüstü | `IlanlarSekmesi`, `IlanlarimSekmesi`, `IlanForm` | Aynı işlevler Windows Forms ile |

## Veri modeli

`Ilan` tablosu 4. haftadan beri vardı (örnek veride 5 ilan). Bu hafta yalnızca eksik alanlar eklendi, tablo yeniden oluşturulmadı:

| Değişiklik | Neden |
| --- | --- |
| `Ilan.OdaTipi` (0-3, CHECK kısıtı) | Oda tipine göre arama. Mevcut ilanlar "tek kişilik oda" (0) olarak kalır. |
| `Ilan.GuncellemeTarihi` | Düzenleme ve kapatma zamanı. |
| `IlanBasvurusu` tablosu | Başvuru, mesajı, durumu ve yanıt zamanı. İlan silinirse başvuruları da silinir (cascade). |
| Benzersiz indeks `(IlanId, BasvuranId)` | "Aynı ilana tek başvuru" kuralının veritabanı güvencesi: iki istek aynı anda gelse bile ikinci kayıt reddedilir (API 409 döner). |
| `BildirimTercihi.IlanBildirimi` | İlan bildirimlerinin telefona gidip gitmeyeceği. Mevcut satırlarda açık (`true`) başlar. |

ER diyagramı: [er-diyagrami.md](er-diyagrami.md).

## Başvuru akışı

```mermaid
stateDiagram-v2
    [*] --> Beklemede: Başvur (bildirim → ilan sahibi)
    Beklemede --> Kabul: Sahip kabul eder (bildirim → başvuran)
    Beklemede --> Red: Sahip reddeder (bildirim → başvuran)
    Beklemede --> GeriCekildi: Başvuran geri çeker
    Beklemede --> IlanKapandi: Sahip ilanı kapatır (bildirim → başvuran)
    Kabul --> [*]
    Red --> [*]
    GeriCekildi --> [*]
    IlanKapandi --> [*]
```

Başvuru silinmez, yalnızca durumu değişir. Böylece geçmiş görünür kalır ve "tek başvuru" kuralı geri çekme sonrasında da geçerli olur.

## İş kuralları

Kuralların hepsi `IlanServisi` içindedir. Arayüzdeki gizleme (örneğin kendi ilanında "Başvur" düğmesinin çıkmaması) yalnızca kolaylıktır; API'ye doğrudan istek atılsa da aynı kural çalışır.

### İlan

| Kural | Hata |
| --- | --- |
| Başlık 5-120, açıklama 20-1000, şehir 2-60 karakter (boşluklar kırpılır) | 400 |
| Aylık kira 0'dan büyük, en fazla 100.000 TL, en fazla 2 ondalık | 400 |
| Oda tipi tanımlı değerlerden biri olmalı | 400 |
| Aynı anda en fazla 5 açık ilan (kapatılanlar sayılmaz) | 400 |
| Yalnızca öğrenci ilan verebilir | 403 |
| Düzenleme ve kapatmayı yalnızca ilan sahibi yapabilir; olmayan ilan da aynı hatayı verir | 403 |
| Kapatılmış ilan düzenlenemez, tekrar kapatılamaz; kapatma geri alınamaz | 400 |
| Kapatılınca yanıt bekleyen başvurular `IlanKapandi` olur (tek işlemde) | — |

### Başvuru

| Kural | Hata |
| --- | --- |
| Kendi ilanına başvurulamaz | 400 |
| Kapalı ilana başvurulamaz | 400 |
| Aynı ilana tek başvuru: geri çekilen veya reddedilen ilana yeniden başvurulamaz | 400 (eşzamanlı istekte 409) |
| Başvurmak için profil gerekli (sahip bölümü ve uyumu görerek karar verir) | 400 |
| Mesaj isteğe bağlı, en fazla 500 karakter | 400 |
| Yanıt bekleyen en fazla 10 başvuru (spam sınırı) | 400 |
| Yalnızca ilan sahibi, yalnızca yanıt bekleyen başvuruyu kabul/ret eder | 403 / 400 |
| Yalnızca başvuran, yalnızca yanıt bekleyen başvuruyu geri çeker | 403 / 400 |

### Arama ve filtre

| Ölçüt | Davranış |
| --- | --- |
| Şehir | Büyük/küçük harfe ve I/ı/İ/i farkına duyarsız: "BİNGÖL", "BINGÖL", "bingöl" ve " Bingöl " aynı. Türkçe olmayan klavyeyle "ISTANBUL" yazan da bulur. Karşılaştırma kültürden bağımsız yazıldı (`SehirAnahtari`), çünkü tarayıcıdaki Blazor sürümünde Türkçe kültür verisi bulunmayabilir. |
| Kira aralığı | En az / en fazla, sınırlar dahil. En az > en fazla veya negatif değer 400. |
| Oda tipi | Tek kişilik oda, paylaşımlı oda, stüdyo (1+0), ev/daire. |
| Sonuç | Yalnızca açık ilanlar, yeniden eskiye, en fazla 100. Kendi ilanların "Sizin ilanınız" olarak görünür; başvurduğun ilanda başvurunun durumu yazar. |

Kira süzmesi bellekte yapılır: SQLite `decimal` değeri metin olarak sakladığı için veritabanında karşılaştırma sayısal değil metinsel olurdu ("950" > "3000"). Oda tipi ve aktiflik süzmesi veritabanında yapılır.

## Gizlilik

- İlan listesinde ilan sahibinin yalnızca adı görünür, e-postası görünmez.
- Başvuru **kabul edilince** iki taraf birbirinin e-postasını görür (eşleşmedeki kuralın aynısı). Reddedilen veya bekleyen başvuruda görünmez.
- Telefona giden bildirim metni genel tutulur ("İlanına yeni bir başvuru var."): ilan başlığı ve kişi adı harici servise gitmez.

## Bildirimler

| Olay | Kime | Tür | Uygulama içi metin |
| --- | --- | --- | --- |
| Başvuru gönderildi | İlan sahibi | `IlanBasvurusu` | "X "Başlık" ilanınıza başvurdu." |
| Başvuru kabul edildi | Başvuran | `BasvuruYaniti` | ""Başlık" ilanına başvurunuz kabul edildi…" |
| Başvuru reddedildi | Başvuran | `BasvuruYaniti` | ""Başlık" ilanına başvurunuz kabul edilmedi." |
| İlan kapatıldı (başvuru bekliyordu) | Başvuran | `BasvuruYaniti` | "Başvurduğunuz "Başlık" ilanı kapatıldı." |
| Başvuru geri çekildi | — | — | Bildirim yok (sahip listede görür) |

Mevcut `BildirimServisi.Olustur` kullanıldı: uygulama içi bildirim her zaman yazılır, telefona gönderim kullanıcının "İlan başvurusu ve başvuru yanıtında bildir" tercihi açıksa kuyruğa eklenir. Eşleşme isteğindeki retten farklı olarak başvuru reddi bildirilir: ilan bir ev arama süreci, başvuranın beklemeyip başka ilana yönelebilmesi gerekir.

## API uçları

Hepsi giriş gerektirir (token yoksa 401). Kullanıcı kimliği istek gövdesinden değil token'dan alınır.

| Yöntem | Adres | Açıklama |
| --- | --- | --- |
| GET | `/api/ilanlar?sehir=&enAzKira=&enFazlaKira=&odaTipi=` | Arama. Ondalık nokta ile; `odaTipi` sayı (0-3) veya ad. |
| GET | `/api/ilanlar/sehirler` | Açık ilanlardaki şehirler (arama kutusu için) |
| GET | `/api/ilanlar/benim` | Kendi ilanlarım (kapalılar dahil, bekleyen başvuru sayısıyla) |
| GET | `/api/ilanlar/{id}` | Tek ilan (kapalıysa yalnızca sahibi ve başvuranlar) |
| POST | `/api/ilanlar` | Yeni ilan → 201, `{ "id": … }` |
| PUT | `/api/ilanlar/{id}` | Düzenle (yalnızca sahibi) |
| POST | `/api/ilanlar/{id}/kapat` | Kapat (yalnızca sahibi) |
| GET | `/api/ilanlar/{id}/basvurular` | İlana gelen başvurular (yalnızca sahibi) |
| POST | `/api/ilanlar/{id}/basvurular` | Başvur, gövde `{ "mesaj": "…" }` |
| GET | `/api/basvurular` | `{ gelenler, gidenler }` |
| POST | `/api/basvurular/{id}/kabul`, `/red` | Yanıtla (yalnızca ilan sahibi) |
| DELETE | `/api/basvurular/{id}` | Geri çek (yalnızca başvuran) |

Örnek istekler: [`UyumEslestirme.Api.http`](../src/UyumEslestirme.Api/UyumEslestirme.Api.http).

## Ekranlar

| Ekran | Web | Masaüstü |
| --- | --- | --- |
| **İlanlar** | Filtre çubuğu (şehir, en az/en fazla kira, oda tipi), ilan kartları, satır içi başvuru formu, altta "Başvurularım" | Aynı filtreler, "Başvur" mesaj penceresi açar, altta "Başvurularım" |
| **İlanlarım** | Üstte yeni ilan / düzenleme formu; her ilanın altında gelen başvurular (bölüm, uyum %, mesaj, Kabul/Reddet); kapatmada iki adımlı onay | "+ Yeni ilan" ve "Düzenle" pencere açar; gelen başvurular ayrı bölümde; kapatma ve ret onay sorar |
| **Bildirimler** (web) | Yeni ikonlar ve "İlan başvurusu ve başvuru yanıtında bildir" seçeneği | — |

Menüde iki sayfa yalnızca öğrencilere görünür; yönetici için asıl engel iş katmanındaki rol kontrolüdür.

## Diğer modüllerle entegrasyon

- **Profil (Hafta 6):** Başvuru için profil zorunlu; başvuran bölümü ilan sahibine gösterilir.
- **Uyum skoru (Hafta 7):** İlan sahibi her başvuranla uyum yüzdesini görür (`UyumServisi.Skor`, önbellekli). Anketi eksik olan için "uyum hesaplanamadı" yazar.
- **Bildirim (Hafta 9):** Yeni iki bildirim türü, yeni bir tercih; kuyruk ve ntfy gönderimi değişmedi.
- **Web demosu:** Aynı servis bellek içi veritabanında çalışır; uçtan uca test her iki sağlayıcıda koşar.

## Testler

| Dosya | Ne sınar |
| --- | --- |
| `IlanTestleri.cs` (47 test) | Oluşturma ve 10 geçersiz girdi, 5 açık ilan sınırı, yönetici/girişsiz engeli, sahiplik (düzenle/kapat/başvuruları gör), kapalı ilan kuralları, kapatınca başvuruların sonuçlanması, şehir (Türkçe harf), kira aralığı, oda tipi ve birleşik filtre, geçersiz arama, kendi ilanına/kapalı ilana/ikinci kez başvuru, profil ve mesaj sınırı, bekleyen başvuru sınırı, yalnızca sahibin yanıtlaması, yalnızca başvuranın geri çekmesi, e-postanın yalnızca kabulde görünmesi, bildirim tetikleyicileri ve tercih, benzersiz indeks, cascade silme |
| `UctanUcaTestleri.cs` | İlan ver → ara → iki başvuru → kabul → kapat; SQLite ve bellek içi veritabanında |
| `Hafta11ApiTestleri.cs` (6 test) | HTTP akışı, 201/400/401/403 durum kodları, sorgu parametreleri (ondalık, enum adı/sayısı), eski istemcinin tercih isteği |

## Sözlü sınav hazırlığı

**1. Sahiplik kontrolünü nerede ve nasıl yaptın?**
`IlanServisi` içinde. Düzenle, kapat ve başvuruları görme işlemleri `SahibiOlunanIlan` metodundan geçer: ilanın `SahipId` değeri oturumdaki kullanıcıyla aynı değilse `YetkisizErisimHatasi` fırlatılır (API'de 403). Kullanıcı kimliği istekten değil, sunucuda token'dan açılan oturumdan gelir; istemci başka birinin kimliğini gönderemez.

**2. "Aynı ilana tek başvuru" kuralını nasıl garanti ettin?**
İki katmanda. İş katmanı başvurudan önce kayıt var mı diye bakar ve anlaşılır bir mesaj verir. Veritabanında `(IlanId, BasvuranId)` benzersiz indeksi vardır; iki istek aynı anda gelip ilk kontrolü birlikte geçse bile ikinci kayıt reddedilir ve API 409 döner.

**3. Geri çekilen başvuruyu neden silmedin?**
Silseydim kullanıcı başvur–geri çek–başvur döngüsüyle ilan sahibine sınırsız bildirim gönderebilirdi ve tek başvuru kuralı anlamını yitirirdi. Kayıt `GeriCekildi` durumuyla kalır; ilan sahibinin listesinde görünmez.

**4. İlan kapatılınca bekleyen başvurulara ne oluyor?**
Aynı `SaveChanges` içinde ilan `Aktif = false`, bekleyen başvurular `IlanKapandi` olur; yarıda kalırsa hiçbiri değişmez. Sonra her başvurana bildirim gider. Kabul edilmiş başvurular değişmez.

**5. Şehir aramasında neden kendi karşılaştırma fonksiyonunu yazdın?**
`ToLower()` kültüre bağlıdır: Türkçe kültürde "I" → "ı", diğerlerinde "I" → "i" olur; tarayıcıdaki sürümde Türkçe kültür olmayabilir. Ayrıca kullanıcı Türkçe olmayan klavyeyle "ISTANBUL" yazabilir. `SehirAnahtari` I, ı, İ ve i harflerini aynı harf sayar, gerisini kültürden bağımsız küçültür; böylece her ortamda "BİNGÖL" = "BINGÖL" = "bingöl" olur. Yalnızca bu harfle ayrılan iki il adı olmadığı için yanlış eşleşme oluşmaz. İlk denemede I → ı yapan sıkı kural, testte büyük harfe çevrilmiş "ŞEHIR" aramasını kaçırınca bu karara varıldı.

## Demo (yaklaşık 3 dakika)

1. İki tarayıcı penceresinde (biri gizli) A ve B hesaplarıyla gir; ikisinin de profili ve anketi dolu olsun.
2. A: **İlanlarım** → başlık, şehir, kira, oda tipi, açıklama → **İlanı yayınla**. Kısa başlık veya 0 kira ile kaydetmeyi deneyip hata mesajını göster.
3. B: **İlanlar** → şehri ve kira aralığını seç → **Ara** → ilanda **Başvur**, kısa mesaj yaz → gönder. Aynı ilana tekrar başvurulamadığını göster ("Başvurunuz: Yanıt bekleniyor").
4. A: **Bildirimler**'de başvuru bildirimi; **İlanlarım**'da başvuranın bölümü, uyum yüzdesi ve mesajı → **Kabul et**. E-posta görünür.
5. B: **Bildirimler**'de "kabul edildi"; **Başvurularım**'da A'nın e-postası.
6. A: **İlanı kapat** → B'nin aramasında ilan artık görünmez.

## Canlıya alma

1. `v0.3.0`, MonsterASP.NET panelinden `main` dalı derlenerek yayınlandı.
2. Site açılmadı: **HTTP 500.37** (uygulama zamanında başlayamadı).
3. Barındırmadaki stdout günlüğünde EF Core'un `__EFMigrationsLock` tablosuna sürekli `INSERT OR IGNORE` denediği görüldü. Önceki süreç migration sırasında kesildiği için kilit satırı kalmıştı; `Migrate()` kilidi alamayıp bekliyordu.
4. Düzeltme ([`MigrationKilidi.cs`](../src/UyumEslestirme.Data/MigrationKilidi.cs), commit `5abe195`, sürüm `v0.3.1`): `VeritabaniHazirlayici` açılışta, `Migrate()` çağrısından hemen önce bu tablodaki eski kilit satırını siler. SQLite'ı tek sunucu süreci kullandığı için o anda kilidi tutan başka bir süreç olamaz, bu yüzden silmek güvenlidir. `MigrationKilidiTestleri` kalan kilitle `Migrate()`'in takıldığını ve temizlikten sonra tamamlandığını sınar.
5. Testler GitHub Actions'ta geçti (211/211), düzeltme `v0.3.1` olarak yeniden yayınlandı.

**Sonuç:** https://uyumeslestirme.runasp.net/api/saglik adresi `"surum": "v0.3.1"` döndürüyor.

## Bilinen sınırlar

- İlana fotoğraf eklenemiyor; yalnızca metin.
- Kapatılan ilan yeniden açılamıyor; yeni ilan verilmesi gerekiyor.
- Canlı sürümdeki örnek (sentetik) ilanların sahipleri giriş yapamadığı için bu ilanlara yapılan başvurular yanıtlanmaz. Geliştirme ortamında demo hesaplarla (`Demo1234`) yanıtlanabilir.
- Masaüstünde Bildirimler ekranı yok; ilan bildirimleri veritabanına yazılır, web arayüzünde görünür.
