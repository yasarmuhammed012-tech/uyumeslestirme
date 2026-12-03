using UyumEslestirme.Data;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Business;

// ---- Hafta 11: ilan (oda/ev) modulu sozlesmeleri ----

public sealed record IlanGirdisi(string Baslik, string Aciklama, string Sehir, decimal AylikKira, OdaTipi OdaTipi);

// Bos alanlar suzme yapmaz.
public sealed record IlanAramasi(string? Sehir = null, decimal? EnAzKira = null, decimal? EnFazlaKira = null, OdaTipi? OdaTipi = null);

// Arama ve "Ilanlarim" listesinde bir ilan. Benim: ilan oturumdaki kullanicinin.
// Basvurum*: kullanicinin bu ilana basvurusu (yoksa null). BekleyenBasvuru yalnizca kendi ilanlarinda dolar.
// SahipEposta yalnizca basvurusu kabul edilen kisiye gosterilir (eslesmedeki gizlilik kurali gibi).
public sealed record IlanOzeti(
    int Id,
    string Baslik,
    string Aciklama,
    string Sehir,
    decimal AylikKira,
    OdaTipi OdaTipi,
    bool Aktif,
    DateTime Tarih,
    string SahipAdi,
    bool Benim,
    int? BasvurumId,
    BasvuruDurumu? BasvurumDurumu,
    int BekleyenBasvuru,
    string? SahipEposta);

public sealed record BasvuruIstegi(string? Mesaj);

// Gelen basvuruda Kisi = basvuran, gidende Kisi = ilan sahibi.
// Eposta yalnizca basvuru kabul edildiyse dolar.
public sealed record BasvuruOzeti(
    int Id,
    int IlanId,
    string IlanBasligi,
    string Sehir,
    decimal AylikKira,
    bool IlanAktif,
    int KisiId,
    string KisiAdi,
    string? Bolum,
    double? UyumYuzdesi,
    string? Mesaj,
    BasvuruDurumu Durum,
    string? Eposta,
    DateTime Tarih);

public sealed record BasvuruListeleri(List<BasvuruOzeti> Gelenler, List<BasvuruOzeti> Gidenler);

public sealed record IlanOlusturmaYaniti(int Id);

// Ilan olusturma, duzenleme, kapatma, arama ve basvuru akisi. Tum kurallar (sahiplik, dogrulama,
// basvuru sinirlari) burada; masaustu, web demosu ve API ayni kodu kullanir.
public sealed class IlanServisi(
    IlanDeposu ilanlar,
    IlanBasvuruDeposu basvurular,
    Depo<Profil> profiller,
    UyumServisi uyum,
    BildirimServisi bildirim,
    OturumYoneticisi oturum,
    TimeProvider saat)
{
    public const int AsgariBaslik = 5;
    public const int AzamiBaslik = 120;
    public const int AsgariAciklama = 20;
    public const int AzamiAciklama = 1000;
    public const int AzamiBasvuruMesaji = 500;
    public const decimal AzamiKira = 100_000m;
    public const int AzamiAktifIlan = 5;
    public const int AzamiBekleyenBasvuru = 10;
    public const int AramaAdedi = 100;

    // ---- Ilan: olustur, duzenle, kapat ----

    public int Olustur(IlanGirdisi girdi)
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var (baslik, aciklama, sehir, kira) = Dogrula(girdi);
        if (ilanlar.AktifIlanSayisi(oturum.KullaniciId) >= AzamiAktifIlan)
            throw new IsKuraliHatasi($"Aynı anda en fazla {AzamiAktifIlan} açık ilanınız olabilir. Önce eski ilanlarınızı kapatın.");

        var ilan = ilanlar.Ekle(new Ilan
        {
            SahipId = oturum.KullaniciId,
            Baslik = baslik,
            Aciklama = aciklama,
            Sehir = sehir,
            AylikKira = kira,
            OdaTipi = girdi.OdaTipi,
            Aktif = true,
            OlusturmaTarihi = saat.GetUtcNow().UtcDateTime,
        });
        return ilan.Id;
    }

    public void Guncelle(int ilanId, IlanGirdisi girdi)
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var ilan = SahibiOlunanIlan(ilanId);
        if (!ilan.Aktif)
            throw new IsKuraliHatasi("Kapatılmış ilan düzenlenemez.");
        var (baslik, aciklama, sehir, kira) = Dogrula(girdi);

        ilan.Baslik = baslik;
        ilan.Aciklama = aciklama;
        ilan.Sehir = sehir;
        ilan.AylikKira = kira;
        ilan.OdaTipi = girdi.OdaTipi;
        ilan.GuncellemeTarihi = saat.GetUtcNow().UtcDateTime;
        ilanlar.Guncelle(ilan);
    }

    // Kapatilan ilan aramada gorunmez ve yeni basvuru alamaz. Yanit bekleyen basvurular
    // "ilan kapandi" olarak sonuclanir ve basvuranlara bildirilir. Kapatma geri alinamaz.
    public void Kapat(int ilanId)
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var ilan = SahibiOlunanIlan(ilanId);
        if (!ilan.Aktif)
            throw new IsKuraliHatasi("Bu ilan zaten kapatılmış.");

        foreach (var basvuranId in ilanlar.Kapat(ilan, saat.GetUtcNow().UtcDateTime))
            bildirim.Olustur(basvuranId, BildirimTuru.BasvuruYaniti, $"Başvurduğunuz \"{ilan.Baslik}\" ilanı kapatıldı.");
    }

    // Olmayan ve baskasina ait ilan icin ayni hata: yalnizca sahibi degistirebilir.
    private Ilan SahibiOlunanIlan(int ilanId)
    {
        var ilan = ilanlar.Bul(ilanId);
        if (ilan is null || ilan.SahipId != oturum.KullaniciId)
            throw new YetkisizErisimHatasi("Bu ilan üzerinde işlem yapma yetkiniz yok.");
        return ilan;
    }

    private static (string Baslik, string Aciklama, string Sehir, decimal Kira) Dogrula(IlanGirdisi girdi)
    {
        var baslik = (girdi.Baslik ?? "").Trim();
        var aciklama = (girdi.Aciklama ?? "").Trim();
        var sehir = (girdi.Sehir ?? "").Trim();

        if (baslik.Length is < AsgariBaslik or > AzamiBaslik)
            throw new IsKuraliHatasi($"Başlık {AsgariBaslik}-{AzamiBaslik} karakter olmalıdır.");
        if (aciklama.Length is < AsgariAciklama or > AzamiAciklama)
            throw new IsKuraliHatasi($"Açıklama {AsgariAciklama}-{AzamiAciklama} karakter olmalıdır.");
        if (sehir.Length is < 2 or > 60)
            throw new IsKuraliHatasi("Şehir 2-60 karakter olmalıdır.");
        if (girdi.AylikKira <= 0 || girdi.AylikKira > AzamiKira)
            throw new IsKuraliHatasi($"Aylık kira 0'dan büyük ve en fazla {AzamiKira:0} TL olmalıdır.");
        if (decimal.Round(girdi.AylikKira, 2) != girdi.AylikKira)
            throw new IsKuraliHatasi("Aylık kira en fazla 2 ondalık basamak içerebilir.");
        if (!Enum.IsDefined(girdi.OdaTipi))
            throw new IsKuraliHatasi("Geçerli bir oda tipi seçin.");
        return (baslik, aciklama, sehir, girdi.AylikKira);
    }

    // ---- Arama ve listeleme ----

    // Aktif ilanlar; sehir (Turkce harfe duyarsiz), kira araligi ve oda tipine gore suzulur. Kendi ilanlari da
    // listede gorunur (Benim = true) ama basvuru dugmesi cikmaz.
    public List<IlanOzeti> Ara(IlanAramasi arama)
    {
        oturum.GirisGerekli();
        if (arama.EnAzKira < 0 || arama.EnFazlaKira < 0)
            throw new IsKuraliHatasi("Kira sınırları negatif olamaz.");
        if (arama.EnAzKira > arama.EnFazlaKira)
            throw new IsKuraliHatasi("En az kira, en fazla kiradan büyük olamaz.");
        if (arama.OdaTipi is { } tip && !Enum.IsDefined(tip))
            throw new IsKuraliHatasi("Geçerli bir oda tipi seçin.");

        var sehir = string.IsNullOrWhiteSpace(arama.Sehir) ? null : SehirAnahtari(arama.Sehir);
        var basvurularim = basvurular.BasvurduguIlanlar(oturum.KullaniciId);
        var bekleyen = basvurular.BekleyenSayilari(oturum.KullaniciId);

        return ilanlar.AktifIlanlar(arama.OdaTipi)
            .Where(i => sehir is null || SehirAnahtari(i.Sehir) == sehir)
            .Where(i => arama.EnAzKira is null || i.AylikKira >= arama.EnAzKira)
            .Where(i => arama.EnFazlaKira is null || i.AylikKira <= arama.EnFazlaKira)
            .Take(AramaAdedi)
            .Select(i => Ozet(i, basvurularim, bekleyen))
            .ToList();
    }

    // Arama kutusundaki sehir listesi: aktif ilanlardaki sehirler, yazim farki olanlar tek kez.
    public List<string> Sehirler()
    {
        oturum.GirisGerekli();
        return ilanlar.AktifSehirler()
            .GroupBy(SehirAnahtari)
            .Select(g => g.First())
            .Order(StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture, ignoreCase: true))
            .ToList();
    }

    // Kendi ilanlari (kapali olanlar dahil), her birinde yanit bekleyen basvuru sayisi.
    public List<IlanOzeti> Ilanlarim()
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var bekleyen = basvurular.BekleyenSayilari(oturum.KullaniciId);
        return ilanlar.SahibinIlanlari(oturum.KullaniciId)
            .Select(i => Ozet(i, [], bekleyen))
            .ToList();
    }

    // Tek ilan: aktifse herkes, kapaliysa yalnizca sahibi ve basvurmus olanlar gorebilir.
    public IlanOzeti Getir(int ilanId)
    {
        oturum.GirisGerekli();
        var ilan = ilanlar.SahibiyleBul(ilanId);
        var basvurum = basvurular.Basvurusu(ilanId, oturum.KullaniciId);
        if (ilan is null || (!ilan.Aktif && ilan.SahipId != oturum.KullaniciId && basvurum is null))
            throw new IsKuraliHatasi("İlan bulunamadı.");
        var basvurularim = basvurum is null ? new Dictionary<int, IlanBasvurusu>() : new() { [ilanId] = basvurum };
        return Ozet(ilan, basvurularim, basvurular.BekleyenSayilari(oturum.KullaniciId));
    }

    private IlanOzeti Ozet(Ilan i, Dictionary<int, IlanBasvurusu> basvurularim, Dictionary<int, int> bekleyen)
    {
        var benim = i.SahipId == oturum.KullaniciId;
        basvurularim.TryGetValue(i.Id, out var b);
        return new IlanOzeti(
            i.Id,
            i.Baslik,
            i.Aciklama,
            i.Sehir,
            i.AylikKira,
            i.OdaTipi,
            i.Aktif,
            i.OlusturmaTarihi,
            i.Sahip?.AdSoyad ?? "",
            benim,
            b?.Id,
            b?.Durum,
            benim ? bekleyen.GetValueOrDefault(i.Id) : 0,
            b?.Durum == BasvuruDurumu.Kabul ? i.Sahip?.Eposta : null);
    }

    // "İstanbul", "istanbul", " ISTANBUL " ayni sehir sayilir. I, ı, İ ve i ayni harf kabul edilir:
    // Turkce olmayan klavyeyle "ISTANBUL" yazan da bulur; yalnizca bu harfle ayrilan iki il adi yoktur.
    // Donusum kulturden bagimsizdir: tarayicidaki (Blazor) surumde Turkce kultur verisi bulunmayabilir.
    public static string SehirAnahtari(string sehir) =>
        string.Concat(sehir.Trim().Select(c => c switch
        {
            'I' or 'ı' or 'İ' => 'i',
            _ => char.ToLowerInvariant(c),
        }));

    // ---- Basvuru: gonder, yanitla, geri cek ----

    public int Basvur(int ilanId, string? mesaj)
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var ben = oturum.KullaniciId;
        mesaj = string.IsNullOrWhiteSpace(mesaj) ? null : mesaj.Trim();
        if (mesaj?.Length > AzamiBasvuruMesaji)
            throw new IsKuraliHatasi($"Başvuru mesajı en fazla {AzamiBasvuruMesaji} karakter olabilir.");

        var ilan = ilanlar.SahibiyleBul(ilanId);
        if (ilan is null)
            throw new IsKuraliHatasi("İlan bulunamadı.");
        if (ilan.SahipId == ben)
            throw new IsKuraliHatasi("Kendi ilanınıza başvuramazsınız.");
        if (!ilan.Aktif)
            throw new IsKuraliHatasi("Bu ilan kapatılmış, başvuru alınmıyor.");
        if (basvurular.Basvurusu(ilanId, ben) is not null)
            throw new IsKuraliHatasi("Bu ilana zaten başvurdunuz. Her ilana bir kez başvurulabilir.");
        // Ilan sahibi basvuranin bolumunu ve uyumunu gorerek karar verir.
        if (profiller.Bul(ben) is null)
            throw new IsKuraliHatasi("Başvurmak için önce profilinizi oluşturun.");
        if (basvurular.BekleyenSayisi(ben) >= AzamiBekleyenBasvuru)
            throw new IsKuraliHatasi($"Yanıt bekleyen en fazla {AzamiBekleyenBasvuru} başvurunuz olabilir. Önce bazılarını geri çekin.");

        var basvuru = basvurular.Ekle(new IlanBasvurusu
        {
            IlanId = ilanId,
            BasvuranId = ben,
            Mesaj = mesaj,
            Durum = BasvuruDurumu.Beklemede,
            OlusturmaTarihi = saat.GetUtcNow().UtcDateTime,
        });

        // Tetikleyici: basvuru kaydedildikten sonra ilan sahibine bildirim.
        bildirim.Olustur(ilan.SahipId, BildirimTuru.IlanBasvurusu, $"{oturum.AdSoyad} \"{ilan.Baslik}\" ilanınıza başvurdu.");
        return basvuru.Id;
    }

    // Yalnizca ilanin sahibi, yanit bekleyen basvuruyu kabul veya ret edebilir. Iki durumda da basvurana bildirim gider.
    public void Yanitla(int basvuruId, bool kabul)
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var basvuru = basvurular.IlaniylaBul(basvuruId);
        if (basvuru?.Ilan is null || basvuru.Ilan.SahipId != oturum.KullaniciId)
            throw new YetkisizErisimHatasi("Bu başvuruyu yanıtlama yetkiniz yok.");
        if (basvuru.Durum != BasvuruDurumu.Beklemede)
            throw new IsKuraliHatasi(basvuru.Durum == BasvuruDurumu.GeriCekildi
                ? "Bu başvuru geri çekilmiş."
                : "Bu başvuru zaten sonuçlanmış.");

        basvuru.Durum = kabul ? BasvuruDurumu.Kabul : BasvuruDurumu.Red;
        basvuru.YanitTarihi = saat.GetUtcNow().UtcDateTime;
        basvurular.Kaydet();

        bildirim.Olustur(basvuru.BasvuranId, BildirimTuru.BasvuruYaniti, kabul
            ? $"\"{basvuru.Ilan.Baslik}\" ilanına başvurunuz kabul edildi. İletişim bilgisi Başvurularım bölümünde."
            : $"\"{basvuru.Ilan.Baslik}\" ilanına başvurunuz kabul edilmedi.");
    }

    // Yalnizca basvuran, yanit bekleyen basvurusunu geri cekebilir. Kayit silinmez (tek basvuru kurali):
    // geri cekilen ilana yeniden basvurulamaz.
    public void GeriCek(int basvuruId)
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var basvuru = basvurular.IlaniylaBul(basvuruId);
        if (basvuru is null || basvuru.BasvuranId != oturum.KullaniciId)
            throw new YetkisizErisimHatasi("Bu başvuru üzerinde işlem yapma yetkiniz yok.");
        if (basvuru.Durum != BasvuruDurumu.Beklemede)
            throw new IsKuraliHatasi("Yalnızca yanıt bekleyen başvurular geri çekilebilir.");

        basvuru.Durum = BasvuruDurumu.GeriCekildi;
        basvuru.YanitTarihi = saat.GetUtcNow().UtcDateTime;
        basvurular.Kaydet();
    }

    // Gelenler: kendi ilanlarima yapilan basvurular (istege bagli tek ilan). Gidenler: benim basvurularim.
    public BasvuruListeleri Basvurular(int? ilanId = null)
    {
        oturum.RolGerekli(Rol.Ogrenci);
        var ben = oturum.KullaniciId;
        if (ilanId is { } id)
            SahibiOlunanIlan(id);

        var gelenler = basvurular.Gelenler(ben, ilanId).Select(b => new BasvuruOzeti(
            b.Id,
            b.IlanId,
            b.Ilan!.Baslik,
            b.Ilan.Sehir,
            b.Ilan.AylikKira,
            b.Ilan.Aktif,
            b.BasvuranId,
            b.Basvuran!.AdSoyad,
            b.Basvuran.Profil?.Bolum,
            uyum.Skor(ben, b.BasvuranId),
            b.Mesaj,
            b.Durum,
            b.Durum == BasvuruDurumu.Kabul ? b.Basvuran.Eposta : null,
            b.OlusturmaTarihi)).ToList();

        List<BasvuruOzeti> gidenler = ilanId is not null ? [] : basvurular.Gidenler(ben).Select(b => new BasvuruOzeti(
            b.Id,
            b.IlanId,
            b.Ilan!.Baslik,
            b.Ilan.Sehir,
            b.Ilan.AylikKira,
            b.Ilan.Aktif,
            b.Ilan.SahipId,
            b.Ilan.Sahip!.AdSoyad,
            null,
            uyum.Skor(ben, b.Ilan.SahipId),
            b.Mesaj,
            b.Durum,
            b.Durum == BasvuruDurumu.Kabul ? b.Ilan.Sahip.Eposta : null,
            b.OlusturmaTarihi)).ToList();

        return new BasvuruListeleri(gelenler, gidenler);
    }

    // 4250 -> "4.250 TL", 4250.5 -> "4.250,50 TL". Kulturden bagimsiz: tarayicida Turkce kultur verisi olmayabilir.
    public static string KiraMetni(decimal kira)
    {
        var metin = kira.ToString(kira == decimal.Truncate(kira) ? "#,0" : "#,0.00", System.Globalization.CultureInfo.InvariantCulture);
        return string.Concat(metin.Select(c => c switch { ',' => '.', '.' => ',', _ => c })) + " TL";
    }

    public static string OdaTipiAdi(OdaTipi tip) => tip switch
    {
        OdaTipi.TekKisilikOda => "Tek kişilik oda",
        OdaTipi.PaylasimliOda => "Paylaşımlı oda",
        OdaTipi.Studyo => "Stüdyo (1+0)",
        OdaTipi.TumEv => "Ev / daire",
        _ => tip.ToString(),
    };

    public static string DurumAdi(BasvuruDurumu durum) => durum switch
    {
        BasvuruDurumu.Beklemede => "Yanıt bekleniyor",
        BasvuruDurumu.Kabul => "Kabul edildi",
        BasvuruDurumu.Red => "Kabul edilmedi",
        BasvuruDurumu.GeriCekildi => "Geri çekildi",
        BasvuruDurumu.IlanKapandi => "İlan kapandı",
        _ => durum.ToString(),
    };
}
