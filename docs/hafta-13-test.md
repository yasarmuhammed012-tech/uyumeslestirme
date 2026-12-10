# Hafta 13: Test ve Hata Ayıklama

Bu hafta yeni özellik eklenmedi. Kritik akışlardaki test boşlukları kapatıldı, kod kapsamı ölçüldü ve projede yaşanan hatalar tek listede toplandı. Yeni testler iki gerçek eşzamanlılık hatası buldu; ikisi de düzeltildi ve her biri için regresyon testi var. Sürüm `0.4.1` oldu.

## Test sonuç özeti

GitHub Actions, `hafta-13` dalı ([çalıştırma 48619400985](https://github.com/yasarmuhammed012-tech/uyumeslestirme/actions/runs/48619400985)):

| Proje | Toplam | Geçen | Kalan | Süre |
| --- | --- | --- | --- | --- |
| `UyumEslestirme.Tests` (birim, servis + SQLite, uçtan uca) | 252 | 252 | 0 | 17 sn |
| `UyumEslestirme.Api.Tests` (HTTP) | 57 | 57 | 0 | 18 sn |
| **Toplam** | **309** | **309** | **0** | **35 sn** |

- **Bu hafta eklenen:** 47 test (37 servis düzeyinde, 10 API). Önceki toplam 262'ydi.
- **Kod kapsamı (satır):** İş katmanı %95,7, veri katmanı %97,1, API %89,4. Ayrıntı aşağıda.
- **Sonuç dosyaları:** Her çalıştırmada test sonuçları (`.trx`) ve HTML kapsam raporu `kapsam-raporu` artefaktı olarak indirilebilir; kapsam özeti çalıştırmanın "Summary" sayfasında da görünür.

Testler bu bilgisayarda çalıştırılamadı: Windows Akıllı Uygulama Denetimi, derlenen test ve SQLite kütüphanelerini engelliyor. Bu yüzden testler her zaman GitHub Actions'ta (Linux) çalıştırıldı: önce ayrı dalda, geçince aynı commit `main`'e gönderildi.

## Test piramidi ve projedeki karşılığı

```mermaid
flowchart TB
    A["API testleri: 49<br/>HTTP, kimlik doğrulama, JSON, durum kodları<br/>(WebApplicationFactory + dosya SQLite)"]
    U["Uçtan uca: 8<br/>Servisler sınıfı, kayıttan eşleşmeye tam akış<br/>(SQLite ve bellek içi veritabanı)"]
    S["Servis + SQLite entegrasyon: 195<br/>iş kuralları gerçek veritabanıyla<br/>(bellekte SQLite, her test kendi veritabanı)"]
    B["Birim: 57<br/>veritabanı yok: hesap, doğrulayıcı, sahte HTTP"]
    A --- U --- S --- B
```

| Katman | Sayı | Sınıflar (sınıf bazında) | Ne sınar |
| --- | --- | --- | --- |
| Birim | 57 | `IstatistikHesapTestleri`, `OneriDogrulayiciTestleri`, `NtfyKanaliTestleri` | Saf hesaplar (oran, dağılım, hafta, eksen ölçeği), yapay zekâ çıktısı doğrulama, ntfy istemcisinin yeniden deneme ve hata yönetimi |
| Servis + SQLite | 195 | `IlanTestleri`, `AnketVeProfilTestleri`, `KimlikTestleri`, `EslesmeTestleri`, `BildirimVeMesajTestleri`, `OneriTestleri`, `AdayTestleri`, `IstatistikTestleri`, `VeriKatmaniTestleri`, `MigrationKilidiTestleri` ve bu haftanın `*SinirTestleri` sınıfları | İş kuralları, yetki, sahiplik, veritabanı kısıtları (benzersiz indeks, cascade, CHECK) |
| Uçtan uca | 8 | `UctanUcaTestleri` | Birden çok modül birlikte; her senaryo masaüstünün SQLite'ında ve web demosunun bellek içi veritabanında |
| API | 49 | `ApiTestleri`, `Hafta9Ve10ApiTestleri`, `Hafta11ApiTestleri`, `Hafta12ApiTestleri`, `Hafta13ApiTestleri`, `SqliteEsZamanlilikTestleri`, `KalicilikTestleri` | Uçların davranışı: 400/401/403/404/409, token, JSON, CSV, sunucunun yeniden başlaması, eşzamanlı istekler |

Not: Sınıflandırma sınıf bazındadır. Örneğin `IlanTestleri` içinde veritabanı kullanmayan birkaç saf hesap testi de vardır (`SehirAnahtari`, `KiraMetni`).

**Piramidin ortası neden kalın?** Bu projenin asıl riski iş kurallarında (sahiplik, tek başvuru, gizlilik). Bu kuralların bir kısmı veritabanı kısıtlarına dayanır ve ancak gerçek veritabanıyla sınanabilir. Bellekte SQLite kullanıldığı için bu testler yine hızlıdır: 252 test 17 saniyede çalışır.

### Birim testi ve entegrasyon testi farkı

| | Birim testi | Entegrasyon testi |
| --- | --- | --- |
| Neyi sınar | Tek bir sınıf veya fonksiyon, bağımlılıkları olmadan | Birden çok parçanın birlikte çalışması (servis + depo + veritabanı, veya HTTP + kimlik + servis) |
| Bağımlılıklar | Yok veya sahte (ör. `SahteYapayZeka`, sahte `HttpMessageHandler`) | Gerçek: SQLite, EF Core, ASP.NET Core ara katmanları |
| Örnek | `Oran(1, 3)` = 33,3; payda 0 ise `null` | Aynı kişi aynı ilana ikinci kez başvurunca veritabanı reddeder |
| Hız ve yalıtım | En hızlı; hata yeri kesin | Daha yavaş; hata yeri daha geniş ama gerçek davranışı gösterir |
| Neyi kaçırır | Parçalar arası uyumsuzluk (ör. bellek içi veritabanında çalışmayan sorgu) | Tek fonksiyondaki uç durumların hepsi (bunlar birim testinde daha ucuz) |

## Bu hafta eklenen testler

Mevcut testlerin çoğu bir sınırın **reddedilen** tarafını sınıyordu (ör. 1001 karakterlik mesaj). Yeni testler tam sınırın **kabul edildiğini**, boşlukların kırpıldığını, olmayan kayıtları, aynı işlemin iki kez yapılmasını ve eşzamanlı istekleri sınar. Hiçbiri mevcut bir testin tekrarı değildir.

| Sınıf | Test | Senaryolar |
| --- | --- | --- |
| `KimlikSinirTestleri` | 11 | Girişte büyük harfli ve boşluklu e-posta; ad soyad 2, 100 (kabul) ve 101 (red) karakter; parola 7/8/128/129 karakter; yalnızca rakam parola; kilitten bir önce doğru parola sayacı sıfırlar; kilitliyken hatalı denemeler kilidi uzatmaz |
| `ProfilVeAnketSinirTestleri` | 5 | Hakkında 500/501 karakter, boşluklu alan `null`; profil yokken görünürlük; boş anket reddedilir ve eski cevaplar korunur; ölçeğin uç değerleri 1 ve 5 |
| `EslesmeVeMesajSinirTestleri` | 6 | Olmayan istek kimliği; **ters yönlü ikinci istek** (regresyon); **aynı skorun iki kez kaydı** (regresyon); tam 1000 karakterlik mesaj ve boşluk kırpma; kendine mesaj; konuşma açılınca yalnızca karşı tarafın mesajları okundu olur |
| `BildirimSinirTestleri` | 6 | Telefon konusu 11/12/64/65 karakter; konu kırpılır, boş konu telefonu kapatır; 300 karakterden uzun bildirim metni kısaltılır |
| `IlanSinirTestleri` | 9 | Başlık 5 ve 120, açıklama 20 ve 1000, kira 0,01 ve 100.000 (kabul); başvuru mesajı 500 karakter, boşluklu mesaj `null`; olmayan ilan ve başvuru; en az = en fazla kira |
| `Hafta13ApiTestleri` | 10 | Bozuk JSON, boş gövde, eksik alan, `null` alan, yanlış tür → 400 ve kayıt oluşmaz; olmayan ilan 400, olmayan başvuru ve istek 403; geçersiz API adresi 404 (web sayfası dönmez); **aynı anda ters yönlü eşleşme istekleri tek kayıt bırakır** (regresyon) |

**Yapay zekânın rolü:** Testleri Claude Code yazdı. Boşlukları bulmak için mevcut test adları ve servislerin kodu karşılaştırıldı. İki eşzamanlılık hatası kod incelenirken fark edildi; testler önce düzeltme olmadan çalıştırılıp bu hataları gerçekten yakaladıkları görüldü (aşağıda #10 ve #11).

## Kod kapsamı

**Nasıl ölçüldü:** GitHub Actions'ta `coverlet.collector` (`--collect:"XPlat Code Coverage"`, ayarlar [`coverlet.runsettings`](../coverlet.runsettings)) ile iki test projesinin kapsamı toplanır, ReportGenerator ile birleştirilir. EF'nin ürettiği migration kodu ve test projeleri ölçüme girmez.

| Katman (derleme) | Satır | Satır kapsamı | Dal (branch) kapsamı |
| --- | --- | --- | --- |
| `UyumEslestirme.Business` (iş kuralları) | 1160 / 1211 | **%95,7** | %90,8 (439 / 483) |
| `UyumEslestirme.Data` (veri erişimi) | 413 / 425 | **%97,1** | %88,0 (37 / 42) |
| `UyumEslestirme.Api` (sunucu) | 365 / 408 | **%89,4** | %56,7 (42 / 74) |
| **Sunucu tarafı toplam** | 1938 / 2044 | **%94,8** | %86,5 (518 / 599) |
| `UyumEslestirme.Web` (Blazor arayüzü) | 0 / 572 | %0 | %0 |
| `UyumEslestirme.Desktop` (Windows Forms) | ölçülmedi | — | — |
| Rapordaki genel toplam (Web dahil) | 1938 / 2616 | %74 | %60,9 |

`UyumEslestirme.Domain` yalnızca özelliklerden oluşur; ölçülecek satırı yoktur.

**Kritik iş kuralları kapsanıyor mu?** Evet. Şu sınıflarda satır kapsamı %100'dür: `KimlikServisi`, `ParolaHasleyici`, `OturumYoneticisi`, `AnketServisi`, `ProfilServisi`, `UyumHesaplayici`, `UyumServisi`, `MesajServisi`, `IstatistikServisi`, `YonetimServisi`, `OneriServisi`; API'de `Uclar` ve `HataKarsilayici`; veri katmanında tüm depolar (`UyumSkoruDeposu` %95,2). Eşleşme %98,5, ilan %92,9, bildirim %94,9.

**Kapsanmayan yerler ve nedeni:**

| Yer | Neden |
| --- | --- |
| Web arayüzü (%0) | Blazor bileşen testi yok. Sayfalar ince: kuralları iş katmanına devreder ve o katman %95,7 kapsanıyor. Bileşen testi (bUnit) sonraki adım olabilir. |
| Masaüstü (ölçülmedi) | Windows Forms ekranları otomatik test edilmiyor; Linux'taki CI'da çalışmaz. |
| `ClaudeIstemcisi` (%0) | Gerçek Claude API'sini çağırır; testler ücretli ve değişken olmasın diye sahte istemci kullanılıyor. |
| `UygulamaBaslatici`, `TasarimZamaniDbContextFabrikasi` (%0) | Masaüstünün açılışı ve `dotnet ef` aracı; testler kendi veritabanlarını kuruyor. |
| `JwtAyarlari` (%20) | Anahtar dosyası üretimi; testler anahtarı ayardan veriyor. |
| API dal kapsamı (%56,7) | Çoğu `Program.cs`'teki yapılandırma dalları (ör. üretim ortamında HSTS, anahtar yokken Claude kaydı). |

%100 hedeflenmedi: kalan satırların çoğu arayüz ve dış servis bağlantısı. Bunları test etmenin maliyeti, bulacağı hataya göre yüksek.

## Düzeltilen hatalar

Projede gerçekten yaşanan hatalar; kaynakları commit geçmişi ve önceki haftaların belgeleri. Tarih sırasıyla:

| # | Hata ve belirti | Nasıl ayıklandı | Kök neden | Düzeltme | Commit | Regresyon testi |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | **Ters yönlü anket soruları:** Uyku düzeninde "Geç saatlere kadar uyanık kalırım" ile "Sabahları erken kalkarım", gürültüde "Sessizlik isterim" ile "Yüksek sesle müzik dinlemekten hoşlanırım" aynı kategorideydi. "Katılıyorum" iki soruda zıt anlama geldiği için kategori ortalaması (tercih özeti) anlamsız çıkıyordu. | Ayrıntısı kayıtlı değil; commit mesajında sorun ve çözüm yazılı. | İki sorunun metni kategorinin diğer sorusuyla ters yönlüydü. | Sorular "Sabahları geç kalkarım" ve "Evde sessiz bir ortam tercih ederim" olarak yeniden yazıldı, mevcut veritabanları `SoruYonuDuzeltme` migration'ıyla güncellendi. | `83282f2` | Yok (metin ve veri düzeltmesi). |
| 2 | **Kilitli hesap bilgi sızdırıyordu:** Kilitliyken farklı mesaj ("Çok fazla başarısız deneme…") ve parola kontrolü atlandığı için daha hızlı yanıt; 6. denemede e-postanın kayıtlı olduğu anlaşılıyordu. | 5. haftanın güvenlik notunda bilinen sınır olarak yazılıydı; 8. haftada düzeltildi. | Kilit durumu için ayrı mesaj ve erken dönüş. | Olmayan hesap, yanlış parola ve kilitli hesap için tek mesaj; kilitliyken de parola özeti hesaplanıyor. | `9d65776` | `Kilitli_hesap_olmayan_hesapla_ayni_mesaji_verir` |
| 3 | **Web demosunda anket kaydı çöküyordu.** | Web arayüzü iş katmanına bağlanırken çalışma anında hata. | `ExecuteDelete` ve açık transaction bellek içi veritabanında desteklenmiyor. | Cevaplar güncelle/ekle/sil ve tek `SaveChanges`; iki veritabanında aynı kod. | `9d65776` | `Anket_degisince_skor_tum_ekranlarda_yenilenir` (bellek içi); eski kod geri konunca kırılıyor. |
| 4 | **Sunucudan açılan web arayüzü yüklemede kalıyordu.** | Commit mesajına göre tarayıcı `_framework/blazor.webassembly` dosyasını bulamıyordu. | `index.html`'deki parmak izi yer tutucusu yalnızca tek başına yayında dolduruluyordu; API sunucusunda boş kalıyordu. | Statik dosyalar `MapStaticAssets` ile; `index.html` gönderilirken yer tutucu kaldırılıyor; Wasm dosya adlarında parmak izi kapatıldı. | `ea26b25` | **Yok** (bilinen boşluk: test sunucusunda statik web dosyaları yüklenmiyor). Canlı sitede elle doğrulandı. |
| 5 | **Test hatası:** "Uydurulmuş yüzde" testi CI'da kaldı. | Test çıktısı: beklenen değişiklik olmamıştı. | Testteki JSON serileştirme Türkçe harfleri kaçışlıyordu (`ş`, JSON'da Unicode kaçış dizisi olarak yazılıyordu); `Replace` metni bulamıyordu ve test bozulmamış çıktıyı sınıyordu. Uygulama kodunda hata yoktu. | Testin JSON ayarı Türkçe harfleri kaçışlamıyor (`UnsafeRelaxedJsonEscaping`); test değişikliğin gerçekleştiğini de doğruluyor. | `c3d31e1` | Aynı test (`Assert.NotEqual(gecerli, bozuk)`). |
| 6 | **Şehir aramasında I/ı:** Büyük harfle yazılmış "ŞEHIR" araması "Şehir" ilanını bulamadı. | CI'daki API testi kaldı; `ToUpperInvariant` "i"yi noktasız "I" yapıyordu. | Kural "I → ı" yapıyordu; Türkçe olmayan klavyeyle "ISTANBUL" yazan kullanıcı da bulamazdı. | `SehirAnahtari` I, ı, İ ve i'yi aynı harf sayıyor. | `e451222` | `Sehir_anahtari_I_harflerini_birlestirip_kucultur`, `Sehre_gore_buyuk_kucuk_harf_ve_Turkce_karakter_duyarsiz_suzer` ("ISTANBUL") |
| 7 | **Canlı sunucu açılışta takılıyordu (HTTP 500.37).** | Aşağıda adım adım. | Önceki süreç migration sırasında kesildi; `__EFMigrationsLock`'ta kilit satırı kaldı, `Migrate()` sonsuza dek bekledi. | Açılışta `Migrate()`'ten önce eski kilit satırı siliniyor (`MigrationKilidi`). | `5abe195` | `MigrationKilidiTestleri` (4 test; ilki düzeltmesiz takılmayı da gösteriyor) |
| 8 | **Bildirim "gönderiliyor"da kalıyordu.** CI'da bir test dalda geçip `main`'de kaldı. Aynı koşulda isteklerin 409 döndüğü de testte görüldü. | Önce yavaş CI makinesi sanıldı, bekleme 30 sn'ye çıkarıldı (`bbf32df`); test yine kaldı. Test sunucusunun günlüğü yakalanınca (`b644822`) `SQLite Error 5: 'database is locked'` görüldü. | SQLite'ın varsayılan rollback journal kipinde açık bir okuma, yazmanın bitmesini engelliyordu. | Sunucu açılışta WAL kipine geçiyor (`SqliteKipi`). | `e97a71a` | `SqliteEsZamanlilikTestleri` (okumayı bilerek açık tutar; düzeltmesiz 409 alındığı görüldü) |
| 9 | **Razor derleme hatası:** "`<text>` and `</text>` tags cannot contain attributes." | Derleyici hata satırını gösterdi. | Razor, C# bloğu içindeki SVG `<text>` öğesini kendi özel `<text>` etiketi sandı. | SVG metinleri `<g>` öğesi içine alındı. | `cdfd03b` (commit'ten önce düzeltildi) | Derlemenin kendisi (hata derlemeyi durdurur). |
| 10 | **Ters yönlü eşleşme çiftleri** (bu hafta bulundu): İki kişi aynı anda birbirine istek gönderirse A→B ve B→A kayıtları birlikte oluşabiliyordu. Sonra hangisinin okunacağı belirsizdi: mesajlaşma izni rastgele verilebilir veya reddedilebilirdi. | Kod incelemesi: `(GonderenId, AliciId)` benzersiz indeksi tek yönü koruyordu. Test düzeltmesiz çalıştırıldı: ters kayıt kabul edildi ("No exception was thrown"). | Servisteki "aralarında istek var mı?" kontrolü ile kayıt arasında yarış; veritabanı ters yönü engellemiyordu. | `EslesmeCiftBenzersiz` migration'ı: `(küçük kimlik, büyük kimlik)` benzersiz ifade indeksi; önceden oluşmuş ters çiftlerden biri silinir (kabul edilen veya önce gönderilen kalır). Yarışı kaybeden istek 409 alır. | `ff048f7` | `Veritabani_ters_yonde_ikinci_istegi_reddeder`, `Ayni_anda_ters_yonlu_istekler_tek_eslesme_kaydi_birakir` |
| 11 | **Uyum skoru önbelleği yarışı** (bu hafta bulundu): İki kullanıcı aynı anda listeyi açıp aynı çiftin skorunu hesaplarsa ikinci kayıt benzersiz indekse takılıyor, o kullanıcının isteği 409 ile düşüyordu. | Kod incelemesi; test düzeltmesiz çalıştırıldı: `UNIQUE constraint failed: UyumSkorlari`. | Önbelleğe yazma, "başkası az önce yazdı" durumunu hata sayıyordu. | `UyumSkoruDeposu.Kaydet`: kayıt zaten varsa ikinci yazma atlanır, bağlam kullanılabilir kalır; başka veritabanı hataları yine fırlatılır. | `ff048f7` | `Ayni_ciftin_skoru_ikinci_kez_kaydedilince_hata_vermez` |
| 12 | **Derleme kırıldı: NuGet güvenlik uyarısı** (bu hafta, 10.12.2026). | Derleme çıktısı: NU1903, iki yüksek önemli açık (GHSA-jhxf-6qff-p2jg, GHSA-rqwp-67g9-2w53); `dotnet nuget why` ile bağımlılık zinciri bulundu. | `Microsoft.Bcl.Cryptography` 10.0.2 (JwtBearer → IdentityModel üzerinden) ve `Microsoft.Extensions.Validation` 10.0.14 (Blazor üzerinden). Uyarılar hata sayıldığı için derleme durdu. | Blazor paketleri ve `Microsoft.Bcl.Cryptography` düzeltilmiş 10.0.16'ya sabitlendi. | `65b9799` | CI derlemesi (NuGet denetimi her derlemede çalışır). |

## Bir hatayı adım adım ayıklama: migration kilidi (HTTP 500.37)

1. **Belirti.** `v0.3.0` MonsterASP'de yayınlandıktan sonra site açılmadı: **HTTP Error 500.37 – ASP.NET Core app failed to start within startup time limit**. Bu kod, uygulamanın IIS'in beklediği sürede başlayamadığını söyler; çöktüğünü değil, takıldığını gösterir.
2. **Olay günlüğü.** Olay günlüğü uygulamanın başlangıç süresinde açılmadığını gösterir, nedenini göstermez. Neden için uygulamanın kendi çıktısına bakmak gerekir.
3. **stdout günlüğü.** Uygulamanın stdout günlüğünde EF Core'un aynı SQL'i durmadan tekrarladığı görüldü: `INSERT OR IGNORE INTO "__EFMigrationsLock" …`. Uygulama açılışta `Migrate()` içinde bekliyordu.
4. **Hipotez: `__EFMigrationsLock`.** EF Core 9'dan beri SQLite'ta migration uygulanırken bu tabloya tek bir kilit satırı yazılır ve iş bitince silinir. Satır varsa başka bir süreç migration uyguluyor sayılır ve beklenir. Satır hiç silinmediyse önceki süreç migration sırasında kesilmiş demektir. Muhtemel neden: `Hafta11Ilan` tabloyu yeniden kuruyordu; EF bunun bir transaction içinde yapılamadığı uyarısını veriyordu ve süreç bu sırada durdurulmuş olabilir. Kesin nedeni günlüklerden belirlenemedi.
5. **Neden silmek güvenli?** Veritabanını tek bir sunucu süreci kullanıyor ve temizlik açılışta, `Migrate()`'ten hemen önce yapılıyor. O anda kilidi tutan canlı bir süreç olamaz.
6. **Önce test, sonra düzeltme.** `MigrationKilidiTestleri` canlıdaki durumu kurar: veritabanı 9. hafta şemasında, kilit satırı var, 11. hafta migration'ı bekliyor. İlk test, düzeltme olmadan `Migrate()`'in 3 saniyede bitmediğini (takıldığını) gösterir, sonra temizlikle tamamlandığını. Ardından `MigrationKilidi.EskiKilidiTemizle` yazıldı ve `VeritabaniHazirlayici`'ya eklendi.
7. **Doğrulama ve yayın.** Testler bu bilgisayarda çalışmadığı için ayrı dalda GitHub Actions'ta çalıştırıldı (211/211). Aynı commit `main`'e gönderildi, site yeniden yayınlandı, `/api/saglik` `v0.3.0` döndürdü. Açılışta silme olursa günlüğe uyarı yazılır, bir sonraki olayda iz kalır.

**Ders:** Belirti (500.37) yalnızca "başlamadı" diyordu. Asıl bilgi uygulamanın kendi günlüğündeydi. Bu yüzden sonraki hata (#8) için test sunucusunun günlüğü de testlere bağlandı.

## Bilinen hatalar ve sınırlar

| Konu | Durum |
| --- | --- |
| Web arayüzü ve masaüstü otomatik test edilmiyor | Kapsam %0 / ölçülmedi; kurallar iş katmanında olduğu için risk sınırlı. Hata #4'ün otomatik testi yok. |
| Gerçek Claude API'si testlerde çağrılmıyor | Sahte istemciyle sınanıyor; gerçek çağrı elle denenmeli. |
| Eşleşme çifti indeksi EF modelinin dışında | Ham SQL ile eklendi. Eşleşme tablosu ileride EF ile yeniden kurulursa indeks kaybolabilir; `Veritabani_ters_yonde_ikinci_istegi_reddeder` bunu yakalar. |
| Web demosunun bellek içi veritabanı benzersiz indeksleri uygulamaz | Demo tek kullanıcılı ve sekmeye özel olduğu için eşzamanlılık sorunu yok. |
| Testler bu bilgisayarda çalışmıyor | Windows Akıllı Uygulama Denetimi; testler GitHub Actions'ta çalıştırılıyor. |
| .NET çalışma zamanı güvenlik güncellemesi | Paketler 10.0.16'ya sabitlendi; sunucudaki .NET çalışma zamanının da güncellenmesi barındırma tarafına bağlı. |
| Kabul tarihi tutulmuyor | Haftalık grafikte kabul, isteğin gönderildiği haftaya yazılıyor (Hafta 12). |
| Hesap kilidi kötüye kullanımı | Başkasının e-postasıyla 5 yanlış denemeyle hesap 15 dakika kilitlenebilir; IP başına hız sınırı bunu yavaşlatır (Hafta 8). |

## Öğrencinin yazacağı testler

Ders planına göre birkaç anlamlı testi öğrenci kendisi yazar. Aşağıdaki üç senaryo henüz test edilmiyor; her biri birkaç satırlık bir testtir.

| # | Ne test edilecek | Beklenen sonuç | Dosya |
| --- | --- | --- | --- |
| 1 | **Reddedilmiş eşleşmede mesaj gönderilemez.** Ali, Ayşe'ye istek gönderir; Ayşe reddeder; Ali, Ayşe'ye mesaj göndermeyi dener. | `IsKuraliHatasi`; `Mesajlar` tablosu boş kalır. (Bekleyen istek için aynı kural zaten test ediliyor, reddedilmiş için değil.) | `tests/UyumEslestirme.Tests/BildirimVeMesajTestleri.cs` (sınıftaki `_ali`, `_ayse` ve `_o` hazır) |
| 2 | **İlanın şehri değişince arama sonucu da değişir.** Sahip "Bingöl"de ilan verir, sonra `Guncelle` ile şehri "Elazığ" yapar. | `Sehir: "Bingöl"` araması boş; `Sehir: "Elazığ"` araması bu ilanı döndürür. | `tests/UyumEslestirme.Tests/IlanTestleri.cs` (`IlanVer` ve `Girdi` yardımcıları hazır) |
| 3 | **Profilini gizleyen öğrenci istatistikte "profili dolu" sayılır.** Bir öğrenci profil oluşturur ama `gorunur: false` seçer. | `Kullanicilar.ProfiliDolu` sayısına dahildir (gizlilik listede görünmeyi etkiler, profilin varlığını değil). | `tests/UyumEslestirme.Tests/IstatistikTestleri.cs` (`_o.Ogrenci("gizli", gorunur: false)` ile) |

## Sözlü sınav hazırlığı

**1. Birim testi ile entegrasyon testi arasındaki fark nedir?**
Birim testi tek bir sınıfı bağımlılıkları olmadan sınar: örneğin `Oran(1, 3)` 33,3 döner. Entegrasyon testi parçaları birlikte, gerçek veritabanıyla sınar: örneğin aynı ilana ikinci başvuruyu veritabanının benzersiz indeksi reddeder. Birim testi hızlı ve hatanın yeri kesindir; entegrasyon testi parçalar arası sorunları yakalar (#3'teki gibi).

**2. Kod kapsamın ne kadar, neden %100 değil?**
Sunucu tarafında %94,8 (iş katmanı %95,7, veri %97,1). Kapsanmayanlar arayüz, gerçek Claude bağlantısı ve masaüstü açılışı. Kapsam bir satırın çalıştığını gösterir, doğru çalıştığını değil. Bu yüzden önemli olan kritik kuralların doğrulandığı testler (sahiplik, tek başvuru, gizlilik); bunlar %100 kapsanıyor.

**3. Regresyon testi nedir, örnek verir misin?**
Düzeltilen bir hatanın geri gelmesini yakalayan test. Örnek: ters yönlü eşleşme çifti. Test önce düzeltme olmadan çalıştırıldı ve kaldı (ters kayıt kabul edildi), düzeltmeyle geçti. Biri indeksi kaldırırsa test yine kalır.

**4. Bir hatayı nasıl ayıkladın?**
500.37 örneğinde: belirti yalnızca "başlamadı" diyordu → stdout günlüğü açıldı → `__EFMigrationsLock`'a sonsuz deneme görüldü → kilit satırının neden kaldığı anlaşıldı → önce hatayı gösteren test yazıldı, sonra düzeltme → testler geçince yeniden yayın. SQLite kilit hatasında ilk teşhisim (yavaş CI) yanlıştı; günlük yakalanınca asıl neden çıktı.

**5. Testler geçiyor mu, nasıl biliyorsun?**
Her gönderimde GitHub Actions iki test projesini çalıştırır: son çalıştırmada 309/309. Değişiklikler önce ayrı dalda sınanıyor, yalnızca geçen commit `main`'e gidiyor; Pages yayını da testlere bağlı.

## Testleri çalıştırma

```powershell
dotnet test tests/UyumEslestirme.Tests
dotnet test tests/UyumEslestirme.Api.Tests

# Kapsamla (sonuç: kapsam/**/coverage.cobertura.xml)
dotnet test tests/UyumEslestirme.Tests --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory kapsam
```
