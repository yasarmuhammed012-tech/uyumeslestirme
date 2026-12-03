using Microsoft.EntityFrameworkCore;
using UyumEslestirme.Business;
using UyumEslestirme.Data;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Tests;

// Hafta 11: ilan (oda/ev) modulu: olusturma, duzenleme, kapatma, arama/filtre, basvuru akisi,
// sahiplik kontrolleri ve bildirim tetikleyicileri.
public sealed class IlanTestleri : IDisposable
{
    private const string Konu = "uyum-ilan-test-konusu";

    private readonly TestOrtami _o = new();
    private readonly int _sahip;
    private readonly int _ogrenci;

    public IlanTestleri()
    {
        _sahip = _o.TamOgrenci("sahip");
        _ogrenci = _o.TamOgrenci("ogrenci");
    }

    public void Dispose() => _o.Dispose();

    private static IlanGirdisi Girdi(
        string baslik = "Kampüse yakın evde oda",
        string aciklama = "Eşyalı, faturalar dahil, sessiz bir ev arkadaşı arıyorum.",
        string sehir = "Bingöl",
        decimal kira = 3000,
        OdaTipi tip = OdaTipi.TekKisilikOda) => new(baslik, aciklama, sehir, kira, tip);

    private int IlanVer(int kim, IlanGirdisi? girdi = null)
    {
        _o.GirisYap(kim);
        return _o.Ilan.Olustur(girdi ?? Girdi());
    }

    private int Basvur(int kim, int ilanId, string? mesaj = null)
    {
        _o.GirisYap(kim);
        return _o.Ilan.Basvur(ilanId, mesaj);
    }

    private List<BildirimOzeti> Bildirimleri(int kim)
    {
        _o.GirisYap(kim);
        return _o.Bildirim.Listele();
    }

    private IlanBasvurusu Kayit(int basvuruId) => _o.Db.IlanBasvurulari.AsNoTracking().Single(b => b.Id == basvuruId);

    // ---- Olusturma ve dogrulama ----

    [Fact]
    public void Ilan_olusturulur_aramada_ve_ilanlarimda_gorunur()
    {
        var id = IlanVer(_sahip, Girdi(baslik: "  Merkezde paylaşımlı oda  ", tip: OdaTipi.PaylasimliOda));

        var benim = Assert.Single(_o.Ilan.Ilanlarim());
        Assert.Equal(id, benim.Id);
        Assert.Equal("Merkezde paylaşımlı oda", benim.Baslik);
        Assert.True(benim.Benim);
        Assert.True(benim.Aktif);

        _o.GirisYap(_ogrenci);
        var bulunan = Assert.Single(_o.Ilan.Ara(new IlanAramasi()));
        Assert.Equal(OdaTipi.PaylasimliOda, bulunan.OdaTipi);
        Assert.False(bulunan.Benim);
        Assert.Equal("sahip", bulunan.SahipAdi);
        Assert.Null(bulunan.SahipEposta);
    }

    public static TheoryData<IlanGirdisi> GecersizGirdiler => new()
    {
        Girdi(baslik: "Oda"),
        Girdi(baslik: new string('x', 121)),
        Girdi(aciklama: "Çok kısa."),
        Girdi(aciklama: new string('x', 1001)),
        Girdi(sehir: " "),
        Girdi(kira: 0),
        Girdi(kira: -100),
        Girdi(kira: 100_001),
        Girdi(kira: 2500.555m),
        Girdi(tip: (OdaTipi)9),
    };

    [Theory]
    [MemberData(nameof(GecersizGirdiler))]
    public void Gecersiz_ilan_reddedilir_ve_kaydedilmez(IlanGirdisi girdi)
    {
        _o.GirisYap(_sahip);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Olustur(girdi));
        Assert.Empty(_o.Db.Ilanlar);
    }

    [Fact]
    public void Ayni_anda_en_fazla_bes_acik_ilan_olabilir_kapatilan_sayilmaz()
    {
        var ilanlar = Enumerable.Range(0, IlanServisi.AzamiAktifIlan).Select(_ => IlanVer(_sahip)).ToList();

        var h = Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Olustur(Girdi()));
        Assert.Contains("en fazla", h.Message);

        _o.Ilan.Kapat(ilanlar[0]);
        _o.Ilan.Olustur(Girdi());
        Assert.Equal(IlanServisi.AzamiAktifIlan + 1, _o.Db.Ilanlar.Count());
    }

    [Fact]
    public void Yonetici_ve_girissiz_kullanici_ilan_veremez()
    {
        var yonetici = _o.Ogrenci("yonetici", rol: Rol.Yonetici);
        _o.GirisYap(yonetici, Rol.Yonetici);
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Olustur(Girdi()));

        _o.Oturum.Kapat();
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Olustur(Girdi()));
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Ara(new IlanAramasi()));
    }

    // ---- Duzenleme ve kapatma: sahiplik ----

    [Fact]
    public void Sahibi_ilani_duzenleyebilir()
    {
        var id = IlanVer(_sahip);
        _o.Saat.Ilerlet(TimeSpan.FromMinutes(10));
        _o.Ilan.Guncelle(id, Girdi(baslik: "Fiyat düştü: tek kişilik oda", kira: 2750, tip: OdaTipi.TumEv));

        var ilan = _o.Db.Ilanlar.AsNoTracking().Single();
        Assert.Equal("Fiyat düştü: tek kişilik oda", ilan.Baslik);
        Assert.Equal(2750, ilan.AylikKira);
        Assert.Equal(OdaTipi.TumEv, ilan.OdaTipi);
        Assert.Equal(_o.Saat.Simdi.UtcDateTime, ilan.GuncellemeTarihi);
    }

    [Fact]
    public void Baskasi_ilani_duzenleyemez_ve_kapatamaz()
    {
        var id = IlanVer(_sahip);
        _o.GirisYap(_ogrenci);

        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Guncelle(id, Girdi(baslik: "Ele geçirilmiş ilan")));
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Kapat(id));
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Basvurular(id));
        // Olmayan ilan da ayni hatayi verir.
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Kapat(9999));

        var ilan = _o.Db.Ilanlar.AsNoTracking().Single();
        Assert.True(ilan.Aktif);
        Assert.Equal("Kampüse yakın evde oda", ilan.Baslik);
    }

    [Fact]
    public void Kapatilan_ilan_aramada_gorunmez_duzenlenemez_tekrar_kapatilamaz()
    {
        var id = IlanVer(_sahip);
        _o.Ilan.Kapat(id);

        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Guncelle(id, Girdi()));
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Kapat(id));
        Assert.False(Assert.Single(_o.Ilan.Ilanlarim()).Aktif);

        _o.GirisYap(_ogrenci);
        Assert.Empty(_o.Ilan.Ara(new IlanAramasi()));
        Assert.Empty(_o.Ilan.Sehirler());
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Getir(id));
    }

    [Fact]
    public void Ilan_kapaninca_bekleyen_basvurular_sonuclanir_ve_basvurana_bildirilir()
    {
        var id = IlanVer(_sahip);
        var bekleyen = Basvur(_ogrenci, id);
        var kabulEdilen = Basvur(_o.TamOgrenci("kabul"), id);
        _o.GirisYap(_sahip);
        _o.Ilan.Yanitla(kabulEdilen, kabul: true);

        _o.Ilan.Kapat(id);

        Assert.Equal(BasvuruDurumu.IlanKapandi, Kayit(bekleyen).Durum);
        Assert.Equal(BasvuruDurumu.Kabul, Kayit(kabulEdilen).Durum);
        Assert.Contains(Bildirimleri(_ogrenci), b => b.Tur == BildirimTuru.BasvuruYaniti && b.Metin.Contains("kapatıldı"));
        // Basvuran kapali ilani kendi basvurusu uzerinden gorebilir.
        _o.GirisYap(_ogrenci);
        Assert.False(_o.Ilan.Getir(id).Aktif);
    }

    // ---- Arama ve filtre ----

    private void AramaVerisi()
    {
        IlanVer(_sahip, Girdi(baslik: "İstanbul tek oda", sehir: "İstanbul", kira: 6000, tip: OdaTipi.TekKisilikOda));
        IlanVer(_sahip, Girdi(baslik: "Bingöl paylaşımlı", sehir: "Bingöl", kira: 2000, tip: OdaTipi.PaylasimliOda));
        IlanVer(_sahip, Girdi(baslik: "Bingöl stüdyo", sehir: "bingöl", kira: 3500, tip: OdaTipi.Studyo));
        IlanVer(_sahip, Girdi(baslik: "Elazığ ev", sehir: "Elazığ", kira: 9000, tip: OdaTipi.TumEv));
        _o.GirisYap(_ogrenci);
    }

    private List<string> Ara(IlanAramasi arama) => _o.Ilan.Ara(arama).Select(i => i.Baslik).Order().ToList();

    [Fact]
    public void Sehre_gore_buyuk_kucuk_harf_ve_Turkce_karakter_duyarsiz_suzer()
    {
        AramaVerisi();
        Assert.Equal(["İstanbul tek oda"], Ara(new IlanAramasi(Sehir: "istanbul")));
        Assert.Equal(["İstanbul tek oda"], Ara(new IlanAramasi(Sehir: " İSTANBUL ")));
        // Turkce olmayan klavyeyle yazilan buyuk I de eslesir.
        Assert.Equal(["İstanbul tek oda"], Ara(new IlanAramasi(Sehir: "ISTANBUL")));
        Assert.Equal(["Bingöl paylaşımlı", "Bingöl stüdyo"], Ara(new IlanAramasi(Sehir: "BİNGÖL")));
        Assert.Empty(Ara(new IlanAramasi(Sehir: "Ankara")));
    }

    [Fact]
    public void Kira_araligina_gore_suzer_sinirlar_dahil()
    {
        AramaVerisi();
        Assert.Equal(["Bingöl paylaşımlı", "Bingöl stüdyo"], Ara(new IlanAramasi(EnAzKira: 2000, EnFazlaKira: 3500)));
        Assert.Equal(["Elazığ ev", "İstanbul tek oda"], Ara(new IlanAramasi(EnAzKira: 5000)));
        Assert.Equal(["Bingöl paylaşımlı"], Ara(new IlanAramasi(EnFazlaKira: 2999.99m)));
    }

    [Fact]
    public void Oda_tipine_ve_birlesik_olcutlere_gore_suzer()
    {
        AramaVerisi();
        Assert.Equal(["Elazığ ev"], Ara(new IlanAramasi(OdaTipi: OdaTipi.TumEv)));
        Assert.Equal(["Bingöl stüdyo"], Ara(new IlanAramasi("Bingöl", 3000, 4000, OdaTipi.Studyo)));
        Assert.Empty(Ara(new IlanAramasi("Bingöl", 3000, 4000, OdaTipi.TumEv)));
        Assert.Equal(4, Ara(new IlanAramasi()).Count);
    }

    [Fact]
    public void Gecersiz_arama_olcutu_reddedilir()
    {
        _o.GirisYap(_ogrenci);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Ara(new IlanAramasi(EnAzKira: 5000, EnFazlaKira: 1000)));
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Ara(new IlanAramasi(EnAzKira: -1)));
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Ara(new IlanAramasi(OdaTipi: (OdaTipi)42)));
    }

    [Fact]
    public void Sehir_listesi_yazim_farklarini_birlestirir()
    {
        AramaVerisi();
        var sehirler = _o.Ilan.Sehirler();
        Assert.Equal(3, sehirler.Count);
        Assert.Single(sehirler, s => IlanServisi.SehirAnahtari(s) == "bingöl");
    }

    [Theory]
    [InlineData("İzmir", "izmir")]
    [InlineData("IĞDIR", "iğdir")]
    [InlineData("Iğdır", "iğdir")]
    [InlineData("  Bingöl ", "bingöl")]
    public void Sehir_anahtari_I_harflerini_birlestirip_kucultur(string sehir, string beklenen) =>
        Assert.Equal(beklenen, IlanServisi.SehirAnahtari(sehir));

    [Theory]
    [InlineData("4250", "4.250 TL")]
    [InlineData("4250.5", "4.250,50 TL")]
    [InlineData("950", "950 TL")]
    public void Kira_metni_Turkce_bicimde_yazilir(string kira, string beklenen) =>
        Assert.Equal(beklenen, IlanServisi.KiraMetni(decimal.Parse(kira, System.Globalization.CultureInfo.InvariantCulture)));

    // ---- Basvuru kurallari ----

    [Fact]
    public void Basvuru_kaydedilir_ve_aramada_durumu_gorunur()
    {
        var id = IlanVer(_sahip);
        var basvuruId = Basvur(_ogrenci, id, "  Merhaba, bilgisayar programcılığı öğrencisiyim.  ");

        var kayit = Kayit(basvuruId);
        Assert.Equal(BasvuruDurumu.Beklemede, kayit.Durum);
        Assert.Equal("Merhaba, bilgisayar programcılığı öğrencisiyim.", kayit.Mesaj);

        var ilan = Assert.Single(_o.Ilan.Ara(new IlanAramasi()));
        Assert.Equal(basvuruId, ilan.BasvurumId);
        Assert.Equal(BasvuruDurumu.Beklemede, ilan.BasvurumDurumu);
        Assert.Single(_o.Ilan.Basvurular().Gidenler);

        _o.GirisYap(_sahip);
        Assert.Equal(1, Assert.Single(_o.Ilan.Ilanlarim()).BekleyenBasvuru);
        var gelen = Assert.Single(_o.Ilan.Basvurular().Gelenler);
        Assert.Equal("ogrenci", gelen.KisiAdi);
        Assert.Equal("Muhasebe", gelen.Bolum);
        // Iki taraf da anketi ayni cevaplarla doldurdu.
        Assert.Equal(100, gelen.UyumYuzdesi);
    }

    [Fact]
    public void Kendi_ilanina_basvurulamaz()
    {
        var id = IlanVer(_sahip);
        var h = Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(id, null));
        Assert.Contains("Kendi ilanınıza", h.Message);
        Assert.Empty(_o.Db.IlanBasvurulari);
    }

    [Fact]
    public void Ayni_ilana_ikinci_kez_basvurulamaz()
    {
        var id = IlanVer(_sahip);
        Basvur(_ogrenci, id);
        var h = Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(id, "tekrar"));
        Assert.Contains("zaten başvurdunuz", h.Message);
        Assert.Single(_o.Db.IlanBasvurulari);
    }

    [Fact]
    public void Geri_cekilen_veya_reddedilen_ilana_yeniden_basvurulamaz()
    {
        var id = IlanVer(_sahip);
        var b1 = Basvur(_ogrenci, id);
        _o.Ilan.GeriCek(b1);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(id, null));

        var diger = _o.TamOgrenci("diger");
        var b2 = Basvur(diger, id);
        _o.GirisYap(_sahip);
        _o.Ilan.Yanitla(b2, kabul: false);
        _o.GirisYap(diger);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(id, null));
        Assert.Equal(2, _o.Db.IlanBasvurulari.Count());
    }

    [Fact]
    public void Kapali_ilana_basvurulamaz()
    {
        var id = IlanVer(_sahip);
        _o.Ilan.Kapat(id);

        _o.GirisYap(_ogrenci);
        var h = Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(id, null));
        Assert.Contains("kapatılmış", h.Message);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(9999, null));
    }

    [Fact]
    public void Profilsiz_kullanici_basvuramaz_uzun_mesaj_reddedilir()
    {
        var id = IlanVer(_sahip);
        var profilsiz = _o.Ogrenci("profilsiz", profil: false);
        _o.GirisYap(profilsiz);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(id, null));

        _o.GirisYap(_ogrenci);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(id, new string('x', IlanServisi.AzamiBasvuruMesaji + 1)));
        Assert.Empty(_o.Db.IlanBasvurulari);
    }

    [Fact]
    public void Yanit_bekleyen_basvuru_siniri_asilamaz()
    {
        var sahipler = Enumerable.Range(0, 3).Select(i => _o.TamOgrenci($"sahip{i}")).ToList();
        var ilanlar = sahipler.SelectMany(s => Enumerable.Range(0, 4).Select(_ => IlanVer(s))).ToList();

        _o.GirisYap(_ogrenci);
        foreach (var id in ilanlar.Take(IlanServisi.AzamiBekleyenBasvuru))
            _o.Ilan.Basvur(id, null);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Basvur(ilanlar[IlanServisi.AzamiBekleyenBasvuru], null));

        // Biri geri cekilince yeniden basvurulabilir.
        _o.Ilan.GeriCek(_o.Ilan.Basvurular().Gidenler[0].Id);
        _o.Ilan.Basvur(ilanlar[IlanServisi.AzamiBekleyenBasvuru], null);
    }

    // ---- Yanitlama ve geri cekme: yetki ----

    [Fact]
    public void Yalnizca_ilan_sahibi_basvuruyu_yanitlayabilir()
    {
        var id = IlanVer(_sahip);
        var basvuruId = Basvur(_ogrenci, id);

        // Basvuran kendi basvurusunu kabul edemez, ucuncu kisi de edemez.
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Yanitla(basvuruId, kabul: true));
        _o.GirisYap(_o.TamOgrenci("yabanci"));
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Yanitla(basvuruId, kabul: true));
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Yanitla(9999, kabul: true));

        Assert.Equal(BasvuruDurumu.Beklemede, Kayit(basvuruId).Durum);
    }

    [Fact]
    public void Sonuclanmis_veya_geri_cekilmis_basvuru_yeniden_yanitlanamaz()
    {
        var id = IlanVer(_sahip);
        var b1 = Basvur(_ogrenci, id);
        var b2 = Basvur(_o.TamOgrenci("ikinci"), id);
        _o.Ilan.GeriCek(b2);

        _o.GirisYap(_sahip);
        _o.Ilan.Yanitla(b1, kabul: false);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Yanitla(b1, kabul: true));
        var h = Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Yanitla(b2, kabul: true));
        Assert.Contains("geri çekilmiş", h.Message);
        Assert.Equal(BasvuruDurumu.Red, Kayit(b1).Durum);
    }

    [Fact]
    public void Yalnizca_basvuran_yanit_bekleyen_basvurusunu_geri_cekebilir()
    {
        var id = IlanVer(_sahip);
        var basvuruId = Basvur(_ogrenci, id);

        _o.GirisYap(_sahip);
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.GeriCek(basvuruId));

        _o.GirisYap(_ogrenci);
        _o.Ilan.GeriCek(basvuruId);
        Assert.Equal(BasvuruDurumu.GeriCekildi, Kayit(basvuruId).Durum);
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.GeriCek(basvuruId));

        // Geri cekilen basvuru ilan sahibinin listesinde gorunmez.
        _o.GirisYap(_sahip);
        Assert.Empty(_o.Ilan.Basvurular().Gelenler);
        Assert.Equal(0, Assert.Single(_o.Ilan.Ilanlarim()).BekleyenBasvuru);
    }

    [Fact]
    public void Kabul_edilen_basvuruda_eposta_iki_tarafa_gorunur_digerlerinde_gorunmez()
    {
        var id = IlanVer(_sahip);
        var kabul = Basvur(_ogrenci, id);
        var red = Basvur(_o.TamOgrenci("redd"), id);

        _o.GirisYap(_sahip);
        Assert.All(_o.Ilan.Basvurular().Gelenler, b => Assert.Null(b.Eposta));
        _o.Ilan.Yanitla(kabul, kabul: true);
        _o.Ilan.Yanitla(red, kabul: false);

        var gelenler = _o.Ilan.Basvurular().Gelenler;
        Assert.Equal("ogrenci@ornek.test", gelenler.Single(b => b.Id == kabul).Eposta);
        Assert.Null(gelenler.Single(b => b.Id == red).Eposta);

        _o.GirisYap(_ogrenci);
        Assert.Equal("sahip@ornek.test", Assert.Single(_o.Ilan.Basvurular().Gidenler).Eposta);
        Assert.Equal("sahip@ornek.test", _o.Ilan.Getir(id).SahipEposta);
    }

    // ---- Bildirimler ----

    [Fact]
    public void Basvuru_gelince_ilan_sahibine_bildirim_gider_ve_telefona_kuyruklanir()
    {
        _o.GirisYap(_sahip);
        _o.Bildirim.TercihleriKaydet(new BildirimTercihleri(true, true, Konu));
        var id = _o.Ilan.Olustur(Girdi());

        Basvur(_ogrenci, id);

        var b = Assert.Single(Bildirimleri(_sahip));
        Assert.Equal(BildirimTuru.IlanBasvurusu, b.Tur);
        Assert.Contains("Kampüse yakın evde oda", b.Metin);
        Assert.Equal(HariciGonderimDurumu.Bekliyor, b.HariciDurum);
        var is_ = Assert.Single(_o.Kuyruk.Isler);
        Assert.Equal(Konu, is_.Konu);
        // Telefona giden metinde ilan basligi ve kisi adi yoktur.
        Assert.DoesNotContain("Kampüse", is_.Metin);
        Assert.Empty(Bildirimleri(_ogrenci));
    }

    [Theory]
    [InlineData(true, "kabul edildi")]
    [InlineData(false, "kabul edilmedi")]
    public void Basvuru_yanitlaninca_basvurana_bildirim_gider(bool kabul, string beklenen)
    {
        var id = IlanVer(_sahip);
        var basvuruId = Basvur(_ogrenci, id);
        _o.GirisYap(_sahip);
        _o.Ilan.Yanitla(basvuruId, kabul);

        var b = Assert.Single(Bildirimleri(_ogrenci));
        Assert.Equal(BildirimTuru.BasvuruYaniti, b.Tur);
        Assert.Contains(beklenen, b.Metin);
    }

    [Fact]
    public void Geri_cekmede_bildirim_gitmez()
    {
        var id = IlanVer(_sahip);
        var basvuruId = Basvur(_ogrenci, id);
        _o.Ilan.GeriCek(basvuruId);

        Assert.Single(Bildirimleri(_sahip));
        Assert.Empty(Bildirimleri(_ogrenci));
    }

    [Fact]
    public void Ilan_bildirimi_kapaliysa_uygulama_ici_yazilir_telefona_gitmez()
    {
        _o.GirisYap(_sahip);
        _o.Bildirim.TercihleriKaydet(new BildirimTercihleri(true, true, Konu, IlanBildirimi: false));
        Assert.False(_o.Bildirim.Tercihlerim().IlanBildirimi);
        var id = _o.Ilan.Olustur(Girdi());

        Basvur(_ogrenci, id);

        Assert.Equal(HariciGonderimDurumu.Kapali, Assert.Single(Bildirimleri(_sahip)).HariciDurum);
        Assert.Empty(_o.Kuyruk.Isler);
    }

    // ---- Veri katmani guvenceleri ----

    [Fact]
    public void Veritabani_ayni_kisinin_ayni_ilana_ikinci_basvurusunu_reddeder()
    {
        var id = IlanVer(_sahip);
        Basvur(_ogrenci, id);
        var depo = new IlanBasvuruDeposu(_o.Db);

        Assert.Throws<DbUpdateException>(() => depo.Ekle(new IlanBasvurusu
        {
            IlanId = id,
            BasvuranId = _ogrenci,
            OlusturmaTarihi = DateTime.UtcNow,
        }));
    }

    [Fact]
    public void Ilan_silinince_basvurulari_da_silinir()
    {
        var id = IlanVer(_sahip);
        Basvur(_ogrenci, id);
        _o.Db.ChangeTracker.Clear();

        _o.Db.Ilanlar.Remove(_o.Db.Ilanlar.Single(i => i.Id == id));
        _o.Db.SaveChanges();

        Assert.Empty(_o.Db.IlanBasvurulari);
    }
}
