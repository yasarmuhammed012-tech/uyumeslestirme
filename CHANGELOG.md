# Değişiklik Günlüğü

Sürüm numaraları [Semantic Versioning](https://semver.org/lang/tr/) kuralına uyar. Her sürüm Git'te `vX.Y.Z` etiketiyle işaretlenir.

## [0.4.1] - 2026-12-10

13. hafta: test ve hata ayıklama. Yeni testlerin bulduğu iki eşzamanlılık hatası düzeltildi.

### Düzeltildi

- İki kişi aynı anda birbirine eşleşme isteği gönderirse A→B ve B→A kayıtları birlikte oluşabiliyordu; mesajlaşma izni rastgele verilebilir veya reddedilebilirdi. Artık iki kişi arasında yönden bağımsız tek kayıt olabiliyor (migration `EslesmeCiftBenzersiz`; önceden oluşmuş ters çiftlerden biri, kabul edilen veya önce gönderilen kalacak biçimde, silinir).
- Aynı çiftin uyum skoru iki istekte aynı anda hesaplanınca ikinci istek 409 ile düşüyordu; artık ikinci kayıt atlanıyor.

### Güvenlik

- 10.12.2026'da yayınlanan iki yüksek önemli açık (GHSA-jhxf-6qff-p2jg, GHSA-rqwp-67g9-2w53) derlemeyi kırıyordu: Blazor paketleri ve `Microsoft.Bcl.Cryptography` 10.0.16'ya güncellendi.

### Eklendi

- 47 sınır ve hata senaryosu testi (toplam 309), üç regresyon testi.
- GitHub Actions'ta kod kapsamı (coverlet + ReportGenerator) ve test sonuç dosyaları (`kapsam-raporu` artefaktı). Kapsam: iş katmanı %95,7, veri %97,1, API %89,4.
- `docs/hafta-13-test.md`: test piramidi, kapsam, düzeltilen hatalar listesi, adım adım ayıklama örneği, bilinen sınırlar.

## [0.4.0] - 2026-12-06

12. haftanın modülü: raporlama ve eşleşme istatistikleri.

### Eklendi

- **İstatistikler (Hafta 12, yalnızca yönetici):** Toplam kullanıcı, profili dolu ve anketi tamam öğrenci; gönderilen eşleşme isteği, kabul (başarılı eşleşme), ret, kabul oranı; ortalama uyum (tüm istekler ve başarılı eşleşmeler); uyum aralıklarına göre dağılım; son 12 haftanın istekleri; ilan, başvuru ve başvuru kabul oranı. Masaüstü, web ve API aynı `IstatistikServisi`ni kullanır.
- **Grafikler:** Uyum dağılımı için çubuk, haftalık istekler için çizgi grafik (web: SVG, masaüstü: GDI+). Y ekseni 0'dan başlar, eksen başlıkları ve lejant vardır; veri yoksa "Henüz veri yok".
- **CSV:** İstatistikleri indirme (UTF-8 BOM, `;` ayıraç, ondalık virgül; Türkçe Excel'de doğru açılır).
- **API:** `GET /api/yonetim/istatistikler`, `GET /api/yonetim/istatistikler/csv`.
- **Testler:** 46 metrik, eksik veri, yetki ve CSV testi; 3 API testi.

### Notlar

- Paydası 0 olan oranlar ve boş ortalamalar hesaplanmaz ("—", CSV'de boş hücre). Anketi eksik kişilerin istekleri ortalamaya ve dağılıma girmez, ayrıca sayılır.
- İstatistiklerde yalnızca sayılar vardır; ad, e-posta veya kullanıcı kimliği yoktur.
- Yeni tablo veya migration yok.

## [0.3.1] - 2026-12-04

Açılış düzeltmesi. Kod değişikliği yalnızca sunucunun açılış adımında; veritabanı şeması değişmedi.

### Düzeltildi

- Canlı sunucu açılışta takılıyordu (HTTP 500.37). Önceki süreç kesildiği için `__EFMigrationsLock` tablosunda kilit kalmıştı; artık açılışta `Migrate` çağrısından önce temizleniyor.

## [0.3.0] - 2026-12-03

11. haftanın modülü: ilan (oda/ev) ve başvuru akışı.

### Eklendi

- **İlanlar (Hafta 11):** Oda veya ev ilanı oluşturma, düzenleme ve kapatma. Şehir (Türkçe harfe duyarsız), kira aralığı ve oda tipine göre arama. Masaüstü, web ve API'de **İlanlar** ve **İlanlarım** ekranları.
- **Başvurular:** İlana isteğe bağlı mesajla başvuru, ilan sahibinin kabul/ret etmesi, başvuranın geri çekmesi. İlan sahibi başvuranın bölümünü ve uyum yüzdesini görür. Kabulde iki tarafın e-postası birbirine görünür.
- **İş kuralları:** Kendi ilanına ve kapalı ilana başvuru yok, aynı ilana tek başvuru (benzersiz indeksle de güvence altında), yalnızca sahibi düzenler/kapatır/yanıtlar, en fazla 5 açık ilan ve 10 yanıt bekleyen başvuru, kira ve metin doğrulaması.
- **Bildirimler:** Başvuru gelince ilan sahibine, yanıtlanınca ve ilan kapanınca başvurana bildirim. Yeni tercih: "İlan başvurusu ve başvuru yanıtında bildir".
- **Veritabanı:** Migration `Hafta11Ilan`: `Ilan.OdaTipi`, `Ilan.GuncellemeTarihi`, `IlanBasvurulari` tablosu, `BildirimTercihleri.IlanBildirimi`.
- **Testler:** 47 iş kuralı testi, iki veritabanında uçtan uca ilan akışı, 6 API testi.

### Değişti

- `BildirimTercihleri` sözleşmesine `IlanBildirimi` alanı varsayılan değerle eklendi; alanı göndermeyen eski istemcilerde tercih açık kalır.
- Örnek ilanlara oda tipi atandı.

## [0.2.0] - 2026-11-26

9. ve 10. haftaların modülleri. Web arayüzü artık sunucuya ve gerçek veritabanına bağlı.

### Eklendi

- **Sunucu (API):** ASP.NET Core API; JWT ile giriş, SQLite veritabanı, giriş ve kayıtta hız sınırı, çıkışta token iptali. Web arayüzü aynı sunucudan yayınlanır; kayıt olan kullanıcılar veritabanında kalıcı olarak saklanır.
- **Bildirimler (Hafta 9):** Eşleşme isteği, kabul ve yeni mesajda bildirim; menüde okunmamış sayısı. İsteğe bağlı olarak ntfy REST API ile telefona gönderim. Kuyruk ve arka plan gönderici; zaman aşımı, yeniden deneme, 429 ve 401 yönetimi. Bildirim tercihleri (migration `Hafta9Bildirim`).
- **Mesajlaşma:** Yalnızca eşleşmiş kişiler arasında, dakikada en fazla 20 mesaj.
- **Açıklamalı uyum önerisi (Hafta 10):** Skora göre seçilen 3 kişi için Claude'un yazdığı gerekçe. JSON şemalı çıktı ve gerçek değerlerle doğrulama; hata, zaman aşımı veya geçersiz çıktıda kural tabanlı gerekçe.
- **Testler:** Bildirim ve mesaj kuralları, ntfy hata senaryoları, öneri doğrulayıcı ve API uçları için yeni testler. GitHub Actions API testlerini de çalıştırıyor.

### Değişti

- Web arayüzü iki modda çalışıyor: sunucudan açılınca API ve veritabanı, GitHub Pages'te bellek içi demo.
- `Servisler` isteğe bağlı bildirim kuyruğu ve yapay zekâ istemcisi alıyor; masaüstü değişmeden çalışıyor.

## [0.1.0] - 2026-11-12

İlk ara sürüm (vize). 3-7. haftaların modülleri uçtan uca birlikte çalışıyor.

### Eklendi

- **Kimlik doğrulama (Hafta 5):** Kayıt, giriş, çıkış, rol tabanlı yetki (öğrenci ve yönetici), 30 dakikalık oturum, PBKDF2 parola özeti, hatalı denemede hesap kilidi.
- **Profil ve tercih anketi (Hafta 6):** 5 kategoride 10 soru, her soruda cevap ve önem derecesi, kategori bazında tercih özeti.
- **Uyum skorlama ve eşleştirme (Hafta 7):** Ağırlıklı uyum skoru ve skor önbelleği. Arkadaş bul listesi ve şehir filtresi. İstek gönderme, kabul, ret ve geri çekme. Görünürlük ayarı. E-posta yalnızca karşılıklı kabulden sonra görünür.
- **Yönetim ekranı:** Kullanıcı listesi ve arama.
- **Web sürümü:** Aynı iş katmanıyla çalışan Blazor WebAssembly arayüzü, GitHub Pages'te yayında.
- **Entegrasyon testleri (Hafta 8):** Kayıttan eşleşmeye tam akış, SQLite ve bellek içi veritabanında.
- **Sürüm numarası:** Giriş ekranında görünür.

### Düzeltildi

- Kilitli hesap farklı bir hata mesajı veriyor ve parola kontrolünü atlıyordu. Bu yüzden bir e-postanın kayıtlı olduğu anlaşılabiliyordu. Artık tüm başarısız girişler aynı mesajı veriyor.
- Web sürümünde anket kaydı bellek içi veritabanında çalışmıyordu. Kayıt artık iki veritabanında da aynı kodla ve tek işlemde yapılıyor.
- Anket soruları kategori içinde aynı yöne çevrildi (migration `SoruYonuDuzeltme`).
