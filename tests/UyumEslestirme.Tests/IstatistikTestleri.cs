using System.Text;
using System.Text.Json;
using UyumEslestirme.Business;
using UyumEslestirme.Data;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Tests;

// Hafta 12: metrik hesaplari (veritabanindan bagimsiz). Bos veri, eksik veri ve sifira bolme dahil.
public sealed class IstatistikHesapTestleri
{
    private static IstekVerisi I(EslesmeDurumu d, double? uyum = null, DateTime? tarih = null) =>
        new(d, tarih ?? new DateTime(2026, 10, 28, 10, 0, 0, DateTimeKind.Utc), uyum);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 0)]
    [InlineData(0, -1)]
    public void Payda_sifirsa_oran_null_olur(int pay, int payda) => Assert.Null(IstatistikServisi.Oran(pay, payda));

    [Theory]
    [InlineData(1, 3, 33.3)]
    [InlineData(2, 3, 66.7)]
    [InlineData(0, 4, 0.0)]
    [InlineData(4, 4, 100.0)]
    public void Oran_yuzde_olarak_bir_ondalikla_hesaplanir(int pay, int payda, double beklenen) =>
        Assert.Equal(beklenen, IstatistikServisi.Oran(pay, payda));

    [Fact]
    public void Bos_listenin_ortalamasi_null_olur() => Assert.Null(IstatistikServisi.Ortalama([]));

    [Fact]
    public void Hic_istek_yoksa_sayilar_sifir_oranlar_null()
    {
        var e = IstatistikServisi.EslesmeSay([]);
        Assert.Equal(new EslesmeSayilari(0, 0, 0, 0, null), e);

        var u = IstatistikServisi.UyumHesapla([]);
        Assert.Equal(new UyumIstatistigi(null, null, 0, 0), u);

        var d = IstatistikServisi.Dagilim([]);
        Assert.Equal(5, d.Count);
        Assert.All(d, a => Assert.Equal((0, 0, null), (a.Istek, a.Kabul, a.KabulOrani)));
    }

    [Fact]
    public void Yalnizca_bekleyen_istek_varsa_kabul_orani_hesaplanmaz()
    {
        var e = IstatistikServisi.EslesmeSay([I(EslesmeDurumu.Beklemede), I(EslesmeDurumu.Beklemede)]);
        Assert.Equal(2, e.Gonderilen);
        Assert.Equal(2, e.Bekleyen);
        Assert.Null(e.KabulOrani);
    }

    [Fact]
    public void Kabul_orani_yanitlanan_isteklerden_hesaplanir_bekleyenler_paydaya_girmez()
    {
        var e = IstatistikServisi.EslesmeSay([
            I(EslesmeDurumu.Kabul), I(EslesmeDurumu.Kabul), I(EslesmeDurumu.Kabul),
            I(EslesmeDurumu.Red),
            I(EslesmeDurumu.Beklemede), I(EslesmeDurumu.Beklemede)]);
        Assert.Equal(new EslesmeSayilari(6, 3, 1, 2, 75.0), e);
    }

    [Fact]
    public void Uyumu_hesaplanamayan_istek_ortalamaya_girmez_ayrica_sayilir()
    {
        var u = IstatistikServisi.UyumHesapla([
            I(EslesmeDurumu.Kabul, 90), I(EslesmeDurumu.Red, 50), I(EslesmeDurumu.Kabul, 80),
            I(EslesmeDurumu.Kabul, null), I(EslesmeDurumu.Beklemede, null)]);
        Assert.Equal(73.3, u.IstekOrtalamasi);
        Assert.Equal(85.0, u.BasariliOrtalamasi);
        Assert.Equal(3, u.HesaplananIstek);
        Assert.Equal(2, u.HesaplanamayanIstek);
    }

    [Fact]
    public void Hic_uyum_hesaplanamiyorsa_ortalamalar_null()
    {
        var u = IstatistikServisi.UyumHesapla([I(EslesmeDurumu.Kabul), I(EslesmeDurumu.Red)]);
        Assert.Null(u.IstekOrtalamasi);
        Assert.Null(u.BasariliOrtalamasi);
        Assert.Equal(2, u.HesaplanamayanIstek);
    }

    [Theory]
    [InlineData(0, "%0-20")]
    [InlineData(19.99, "%0-20")]
    [InlineData(20, "%20-40")]
    [InlineData(59.5, "%40-60")]
    [InlineData(80, "%80-100")]
    [InlineData(100, "%80-100")]
    public void Dagilim_aralik_sinirlari_alt_dahil_ust_haric_son_aralik_100_dahil(double uyum, string aralik)
    {
        var d = IstatistikServisi.Dagilim([I(EslesmeDurumu.Beklemede, uyum)]);
        Assert.Equal(aralik, Assert.Single(d, a => a.Istek == 1).Etiket);
        Assert.Equal(1, d.Sum(a => a.Istek));
    }

    [Fact]
    public void Dagilim_her_aralikta_kabul_oranini_ayri_hesaplar_bos_aralik_listede_kalir()
    {
        var d = IstatistikServisi.Dagilim([
            I(EslesmeDurumu.Kabul, 85), I(EslesmeDurumu.Kabul, 95), I(EslesmeDurumu.Red, 90),
            I(EslesmeDurumu.Red, 30), I(EslesmeDurumu.Beklemede, 35), I(EslesmeDurumu.Kabul, null)]);

        Assert.Equal(["%0-20", "%20-40", "%40-60", "%60-80", "%80-100"], d.Select(a => a.Etiket));
        Assert.Equal([0, 2, 0, 0, 3], d.Select(a => a.Istek));
        Assert.Equal(66.7, d[4].KabulOrani);
        Assert.Equal(0.0, d[1].KabulOrani);
        Assert.Null(d[0].KabulOrani);
        // Uyumu hesaplanamayan istek dagilimda yok.
        Assert.Equal(5, d.Sum(a => a.Istek));
    }

    [Theory]
    [InlineData("2026-10-26", "2026-10-26")] // pazartesi
    [InlineData("2026-10-28", "2026-10-26")]
    [InlineData("2026-11-01", "2026-10-26")] // pazar
    [InlineData("2027-01-01", "2026-12-28")] // yil gecisi
    public void Hafta_basi_pazartesidir(string gun, string beklenen) =>
        Assert.Equal(DateOnly.Parse(beklenen), IstatistikServisi.HaftaBasi(DateOnly.Parse(gun)));

    [Fact]
    public void Haftalik_seri_12_ardisik_haftadir_bos_haftalar_sifir_eski_istekler_disarida()
    {
        var bugun = new DateOnly(2026, 10, 30);
        DateTime G(string g) => DateTime.Parse(g + "T12:00:00Z").ToUniversalTime();
        var h = IstatistikServisi.Haftalik([
            I(EslesmeDurumu.Kabul, tarih: G("2026-10-27")),
            I(EslesmeDurumu.Red, tarih: G("2026-10-29")),
            I(EslesmeDurumu.Kabul, tarih: G("2026-10-14")),
            I(EslesmeDurumu.Kabul, tarih: G("2026-06-01"))], bugun);

        Assert.Equal(IstatistikServisi.HaftaSayisi, h.Count);
        Assert.Equal(new DateOnly(2026, 10, 26), h[^1].HaftaBasi);
        Assert.All(h.Zip(h.Skip(1)), c => Assert.Equal(7, c.Second.HaftaBasi.DayNumber - c.First.HaftaBasi.DayNumber));
        Assert.Equal((2, 1), (h[^1].Istek, h[^1].Kabul));
        Assert.Equal((0, 0), (h[^2].Istek, h[^2].Kabul));
        Assert.Equal((1, 1), (h[^3].Istek, h[^3].Kabul));
        Assert.Equal(3, h.Sum(x => x.Istek));
    }

    [Fact]
    public void Basvuru_kabul_orani_yalnizca_sahibin_kararlarindan_hesaplanir()
    {
        var i = IstatistikServisi.IlanSay(4, 3, new Dictionary<BasvuruDurumu, int>
        {
            [BasvuruDurumu.Kabul] = 1,
            [BasvuruDurumu.Red] = 3,
            [BasvuruDurumu.GeriCekildi] = 5,
            [BasvuruDurumu.IlanKapandi] = 2,
            [BasvuruDurumu.Beklemede] = 1,
        });
        Assert.Equal(new IlanSayilari(4, 3, 12, 1, 3, 1, 5, 2, 25.0), i);
    }

    [Fact]
    public void Basvuru_yoksa_veya_hic_karar_verilmemisse_oran_null()
    {
        Assert.Null(IstatistikServisi.IlanSay(0, 0, new Dictionary<BasvuruDurumu, int>()).BasvuruKabulOrani);
        Assert.Null(IstatistikServisi.IlanSay(1, 1, new Dictionary<BasvuruDurumu, int> { [BasvuruDurumu.GeriCekildi] = 2 }).BasvuruKabulOrani);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(3, 3, 1)]
    [InlineData(7, 8, 2)]
    [InlineData(23, 25, 5)]
    [InlineData(100, 100, 20)]
    [InlineData(101, 150, 50)]
    public void Eksen_olcegi_sifirdan_baslar_yuvarlak_adimlidir(int enBuyuk, int ust, int adim)
    {
        Assert.Equal((ust, adim), IstatistikServisi.EksenOlcegi(enBuyuk));
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData(75.0, "%75,0")]
    [InlineData(33.3, "%33,3")]
    public void Yuzde_metni_hesaplanamayan_degeri_tire_ile_gosterir(double? yuzde, string beklenen) =>
        Assert.Equal(beklenen, IstatistikServisi.YuzdeMetni(yuzde));
}

// Veritabaniyla: yetki, eksik veri, silinmis kayitlar, kisisel bilgi ve CSV.
public sealed class IstatistikTestleri : IDisposable
{
    private readonly TestOrtami _o = new();
    private readonly int _yonetici;

    public IstatistikTestleri()
    {
        _yonetici = _o.Ogrenci("yonetici", profil: false, rol: Rol.Yonetici);
    }

    public void Dispose() => _o.Dispose();

    private IstatistikOzeti Hesapla()
    {
        _o.GirisYap(_yonetici, Rol.Yonetici);
        return _o.Istatistik.Hesapla();
    }

    private void Istek(int gonderen, int alici, bool? kabul = null)
    {
        _o.GirisYap(gonderen);
        _o.Eslesme.IstekGonder(alici);
        if (kabul is { } k)
        {
            var id = _o.Db.Eslesmeler.Single(e => e.GonderenId == gonderen && e.AliciId == alici).Id;
            _o.GirisYap(alici);
            _o.Eslesme.Yanitla(id, k);
        }
    }

    [Fact]
    public void Ogrenci_ve_girissiz_kullanici_istatistik_goremez()
    {
        var ogrenci = _o.TamOgrenci("ogrenci");
        _o.GirisYap(ogrenci);
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Istatistik.Hesapla());
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Istatistik.CsvOlustur());

        _o.Oturum.Kapat();
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Istatistik.Hesapla());
    }

    [Fact]
    public void Bos_veritabaninda_hata_vermez_oranlar_null()
    {
        var o = Hesapla();
        Assert.Equal(new KullaniciSayilari(1, 0, 1, 0, 0), o.Kullanicilar);
        Assert.Equal(new EslesmeSayilari(0, 0, 0, 0, null), o.Eslesmeler);
        Assert.Null(o.Uyum.IstekOrtalamasi);
        Assert.Null(o.Ilanlar.BasvuruKabulOrani);
        Assert.All(o.UyumDagilimi, a => Assert.Equal(0, a.Istek));
        Assert.All(o.Haftalik, h => Assert.Equal(0, h.Istek));
        Assert.Equal(IstatistikServisi.HaftaSayisi, o.Haftalik.Count);
    }

    [Fact]
    public void Eksik_profil_ve_eksik_anket_sayilari_bozmaz()
    {
        _o.TamOgrenci("tam1");
        _o.TamOgrenci("tam2");
        _o.Ogrenci("profilsiz", profil: false);
        _o.Ogrenci("anketsiz");

        var k = Hesapla().Kullanicilar;
        Assert.Equal(new KullaniciSayilari(5, 4, 1, 3, 2), k);
    }

    [Fact]
    public void Uyum_skoru_eslesme_ekranlariyla_ayni_hesaplanamayan_istek_ayri_sayilir()
    {
        var a = _o.TamOgrenci("a");
        var b = _o.TamOgrenci("b");
        var c = _o.Ogrenci("c", cevap: s => (s.Sira <= 5 ? 1 : 3, 3));
        Istek(a, b, kabul: true);
        Istek(a, c, kabul: false);

        // c anketini sonradan eksik birakir (bir cevabi silinir): istek kalir, uyumu hesaplanamaz.
        var d = _o.TamOgrenci("d");
        Istek(d, a);
        _o.Db.AnketCevaplari.Remove(_o.Db.AnketCevaplari.First(x => x.KullaniciId == d));
        _o.Db.SaveChanges();

        var o = Hesapla();
        Assert.Equal(new EslesmeSayilari(3, 1, 1, 1, 50.0), o.Eslesmeler);
        Assert.Equal(2, o.Uyum.HesaplananIstek);
        Assert.Equal(1, o.Uyum.HesaplanamayanIstek);
        Assert.Equal(100.0, o.Uyum.BasariliOrtalamasi);
        _o.GirisYap(a);
        var acSkor = new UyumServisi(_o.AnketDeposu, new UyumSkoruDeposu(_o.Db), _o.Saat).Skor(a, c)!.Value;
        Assert.Equal(Math.Round((100 + acSkor) / 2, 1), o.Uyum.IstekOrtalamasi);
        Assert.Equal(2, o.UyumDagilimi.Sum(x => x.Istek));
        Assert.Equal(3, o.Haftalik[^1].Istek);
    }

    [Fact]
    public void Silinen_kullanicinin_kayitlari_hesaptan_duser()
    {
        var a = _o.TamOgrenci("a");
        var b = _o.TamOgrenci("b");
        var c = _o.TamOgrenci("c");
        Istek(a, b, kabul: true);
        Istek(c, a, kabul: false);
        _o.GirisYap(c);
        var ilan = _o.Ilan.Olustur(new IlanGirdisi("Kampüse yakın oda", "Eşyalı, faturalar dahil, sessiz ev.", "Bingöl", 3000, OdaTipi.TekKisilikOda));
        _o.GirisYap(a);
        _o.Ilan.Basvur(ilan, null);

        _o.Db.ChangeTracker.Clear();
        _o.Db.Kullanicilar.Remove(_o.Db.Kullanicilar.Single(k => k.Id == c));
        _o.Db.SaveChanges();

        var o = Hesapla();
        Assert.Equal(3, o.Kullanicilar.Toplam);
        Assert.Equal(new EslesmeSayilari(1, 1, 0, 0, 100.0), o.Eslesmeler);
        Assert.Equal((0, 0, 0), (o.Ilanlar.Toplam, o.Ilanlar.Basvuru, o.Ilanlar.Kabul));
        Assert.Null(o.Ilanlar.BasvuruKabulOrani);
    }

    [Fact]
    public void Ilan_ve_basvuru_sayilari_gercek_akistan_hesaplanir()
    {
        var sahip = _o.TamOgrenci("sahip");
        var x = _o.TamOgrenci("x");
        var y = _o.TamOgrenci("y");
        var z = _o.TamOgrenci("z");
        _o.GirisYap(sahip);
        var ilan1 = _o.Ilan.Olustur(new IlanGirdisi("Kampüse yakın oda", "Eşyalı, faturalar dahil, sessiz ev.", "Bingöl", 3000, OdaTipi.TekKisilikOda));
        var ilan2 = _o.Ilan.Olustur(new IlanGirdisi("Merkezde paylaşımlı oda", "Eşyalı, faturalar dahil, sessiz ev.", "Bingöl", 2000, OdaTipi.PaylasimliOda));
        int Basvur(int kim, int ilan) { _o.GirisYap(kim); return _o.Ilan.Basvur(ilan, null); }
        var bx = Basvur(x, ilan1);
        var by = Basvur(y, ilan1);
        Basvur(z, ilan1);
        var bz2 = Basvur(z, ilan2);
        _o.Ilan.GeriCek(bz2);
        _o.GirisYap(sahip);
        _o.Ilan.Yanitla(bx, true);
        _o.Ilan.Yanitla(by, false);
        _o.Ilan.Kapat(ilan1);

        var i = Hesapla().Ilanlar;
        Assert.Equal(new IlanSayilari(2, 1, 4, 1, 1, 0, 1, 1, 50.0), i);
    }

    [Fact]
    public void Istatistiklerde_ad_eposta_veya_kullanici_kimligi_yok()
    {
        // Ornek veri (20 ogrenci, eslesme ve ilanlar) yalnizca bos veritabanina eklenir: ayri ortam.
        using var t = new TestOrtami();
        VeriTohumlayici.Tohumla(t.Db, "h", "h", t.Saat.GetUtcNow().UtcDateTime);
        t.GirisYap(t.Db.Kullanicilar.Single(k => k.Rol == Rol.Yonetici).Id, Rol.Yonetici);
        var o = t.Istatistik.Hesapla();
        var json = JsonSerializer.Serialize(o);
        var csv = Encoding.UTF8.GetString(t.Istatistik.CsvOlustur());

        Assert.Equal(21, o.Kullanicilar.Toplam);
        Assert.Equal(2, o.Eslesmeler.Gonderilen);
        Assert.Equal(5, o.Ilanlar.Toplam);
        foreach (var k in t.Db.Kullanicilar.ToList())
        {
            Assert.DoesNotContain(k.Eposta, json);
            Assert.DoesNotContain(k.AdSoyad, json);
            Assert.DoesNotContain(k.Eposta, csv);
            Assert.DoesNotContain(k.AdSoyad, csv);
        }
        Assert.DoesNotContain("\"Id\"", json);
    }

    [Fact]
    public void Csv_BOM_noktali_virgul_ondalik_virgul_ve_Turkce_karakterlerle_uretilir()
    {
        var a = _o.TamOgrenci("a");
        var b = _o.TamOgrenci("b");
        var c = _o.TamOgrenci("c");
        var d = _o.TamOgrenci("d");
        Istek(a, b, kabul: true);
        Istek(a, c, kabul: true);
        Istek(a, d, kabul: false);

        _o.GirisYap(_yonetici, Rol.Yonetici);
        var bayt = _o.Istatistik.CsvOlustur();

        // UTF-8 BOM: Excel onu gorunce dosyayi UTF-8 okur, Turkce harfler bozulmaz.
        Assert.Equal(Encoding.UTF8.GetPreamble(), bayt[..3]);
        var metin = new UTF8Encoding(false).GetString(bayt, 3, bayt.Length - 3);
        var satirlar = metin.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("Bölüm;Metrik;Değer", satirlar[0]);
        Assert.All(satirlar, s => Assert.Equal(2, s.Count(ch => ch == ';')));
        Assert.Contains("Eşleşme;Gönderilen istek;3", satirlar);
        Assert.Contains("Eşleşme;Kabul (başarılı eşleşme);2", satirlar);
        Assert.Contains("Eşleşme;Kabul oranı (%);66,7", satirlar);
        // Paydasi 0 olan oran bos hucredir, "0" degil.
        Assert.Contains("İlan;Başvuru kabul oranı (%);", satirlar);
        Assert.Contains(satirlar, s => s.StartsWith("Uyum dağılımı;%80-100 istek;"));
        Assert.Equal(IstatistikServisi.HaftaSayisi * 2, satirlar.Count(s => s.StartsWith("Haftalık;")));
    }

    [Fact]
    public void Csv_dosya_adi_tarih_icerir() =>
        Assert.Equal("uyum-istatistikleri-2026-12-06.csv", IstatistikServisi.CsvDosyaAdi(new DateTime(2026, 12, 6, 9, 0, 0, DateTimeKind.Utc)));
}
