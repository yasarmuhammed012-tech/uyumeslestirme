# Hafta 12: Raporlama: Eşleşme İstatistikleri

Yöneticiler için bir istatistik ekranı: kullanıcı, eşleşme ve ilan sayıları, kabul oranları, ortalama uyum, uyum dağılımı ve haftalık eşleşme istekleri. İki grafik (çubuk ve çizgi) ve CSV olarak indirme vardır. Hesaplar iş katmanındadır; masaüstü, web (sunucu ve demo) ve API aynı servisi kullanır.

## Modüller

| Katman | Dosya | Görev |
| --- | --- | --- |
| Data | [`Depolar.cs`](../src/UyumEslestirme.Data/Depolar.cs) → `IstatistikDeposu` | Yalnızca sayılar ve kimlik/durum izdüşümleri; ad ve e-posta hiç sorgulanmaz |
| Business | [`IstatistikServisi.cs`](../src/UyumEslestirme.Business/IstatistikServisi.cs) | Tüm metrikler, yetki kontrolü, CSV üretimi, grafik ekseni ölçeği |
| API | [`Uclar.cs`](../src/UyumEslestirme.Api/Uclar.cs) | `GET /api/yonetim/istatistikler`, `GET /api/yonetim/istatistikler/csv` |
| Web | `IstatistiklerSayfasi`, `CubukGrafik`, `CizgiGrafik`, `Sayac` | Sayaçlar, SVG grafikler, CSV indirme |
| Masaüstü | `IstatistikSekmesi`, `GrafikKontrolu` | Aynı ekran Windows Forms ile (GDI+ grafik), CSV'yi dosyaya kaydetme |

Yeni tablo veya migration yok: istatistikler mevcut tablolardan her istekte hesaplanır.

## Tanımlar

- **Başarılı eşleşme:** Kabul edilen eşleşme isteği (`Eslesme.Durum = Kabul`). Kabulden sonra iki taraf birbirinin e-postasını görür ve mesajlaşabilir. Uygulamanın amacına ulaştığı nokta budur.
- **Gönderilen istek:** Veritabanındaki tüm eşleşme istekleri (bekleyen, kabul, ret). Geri çekilen istek 7. haftadan beri silinir, bu yüzden sayılmaz.
- **Uyum yüzdesi:** 7. haftadaki uyum skoru (0-100), eşleşme ekranlarıyla aynı servisten (`UyumServisi`, aynı formül ve önbellek).

## Metrikler ve neden seçildikleri

| Metrik | Hesap | Neden |
| --- | --- | --- |
| Toplam kullanıcı | Tüm hesaplar; öğrenci ve yönetici ayrı | Sistemin büyüklüğü |
| Profili dolu öğrenci | Profili olan öğrenciler (ve öğrencilere oranı) | Arkadaş bul listesinde görünebilen kitle |
| Anketi tamam öğrenci | Tüm aktif soruları cevaplamış öğrenciler | Uyum hesaplanabilen kitle; eşleşme için ön koşul |
| Gönderilen istek, kabul, ret, bekleyen | Durumlara göre sayım | Eşleşme hunisinin aşamaları |
| **Kabul oranı** | Kabul / (Kabul + Ret) × 100 | Sonuçlanan isteklerin ne kadarı başarılı. Bekleyenler paydaya girmez: henüz karar verilmedi, girselerdi oran yeni isteklerle yapay olarak düşerdi. |
| Ortalama uyum: tüm istekler | Uyumu hesaplanabilen isteklerin ortalaması | Kullanıcılar gerçekten uyumlu kişilere mi istek gönderiyor? |
| Ortalama uyum: başarılı eşleşmeler | Yalnızca kabul edilenlerin ortalaması | Tüm isteklerle karşılaştırınca uyum skorunun kabulle ilişkisi görünür |
| Uyum dağılımı | 5 aralıkta istek, kabul, ret ve aralık bazında kabul oranı | Ortalama tek başına dağılımı gizler; hangi uyum düzeyinde kabul olduğunu gösterir |
| Haftalık istekler | Son 12 haftada gönderilen istek ve bunlardan kabul edilenler | Kullanımın zaman içindeki eğilimi |
| İlan, açık ilan, başvuru ve durumları | Sayım | İlan modülünün (11. hafta) kullanımı |
| **Başvuru kabul oranı** | Kabul / (Kabul + Ret) × 100 | İlan sahibinin karar verdiği başvuruların ne kadarı kabul. Geri çekilen ve "ilan kapandı" ile sonuçlanan başvurular sahibin kararı olmadığı için paydaya girmez. |

Oranlar ve ortalamalar bir ondalıkla yuvarlanır.

## Grafikler

| Grafik | Tür | Veri | Eksenler |
| --- | --- | --- | --- |
| Uyum yüzdesine göre eşleşme istekleri | Gruplu çubuk | `UyumDagilimi`: her aralıkta gönderilen istek ve kabul edilen sayısı | x: uyum yüzdesi aralığı, y: istek sayısı |
| Haftalara göre eşleşme istekleri | Çizgi (iki seri) | `Haftalik`: son 12 haftanın her biri için gönderilen istek ve kabul edilen | x: hafta başı (pazartesi), y: istek sayısı |

Aralıklar `[0,20)`, `[20,40)`, `[40,60)`, `[60,80)` ve `[80,100]` biçimindedir: alt sınır dahil, üst sınır hariçtir, son aralık 100'ü de kapsar. Uyum ondalıklı olduğu için (ör. 19,5) etiketler "%0-20" biçiminde yazılır. Grafiğin altındaki tabloda her aralığın kabul oranı da vardır.

Yanıltıcı olmaması için uygulanan kurallar web ve masaüstünde aynıdır:

- **Y ekseni her zaman 0'dan başlar.** Kesik eksen küçük farkları büyük gösterir. Üst sınır ve çizgi aralığı 1, 2, 5 × 10ⁿ yuvarlak sayılardır (`IstatistikServisi.EksenOlcegi`, iki arayüz aynı fonksiyonu kullanır). Değerler adet olduğu için adım en az 1'dir; yarım istek gibi anlamsız ara çizgiler çıkmaz.
- **Boş aralık ve boş hafta 0 ile gösterilir, atlanmaz.** Atlansaydı dağılım olduğundan farklı görünür, zaman ekseni sıkışır ve eğim yanıltıcı olurdu.
- **Eşit aralıklı zaman ekseni:** Her nokta bir haftadır.
- **Eksen başlıkları, değer etiketleri ve lejant** her grafikte vardır. Çubukların üstünde değerleri yazar. Web'de fareyle üzerine gelince ipucu çıkar; ekran okuyucu için veriler `aria-label` (web) ve `AccessibleDescription` (masaüstü) içinde de vardır.
- **Veri yoksa grafik çizilmez.** Bütün değerler 0 ise grafik yerine "Henüz veri yok." yazar; boş eksenler bilgi vermez.

**Haftalık grafiğin sınırı:** Veritabanında isteğin kabul tarihi tutulmaz. Bu yüzden "kabul edilen", o hafta gönderilip sonradan kabul edilen isteklerdir; kabulün yapıldığı hafta değildir. Bu not ekranda da yazılıdır. Haftalar UTC'ye göre hesaplanır.

## Eksik veri ve sıfıra bölme

| Durum | Ne yapılıyor |
| --- | --- |
| **Payda 0** (hiç sonuçlanmış istek veya başvuru yok, hiç öğrenci yok) | `Oran` fonksiyonu `null` döner; sıfıra bölme hiç yapılmaz. Ekranda "—", CSV'de boş hücre görünür. "%0" yazılmaz, çünkü "hiç kabul yok" ile "henüz karar yok" farklı bilgilerdir. |
| **Boş liste ortalaması** | `null` (aynı gösterim). |
| **Profili eksik kullanıcı** | Toplam kullanıcıda ve öğrencide sayılır, "profili dolu"da sayılmaz. Hiçbir hesap profile ihtiyaç duymaz, bu yüzden profil yokluğu hata vermez. |
| **Anketi eksik kullanıcı** | Bu kişinin isteklerinin uyumu hesaplanamaz (`null`). İstek, kabul ve ret sayılarında yer alır; ortalamaya ve dağılıma girmez, "uyumu hesaplanamayan istek" olarak ayrıca sayılır ve ekranda yazar. Eksik değer 0 sayılsaydı ortalama yapay olarak düşerdi. |
| **Silinmiş kullanıcı** | Veritabanında ilişkiler `ON DELETE CASCADE` olduğu için kullanıcının eşleşmeleri, ilanları ve başvuruları da silinir. İstatistik her istekte var olan kayıtlardan hesaplandığı için sahipsiz kayıt kalmaz ve sayılar tutarlı olur. |
| **Geri çekilen eşleşme isteği** | 7. haftadan beri silinir, sayılmaz. |
| **Geri çekilen başvuru** | Silinmez, `GeriCekildi` olarak sayılır; başvuru kabul oranına girmez. |
| **Aralık dışı uyum** | Uyum 0-100 arasıdır; yine de dağılımda 0-100'e sıkıştırılır, hiçbir değer dışarıda kalmaz. |

## Yetki ve gizlilik

- **Yetki:** `IstatistikServisi.Hesapla` ve `CsvOlustur` önce `RolGerekli(Rol.Yonetici)` çalıştırır. Öğrenci `YetkisizErisimHatasi` alır (API'de 403), giriş yapmamış kullanıcı da alır (API'de 401). API'de `/api/yonetim` grubu ayrıca yönetici rolü ister. Menüde ekran yalnızca yöneticiye görünür, ama asıl engel iş katmanındadır.
- **Gizlilik:** İstatistiklerde yalnızca sayılar vardır. Depo ad ve e-posta sütunlarını hiç okumaz; yanıt ve CSV'de kullanıcı kimliği de yoktur. Testler örnek verideki her kullanıcının adı ve e-postasının JSON'da ve CSV'de geçmediğini denetler.

## CSV

`uyum-istatistikleri-YYYY-AA-GG.csv`, sütunlar `Bölüm;Metrik;Değer`:

```text
Bölüm;Metrik;Değer
Eşleşme;Gönderilen istek;3
Eşleşme;Kabul (başarılı eşleşme);2
Eşleşme;Kabul oranı (%);66,7
İlan;Başvuru kabul oranı (%);
```

| Seçim | Neden |
| --- | --- |
| UTF-8 + BOM | Excel BOM görmezse dosyayı ANSI sanar, "Bölüm" "BÃ¶lÃ¼m" olur. |
| `;` ayıraç, ondalık virgül | Türkçe Excel'de liste ayıracı `;`. Dosya çift tıklayınca doğru sütunlara ayrılır, "66,7" sayı olarak okunur. |
| Boş hücre | Hesaplanamayan oran (`null`). |
| Tırnak kaçışı | `;`, `"` veya satır sonu içeren alan RFC 4180'e göre tırnak içine alınır. |

Web'de dosya tarayıcıda oluşturulup indirilir. Masaüstünde "CSV olarak kaydet" kaydetme penceresi açar.

## Testler

| Dosya | Ne sınar |
| --- | --- |
| `IstatistikTestleri.cs` → `IstatistikHesapTestleri` | Payda 0, boş liste, yalnızca bekleyen istek, kabul oranında bekleyenlerin paydaya girmemesi, hesaplanamayan uyum, aralık sınırları (0; 19,99; 20; 100), boş aralıklar, hafta başı (pazar, yıl geçişi), 12 ardışık hafta ve boş haftalar, başvuru oranının paydası, eksen ölçeği, "—" gösterimi |
| `IstatistikTestleri.cs` → `IstatistikTestleri` | Öğrenci ve girişsiz kullanıcının erişememesi, boş veritabanı, eksik profil ve eksik anket, anketi sonradan eksik kalan kişinin isteği, silinen kullanıcının kayıtları, gerçek ilan/başvuru akışından sayılar, JSON ve CSV'de ad ile e-posta yokluğu, CSV biçimi (BOM, `;`, ondalık virgül, boş hücre) |
| `Hafta12ApiTestleri.cs` | Yönetici istatistik alır ve yanıtta kişisel bilgi yoktur, öğrenci 403, girişsiz 401, CSV'nin içerik türü, dosya adı, BOM ve Türkçe başlıkları |

## Sözlü sınav hazırlığı

### Ders planındaki sorular

**1. Başarılı eşleşmeyi nasıl tanımladın?**
Kabul edilen eşleşme isteği. Kabulden sonra iki taraf birbirinin e-postasını görür ve mesajlaşabilir. Kabul oranı = kabul ÷ (kabul + ret); bekleyenler henüz karar olmadığı için paydaya girmez.

**2. Hangi metriği izledin?**
Toplam kullanıcı (öğrenci ve yönetici ayrı), profili dolu ve anketi tamam öğrenci; gönderilen istek, kabul, ret, bekleyen; kabul oranı; tüm istekler ve başarılı eşleşmeler için ortalama uyum; 5 aralıklı uyum dağılımı; son 12 haftanın istekleri; ilan, açık ilan, başvuru ve başvuru kabul oranı.

**3. Hangi metrikleri neden seçtin?**
Kabul oranı sistemin işe yarayıp yaramadığını gösterir. İki ortalama uyumun karşılaştırması, uyum skorunun kabulü etkileyip etkilemediğini gösterir. Dağılım, ortalamanın gizlediğini gösterir. Haftalık grafik kullanım eğilimini, profil ve anket sayıları eşleşebilecek kitleyi, ilan metrikleri 11. hafta modülünün kullanımını gösterir.

**4. Görseli hangi veriden ürettin?**
Ayrı bir istatistik tablosu yok; sayılar mevcut tablolardan her istekte hesaplanır. Uyum yüzdeleri eşleşme ekranlarıyla aynı yerden, `UyumSkoru` önbellek tablosundan gelir; önbellekte olmayan skor hesaplanıp oraya yazılır.
- **Çubuk grafik:** Uyum yüzdesine göre 5 aralıkta (`[0,20)` … `[80,100]`) gönderilen ve kabul edilen istekler. Uyumu hesaplanamayan istekler bu grafiğe girmez.
- **Çizgi grafik:** Son 12 haftada gönderilen ve kabul edilen istekler. İstekler gönderildikleri haftaya yazılır; kabul edilenler de o hafta gönderilip sonradan kabul edilenlerdir.
- **Kurallar:** Y ekseni 0'dan başlar; boş aralık ve haftalar 0 olarak çizilir; eksen başlığı, değer etiketi ve lejant vardır. Bütün değerler 0 ise grafik yerine "Henüz veri yok" yazar.

**5. Yanlış veya eksik veri sonucu nasıl etkiler?**
- **Payda 0:** Oran ekranda "—" olarak gösterilir (CSV'de boş hücre), "%0" yazılmaz, çünkü "hiç kabul yok" ile "henüz karar yok" farklıdır.
- **Eksik anket:** Anketi eksik kişinin uyumu 0 sayılsaydı ortalama yapay olarak düşerdi. Bu yüzden ortalamaya ve dağılıma girmez, ayrıca sayılır ve ekranda yazar.
- **Silinen kayıtlar:** Silinen kullanıcının eşleşmeleri, ilanları ve başvuruları cascade ile silinir. Geri çekilen eşleşme isteği de silindiği için sayılmaz.
- **Kabul tarihi:** Tutulmadığı için haftalık grafikte kabul, isteğin gönderildiği haftaya yazılır.

### Ek sorular

**1. "Başarılı eşleşme"yi nasıl tanımladın?**
Kabul edilen eşleşme isteği. Kabulden sonra iki taraf birbirinin iletişim bilgisini görür; uygulamanın amacı burada gerçekleşir. Kabul oranını sonuçlanan isteklerden (kabul + ret) hesapladım; bekleyenler henüz karar değil.

**2. Sıfıra bölmeyi nasıl önledin?**
Tüm oranlar tek bir `Oran(pay, payda)` fonksiyonundan geçiyor; payda 0 ise `null` dönüyor, bölme yapılmıyor. Ekranda "—", CSV'de boş hücre çıkıyor. "%0" yazmadım, çünkü "hiç kabul yok" ile "henüz karar yok" farklı bilgiler.

**3. Eksik veri sonucu nasıl etkiliyor?**
Anketi eksik kişinin uyumu hesaplanamaz. İstek sayılarında yer alıyor, ama ortalamaya ve dağılıma girmiyor; kaç isteğin dışarıda kaldığı ekranda yazıyor. 0 saysaydım ortalama yapay olarak düşerdi. Silinen kullanıcının kayıtları cascade ile silindiği için hesaplara sahipsiz kayıt girmiyor.

**4. Grafiklerin yanıltıcı olmamasını nasıl sağladın?**
Y ekseni her zaman 0'dan başlıyor, adımlar yuvarlak sayılar. Boş aralık ve haftalar 0 olarak gösteriliyor, atlanmıyor. Her grafiğin eksen başlığı, değer etiketleri ve lejantı var. Veri yoksa grafik yerine "Henüz veri yok" yazıyor.

**5. Kişisel veriyi nasıl korudun?**
Ekranı yalnızca yönetici görebiliyor; kontrol iş katmanında. Depo ad ve e-postayı hiç sorgulamıyor, sonuçta yalnızca sayılar var. Test, örnek verideki her ad ve e-postanın JSON'da ve CSV'de geçmediğini denetliyor.

## Demo (yaklaşık 3 dakika)

1. API'yi geliştirme ortamında çalıştır, `yonetici@ornek.test` / `Demo1234` ile gir (örnek veride 2 eşleşme isteği ve 5 ilan vardır).
2. **İstatistikler**: sayaçları, uyum dağılımı ve haftalık grafiği göster; başarılı eşleşme tanımını oku.
3. Öğrenci hesabıyla (`ogrenci05@ornek.test`) birkaç istek gönder; diğer öğrenciyle biri kabul, biri ret. Yönetici ekranında **Yenile**: sayılar, oranlar ve grafikler değişir.
4. **CSV olarak indir** → Excel'de aç: sütunlar ayrı, Türkçe harfler ve "66,7" gibi sayılar doğru.
5. Öğrenci hesabıyla `/api/yonetim/istatistikler` adresine istek: 403.

**Not (canlı sitede gösterirken):** Canlı sitede örnek hesaplarla (`Demo1234`) giriş kapalıdır; örnek öğrenciler yalnızca listede görünür. Canlıda kendi yönetici hesabını (`Yonetici__Eposta` / `Yonetici__Parola` ile oluşturulan) ve kendi açtığın öğrenci hesaplarını kullan. 1. ve 3. adımlardaki örnek hesaplar yalnızca geliştirme ortamında çalışır.

## Bilinen sınırlar

- Kabul tarihi tutulmadığı için haftalık grafikte kabuller isteğin gönderildiği haftaya yazılır.
- İstatistikler her istekte yeniden hesaplanır. Bu proje ölçeğinde (yüzlerce kullanıcı) yeterli; çok büyük veride önbellek veya özet tablo gerekir.
- Grafikler bu bilgisayarda elle görsel olarak denenmedi (uygulama Windows Akıllı Uygulama Denetimi nedeniyle başlatılamadı); ekran görüntüleri sunucu sürümünde eklenecek.
