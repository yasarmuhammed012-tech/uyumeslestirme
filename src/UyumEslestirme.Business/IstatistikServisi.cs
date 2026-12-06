using System.Globalization;
using System.Text;
using UyumEslestirme.Data;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Business;

// ---- Hafta 12: eslesme istatistikleri ----
// Tum kayitlar yalnizca sayi icerir; ad, e-posta veya kullanici kimligi yoktur.
// Oranlar ve ortalamalar paydasi 0 ise null'dir (ekranda "—", CSV'de bos hucre): "0" yanlis bir bilgi olurdu.

public sealed record KullaniciSayilari(int Toplam, int Ogrenci, int Yonetici, int ProfiliDolu, int AnketiTamam);

// Basarili eslesme = kabul edilen eslesme istegi. KabulOrani = Kabul / (Kabul + Red), yuzde;
// yanit bekleyen istekler henuz sonuclanmadigi icin paydaya girmez.
public sealed record EslesmeSayilari(int Gonderilen, int Kabul, int Red, int Bekleyen, double? KabulOrani);

// Uyum yalnizca iki tarafin da anketi tamamsa hesaplanabilir; digerleri Hesaplanamayan'da sayilir.
public sealed record UyumIstatistigi(double? IstekOrtalamasi, double? BasariliOrtalamasi, int HesaplananIstek, int HesaplanamayanIstek);

// [Alt, Ust) araligi; son aralik 100'u da kapsar. KabulOrani: bu araliktaki yanitlanmis isteklerde kabul yuzdesi.
public sealed record UyumAraligi(int Alt, int Ust, int Istek, int Kabul, int Red, double? KabulOrani)
{
    public string Etiket => $"%{Alt}-{Ust}";
}

// Istekler gonderildikleri haftaya gore sayilir; Kabul, o hafta gonderilip sonradan kabul edilenlerdir
// (veritabaninda kabul tarihi tutulmaz).
public sealed record HaftalikEslesme(DateOnly HaftaBasi, int Istek, int Kabul);

// BasvuruKabulOrani = Kabul / (Kabul + Red): ilan sahibinin karar verdigi basvurular. Geri cekilen ve
// "ilan kapandi" ile sonuclanan basvurular sahibin karari olmadigi icin paydaya girmez.
public sealed record IlanSayilari(int Toplam, int Aktif, int Basvuru, int Kabul, int Red, int Bekleyen, int GeriCekildi, int IlanKapandi, double? BasvuruKabulOrani);

public sealed record IstatistikOzeti(
    DateTime Olusturma,
    KullaniciSayilari Kullanicilar,
    EslesmeSayilari Eslesmeler,
    UyumIstatistigi Uyum,
    List<UyumAraligi> UyumDagilimi,
    List<HaftalikEslesme> Haftalik,
    IlanSayilari Ilanlar);

// Uyum skoru hesaplanmis (veya hesaplanamamis) bir eslesme istegi: hesaplarin girdisi.
public sealed record IstekVerisi(EslesmeDurumu Durum, DateTime Tarih, double? Uyum);

public sealed class IstatistikServisi(
    IstatistikDeposu depo,
    UyumServisi uyum,
    OturumYoneticisi oturum,
    TimeProvider saat)
{
    public const int AralikGenisligi = 20;
    public const int HaftaSayisi = 12;

    // Yalnizca yonetici. Ogrenci veya girissiz kullanici YetkisizErisimHatasi alir (API'de 403/401).
    public IstatistikOzeti Hesapla()
    {
        oturum.RolGerekli(Rol.Yonetici);

        var sorular = uyum.Sorular();
        var cevaplar = depo.TumCevaplar();
        IReadOnlyDictionary<int, AnketCevabi> Cevap(int id) => cevaplar.TryGetValue(id, out var c) ? c : new Dictionary<int, AnketCevabi>();
        bool Tamam(int id) => sorular.Count > 0 && UyumHesaplayici.TamamMi(sorular, Cevap(id));

        var kullanicilar = depo.Kullanicilar();
        var ogrenciler = kullanicilar.Where(k => k.Rol == Rol.Ogrenci).ToList();
        var kullaniciSayilari = new KullaniciSayilari(
            kullanicilar.Count,
            ogrenciler.Count,
            kullanicilar.Count(k => k.Rol == Rol.Yonetici),
            ogrenciler.Count(k => k.ProfilVar),
            ogrenciler.Count(k => Tamam(k.Id)));

        // Uyum, eslesme ekranlariyla ayni servisten (ayni formul ve onbellek) gelir.
        var istekler = depo.Eslesmeler()
            .Select(e => new IstekVerisi(e.Durum, e.Tarih, uyum.Skor(sorular, e.GonderenId, Cevap(e.GonderenId), e.AliciId, Cevap(e.AliciId))))
            .ToList();

        var basvurular = depo.BasvuruDurumlari();
        var (ilanToplam, ilanAktif) = depo.IlanSayilari();

        return new IstatistikOzeti(
            saat.GetUtcNow().UtcDateTime,
            kullaniciSayilari,
            EslesmeSay(istekler),
            UyumHesapla(istekler),
            Dagilim(istekler),
            Haftalik(istekler, DateOnly.FromDateTime(saat.GetUtcNow().UtcDateTime)),
            IlanSay(ilanToplam, ilanAktif, basvurular));
    }

    public byte[] CsvOlustur() => Csv(Hesapla());

    // ---- Hesaplar (veritabanindan bagimsiz, birim testleriyle sinanir) ----

    // Payda 0 ise null: "hic istek yok" ile "hic kabul yok" ayni sey degildir.
    public static double? Oran(int pay, int payda) =>
        payda <= 0 ? null : Math.Round(100.0 * pay / payda, 1);

    public static double? Ortalama(IEnumerable<double> degerler)
    {
        var liste = degerler.ToList();
        return liste.Count == 0 ? null : Math.Round(liste.Average(), 1);
    }

    public static EslesmeSayilari EslesmeSay(IReadOnlyCollection<IstekVerisi> istekler)
    {
        var kabul = istekler.Count(i => i.Durum == EslesmeDurumu.Kabul);
        var red = istekler.Count(i => i.Durum == EslesmeDurumu.Red);
        return new EslesmeSayilari(istekler.Count, kabul, red, istekler.Count(i => i.Durum == EslesmeDurumu.Beklemede), Oran(kabul, kabul + red));
    }

    public static UyumIstatistigi UyumHesapla(IReadOnlyCollection<IstekVerisi> istekler)
    {
        var hesaplanan = istekler.Where(i => i.Uyum is not null).ToList();
        return new UyumIstatistigi(
            Ortalama(hesaplanan.Select(i => i.Uyum!.Value)),
            Ortalama(hesaplanan.Where(i => i.Durum == EslesmeDurumu.Kabul).Select(i => i.Uyum!.Value)),
            hesaplanan.Count,
            istekler.Count - hesaplanan.Count);
    }

    // Bes esit aralik: [0,20), [20,40), [40,60), [60,80), [80,100]. Bos araliklar da listede kalir (0): grafikte
    // eksik cubuk dagilimi oldugundan farkli gosterirdi. Uyumu hesaplanamayan istekler dagilima girmez.
    public static List<UyumAraligi> Dagilim(IReadOnlyCollection<IstekVerisi> istekler)
    {
        var sonuc = new List<UyumAraligi>();
        for (var alt = 0; alt < 100; alt += AralikGenisligi)
        {
            var ust = alt + AralikGenisligi;
            var icindekiler = istekler.Where(i => i.Uyum is { } u && AralikIcinde(u, alt, ust)).ToList();
            var kabul = icindekiler.Count(i => i.Durum == EslesmeDurumu.Kabul);
            var red = icindekiler.Count(i => i.Durum == EslesmeDurumu.Red);
            sonuc.Add(new UyumAraligi(alt, ust, icindekiler.Count, kabul, red, Oran(kabul, kabul + red)));
        }
        return sonuc;
    }

    private static bool AralikIcinde(double uyum, int alt, int ust)
    {
        var u = Math.Clamp(uyum, 0, 100);
        return u >= alt && (u < ust || (ust >= 100 && u <= 100));
    }

    // Son HaftaSayisi hafta (pazartesi baslangicli, UTC), bugunun haftasi dahil. Istek olmayan haftalar 0 ile
    // yer alir: atlanirsa cizgi grafikte zaman ekseni sikisir ve egim yaniltici olur.
    public static List<HaftalikEslesme> Haftalik(IReadOnlyCollection<IstekVerisi> istekler, DateOnly bugun)
    {
        var buHafta = HaftaBasi(bugun);
        var sayac = istekler
            .GroupBy(i => HaftaBasi(DateOnly.FromDateTime(i.Tarih)))
            .ToDictionary(g => g.Key, g => (Istek: g.Count(), Kabul: g.Count(i => i.Durum == EslesmeDurumu.Kabul)));
        return Enumerable.Range(0, HaftaSayisi)
            .Select(n => buHafta.AddDays(-7 * (HaftaSayisi - 1 - n)))
            .Select(h => sayac.TryGetValue(h, out var s) ? new HaftalikEslesme(h, s.Istek, s.Kabul) : new HaftalikEslesme(h, 0, 0))
            .ToList();
    }

    public static DateOnly HaftaBasi(DateOnly gun) => gun.AddDays(-(((int)gun.DayOfWeek + 6) % 7));

    public static IlanSayilari IlanSay(int toplam, int aktif, IReadOnlyDictionary<BasvuruDurumu, int> durumlar)
    {
        int Say(BasvuruDurumu d) => durumlar.TryGetValue(d, out var s) ? s : 0;
        var kabul = Say(BasvuruDurumu.Kabul);
        var red = Say(BasvuruDurumu.Red);
        return new IlanSayilari(toplam, aktif, durumlar.Values.Sum(), kabul, red, Say(BasvuruDurumu.Beklemede),
            Say(BasvuruDurumu.GeriCekildi), Say(BasvuruDurumu.IlanKapandi), Oran(kabul, kabul + red));
    }

    // ---- CSV ----
    // UTF-8 + BOM (Excel BOM gormezse Turkce harfleri bozar), ayirac ";" ve ondalik virgul: Turkce Excel
    // varsayilan liste ayiraci ";" oldugu icin dosya cift tiklayinca dogru sutunlara ayrilir.
    public static byte[] Csv(IstatistikOzeti o)
    {
        var s = new StringBuilder();
        void Satir(params string[] alanlar) => s.Append(string.Join(';', alanlar.Select(Kacis))).Append("\r\n");
        void Deger(string bolum, string metrik, object? deger) => Satir(bolum, metrik, Bicim(deger));

        Satir("Bölüm", "Metrik", "Değer");
        Deger("Genel", "Oluşturma zamanı (UTC)", o.Olusturma.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));

        Deger("Kullanıcılar", "Toplam kullanıcı", o.Kullanicilar.Toplam);
        Deger("Kullanıcılar", "Öğrenci", o.Kullanicilar.Ogrenci);
        Deger("Kullanıcılar", "Yönetici", o.Kullanicilar.Yonetici);
        Deger("Kullanıcılar", "Profili dolu öğrenci", o.Kullanicilar.ProfiliDolu);
        Deger("Kullanıcılar", "Anketi tamam öğrenci", o.Kullanicilar.AnketiTamam);

        Deger("Eşleşme", "Gönderilen istek", o.Eslesmeler.Gonderilen);
        Deger("Eşleşme", "Kabul (başarılı eşleşme)", o.Eslesmeler.Kabul);
        Deger("Eşleşme", "Ret", o.Eslesmeler.Red);
        Deger("Eşleşme", "Yanıt bekleyen", o.Eslesmeler.Bekleyen);
        Deger("Eşleşme", "Kabul oranı (%)", o.Eslesmeler.KabulOrani);

        Deger("Uyum", "Ortalama uyum, tüm istekler (%)", o.Uyum.IstekOrtalamasi);
        Deger("Uyum", "Ortalama uyum, başarılı eşleşmeler (%)", o.Uyum.BasariliOrtalamasi);
        Deger("Uyum", "Uyumu hesaplanan istek", o.Uyum.HesaplananIstek);
        Deger("Uyum", "Uyumu hesaplanamayan istek (anket eksik)", o.Uyum.HesaplanamayanIstek);

        foreach (var a in o.UyumDagilimi)
        {
            Deger("Uyum dağılımı", $"{a.Etiket} istek", a.Istek);
            Deger("Uyum dağılımı", $"{a.Etiket} kabul", a.Kabul);
            Deger("Uyum dağılımı", $"{a.Etiket} kabul oranı (%)", a.KabulOrani);
        }

        foreach (var h in o.Haftalik)
        {
            var hafta = h.HaftaBasi.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Deger("Haftalık", $"{hafta} haftası istek", h.Istek);
            Deger("Haftalık", $"{hafta} haftası kabul", h.Kabul);
        }

        Deger("İlan", "Toplam ilan", o.Ilanlar.Toplam);
        Deger("İlan", "Açık ilan", o.Ilanlar.Aktif);
        Deger("İlan", "Başvuru", o.Ilanlar.Basvuru);
        Deger("İlan", "Kabul edilen başvuru", o.Ilanlar.Kabul);
        Deger("İlan", "Reddedilen başvuru", o.Ilanlar.Red);
        Deger("İlan", "Yanıt bekleyen başvuru", o.Ilanlar.Bekleyen);
        Deger("İlan", "Geri çekilen başvuru", o.Ilanlar.GeriCekildi);
        Deger("İlan", "İlan kapandığı için sonuçlanan başvuru", o.Ilanlar.IlanKapandi);
        Deger("İlan", "Başvuru kabul oranı (%)", o.Ilanlar.BasvuruKabulOrani);

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(s.ToString())];
    }

    public static string CsvDosyaAdi(DateTime zaman) => $"uyum-istatistikleri-{zaman:yyyy-MM-dd}.csv";

    // Ondalik ayraci virgul; hesaplanamayan deger bos hucre.
    private static string Bicim(object? deger) => deger switch
    {
        null => "",
        double d => d.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ','),
        int i => i.ToString(CultureInfo.InvariantCulture),
        _ => Convert.ToString(deger, CultureInfo.InvariantCulture) ?? "",
    };

    // RFC 4180: ayirac, tirnak veya satir sonu iceren alan tirnak icine alinir, icindeki tirnak ikilenir.
    private static string Kacis(string alan) =>
        alan.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? $"\"{alan.Replace("\"", "\"\"")}\"" : alan;

    // Grafik y ekseni (web ve masaustu ayni olcegi kullanir): her zaman 0'dan baslar, cunku kesik eksen
    // kucuk farklari buyuk gosterip yaniltir. Ust sinir ve adim 1, 2, 5 x 10^n "yuvarlak" sayilardir;
    // degerler adet oldugu icin adim en az 1'dir.
    public static (int Ust, int Adim) EksenOlcegi(int enBuyuk, int hedefCizgi = 5)
    {
        if (enBuyuk <= 0)
            return (1, 1);
        var kaba = (double)enBuyuk / hedefCizgi;
        var us = Math.Pow(10, Math.Floor(Math.Log10(kaba)));
        var adim = new[] { 1, 2, 5, 10 }.Select(k => k * us).First(a => a >= kaba - 1e-9);
        var tamAdim = Math.Max(1, (int)Math.Ceiling(adim - 1e-9));
        return ((int)Math.Ceiling((double)enBuyuk / tamAdim) * tamAdim, tamAdim);
    }

    // Ekranda gosterim: null -> "—".
    public static string YuzdeMetni(double? yuzde) =>
        yuzde is { } y ? "%" + y.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') : "—";
}
