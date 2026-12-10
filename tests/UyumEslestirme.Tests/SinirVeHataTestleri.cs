using Microsoft.EntityFrameworkCore;
using UyumEslestirme.Business;
using UyumEslestirme.Data;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Tests;

// Hafta 13: kritik akislarda sinir ve hata senaryolari. Onceki testler cogunlukla sinirin reddedilen
// tarafini (ornek: 1001 karakter) sinıyordu; burada tam sinirin kabul edildigi (1000), bosluk kirpma,
// olmayan kayit ve ayni islemi iki kez yapma senaryolari var. Mevcut testlerin tekrari yoktur.

public sealed class KimlikSinirTestleri : IDisposable
{
    private const string Parola = "Gizli1234";

    private readonly TestVeritabani _t = new();
    private readonly SahteSaat _saat = new();
    private readonly OturumYoneticisi _oturum;
    private readonly KullaniciDeposu _depo;
    private readonly KimlikServisi _kimlik;

    public KimlikSinirTestleri()
    {
        _oturum = new OturumYoneticisi(_saat);
        _depo = new KullaniciDeposu(_t.Db);
        _kimlik = new KimlikServisi(_depo, _oturum, _saat);
    }

    public void Dispose() => _t.Dispose();

    [Fact]
    public void Giriste_eposta_buyuk_harf_ve_bosluklu_yazilsa_da_bulunur()
    {
        _kimlik.KayitOl("Test Kişi", "ayse@ornek.test", Parola, Parola);
        _kimlik.GirisYap("  AYSE@Ornek.TEST ", Parola);
        Assert.True(_oturum.Acik);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(100)]
    public void Ad_soyad_sinir_uzunluklarda_kabul_edilir_ve_kirpilir(int uzunluk)
    {
        var ad = new string('A', uzunluk);
        _kimlik.KayitOl($"  {ad}  ", "a@ornek.test", Parola, Parola);
        Assert.Equal(ad, _depo.EpostaIleBul("a@ornek.test")!.AdSoyad);
    }

    [Fact]
    public void Ad_soyad_101_karakter_reddedilir() =>
        Assert.Throws<IsKuraliHatasi>(() => _kimlik.KayitOl(new string('A', 101), "a@ornek.test", Parola, Parola));

    [Theory]
    [InlineData(KimlikServisi.AsgariParolaUzunlugu, true)]
    [InlineData(KimlikServisi.AzamiParolaUzunlugu, true)]
    [InlineData(KimlikServisi.AsgariParolaUzunlugu - 1, false)]
    [InlineData(KimlikServisi.AzamiParolaUzunlugu + 1, false)]
    public void Parola_uzunlugu_sinirlari_dahildir(int uzunluk, bool gecerli)
    {
        var parola = "a1" + new string('x', uzunluk - 2);
        void Kayit() => _kimlik.KayitOl("Test Kişi", "a@ornek.test", parola, parola);
        if (gecerli)
            Kayit();
        else
            Assert.Throws<IsKuraliHatasi>(Kayit);
    }

    [Fact]
    public void Yalnizca_rakamdan_olusan_parola_reddedilir() =>
        Assert.Throws<IsKuraliHatasi>(() => _kimlik.KayitOl("Test Kişi", "a@ornek.test", "12345678", "12345678"));

    [Fact]
    public void Kilitten_bir_once_dogru_parola_girer_ve_sayac_sifirlanir()
    {
        _kimlik.KayitOl("Test Kişi", "a@ornek.test", Parola, Parola);
        for (var i = 0; i < KimlikServisi.AzamiDeneme - 1; i++)
            Assert.Throws<IsKuraliHatasi>(() => _kimlik.GirisYap("a@ornek.test", "Yanlis1234"));

        _kimlik.GirisYap("a@ornek.test", Parola);
        Assert.True(_oturum.Acik);
        var k = _depo.EpostaIleBul("a@ornek.test")!;
        Assert.Equal(0, k.BasarisizGiris);
        Assert.Null(k.KilitBitis);
    }

    [Fact]
    public void Kilitliyken_yapilan_hatali_denemeler_kilidi_uzatmaz()
    {
        _kimlik.KayitOl("Test Kişi", "a@ornek.test", Parola, Parola);
        for (var i = 0; i < KimlikServisi.AzamiDeneme; i++)
            Assert.Throws<IsKuraliHatasi>(() => _kimlik.GirisYap("a@ornek.test", "Yanlis1234"));
        var kilit = _depo.EpostaIleBul("a@ornek.test")!.KilitBitis;

        _saat.Ilerlet(TimeSpan.FromMinutes(5));
        for (var i = 0; i < 3; i++)
            Assert.Throws<IsKuraliHatasi>(() => _kimlik.GirisYap("a@ornek.test", "Yanlis1234"));

        Assert.Equal(kilit, _depo.EpostaIleBul("a@ornek.test")!.KilitBitis);
        _saat.Ilerlet(TimeSpan.FromMinutes(10) + TimeSpan.FromSeconds(1));
        _kimlik.GirisYap("a@ornek.test", Parola);
        Assert.True(_oturum.Acik);
    }
}

public sealed class ProfilVeAnketSinirTestleri : IDisposable
{
    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    [Fact]
    public void Hakkinda_500_karakter_kabul_501_red_bosluklu_alan_null_kaydedilir()
    {
        var id = _o.Ogrenci("p", profil: false);
        _o.GirisYap(id);

        _o.Profil.Kaydet(new ProfilGirdisi("  Muhasebe  ", " Bingöl ", 2005, new string('h', 500)));
        var p = _o.Profil.BenimProfilim()!;
        Assert.Equal(("Muhasebe", "Bingöl", 500), (p.Bolum, p.Sehir, p.Hakkinda!.Length));

        Assert.Throws<IsKuraliHatasi>(() => _o.Profil.Kaydet(new ProfilGirdisi("Muhasebe", "Bingöl", 2005, new string('h', 501))));

        _o.Profil.Kaydet(new ProfilGirdisi("Muhasebe", "Bingöl", 2005, "   "));
        Assert.Null(_o.Profil.BenimProfilim()!.Hakkinda);
    }

    [Fact]
    public void Profil_yokken_gorunurluk_ayarlanamaz()
    {
        var id = _o.Ogrenci("p", profil: false);
        _o.GirisYap(id);
        Assert.Throws<IsKuraliHatasi>(() => _o.Profil.GorunurlukAyarla(false));
        Assert.Null(_o.Profil.BenimProfilim());
    }

    [Fact]
    public void Bos_anket_reddedilir_eski_cevaplar_korunur()
    {
        var id = _o.TamOgrenci("a");
        _o.GirisYap(id);
        Assert.Throws<IsKuraliHatasi>(() => _o.Anket.CevaplariKaydet([]));
        Assert.True(_o.Anket.TamamlandiMi());
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(5, 1)]
    public void Olcegin_uc_degerleri_kabul_edilir(int deger, int agirlik)
    {
        var id = _o.Ogrenci("a");
        _o.GirisYap(id);
        _o.CevaplariKaydet(_ => (deger, agirlik));
        Assert.All(_o.Anket.BenimCevaplarim(), c => Assert.Equal((deger, agirlik), (c.Deger, c.Agirlik)));
    }
}

public sealed class EslesmeVeMesajSinirTestleri : IDisposable
{
    private readonly TestOrtami _o = new();
    private readonly int _ali;
    private readonly int _ayse;

    public EslesmeVeMesajSinirTestleri()
    {
        _ali = _o.TamOgrenci("ali");
        _ayse = _o.TamOgrenci("ayse");
    }

    public void Dispose() => _o.Dispose();

    private void Eslestir()
    {
        _o.GirisYap(_ali);
        _o.Eslesme.IstekGonder(_ayse);
        _o.GirisYap(_ayse);
        _o.Eslesme.Yanitla(_o.Db.Eslesmeler.Single().Id, kabul: true);
    }

    [Fact]
    public void Olmayan_istek_yanitlanamaz_ve_geri_cekilemez()
    {
        _o.GirisYap(_ali);
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Eslesme.Yanitla(9999, kabul: true));
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Eslesme.GeriCek(9999));
    }

    // Hafta 13 hatasi: (Gonderen, Alici) benzersiz indeksi yalnizca tek yonu koruyordu. Iki kisi ayni anda
    // birbirine istek gonderirse servis kontrolunu ikisi de gecip iki satir olusabiliyordu.
    [Fact]
    public void Veritabani_ters_yonde_ikinci_istegi_reddeder()
    {
        _o.GirisYap(_ali);
        _o.Eslesme.IstekGonder(_ayse);
        var depo = new EslesmeDeposu(_o.Db);

        Assert.Throws<DbUpdateException>(() => depo.Ekle(new Eslesme
        {
            GonderenId = _ayse,
            AliciId = _ali,
            OlusturmaTarihi = DateTime.UtcNow,
        }));
    }

    // Hafta 13 hatasi: ayni ciftin skoru iki istekte ayni anda hesaplanirsa ikinci kayit benzersiz indekse
    // takiliyor ve kullanicinin istegi 409 ile dusuyordu. Ikinci kayit sessizce atlanmali.
    [Fact]
    public void Ayni_ciftin_skoru_ikinci_kez_kaydedilince_hata_vermez()
    {
        var ilk = new UyumSkoruDeposu(_o.Db);
        ilk.Kaydet(_ali, _ayse, 80, DateTime.UtcNow);

        // Ikinci istek ilk kaydi gormeden hesaplamis gibi: ayni cift, ters sira.
        new UyumSkoruDeposu(_o.Db).Kaydet(_ayse, _ali, 80, DateTime.UtcNow);

        Assert.Equal(80, Assert.Single(_o.Db.UyumSkorlari.AsNoTracking()).Skor);
        // Baglam kullanilabilir kalir.
        _o.GirisYap(_ali);
        Assert.Single(_o.Adaylar.Adaylar());
    }

    [Fact]
    public void Tam_1000_karakterlik_mesaj_kabul_edilir_ve_bosluklar_kirpilir()
    {
        Eslestir();
        _o.GirisYap(_ali);
        _o.Mesaj.Gonder(_ayse, new string('m', MesajServisi.AzamiUzunluk));
        _o.Mesaj.Gonder(_ayse, "  merhaba  ");

        var mesajlar = _o.Mesaj.Konusma(_ayse);
        Assert.Equal(MesajServisi.AzamiUzunluk, mesajlar[0].Icerik.Length);
        Assert.Equal("merhaba", mesajlar[1].Icerik);
    }

    [Fact]
    public void Kendine_mesaj_gonderilemez()
    {
        Eslestir();
        _o.GirisYap(_ali);
        Assert.Throws<IsKuraliHatasi>(() => _o.Mesaj.Gonder(_ali, "kendime not"));
    }

    [Fact]
    public void Konusma_acilinca_yalnizca_karsi_tarafin_mesajlari_okundu_olur()
    {
        Eslestir();
        _o.GirisYap(_ali);
        _o.Mesaj.Gonder(_ayse, "Ali'den 1");
        _o.Mesaj.Gonder(_ayse, "Ali'den 2");
        _o.GirisYap(_ayse);
        _o.Mesaj.Gonder(_ali, "Ayşe'den");

        _o.Mesaj.Konusma(_ali);

        var hepsi = _o.Db.Mesajlar.AsNoTracking().ToList();
        Assert.All(hepsi.Where(m => m.GonderenId == _ali), m => Assert.True(m.Okundu));
        Assert.False(hepsi.Single(m => m.GonderenId == _ayse).Okundu);
    }
}

public sealed class BildirimSinirTestleri : IDisposable
{
    private readonly TestOrtami _o = new();
    private readonly int _ali;

    public BildirimSinirTestleri() => _ali = _o.TamOgrenci("ali");

    public void Dispose() => _o.Dispose();

    [Theory]
    [InlineData(12, true)]
    [InlineData(64, true)]
    [InlineData(11, false)]
    [InlineData(65, false)]
    public void Telefon_konusu_uzunluk_sinirlari_dahildir(int uzunluk, bool gecerli)
    {
        _o.GirisYap(_ali);
        var konu = new string('k', uzunluk);
        void Kaydet() => _o.Bildirim.TercihleriKaydet(new BildirimTercihleri(true, true, konu));
        if (gecerli)
        {
            Kaydet();
            Assert.Equal(konu, _o.Bildirim.Tercihlerim().TelefonKonusu);
        }
        else
        {
            Assert.Throws<IsKuraliHatasi>(Kaydet);
        }
    }

    [Fact]
    public void Konu_kirpilir_bos_konu_telefonu_kapatir()
    {
        _o.GirisYap(_ali);
        _o.Bildirim.TercihleriKaydet(new BildirimTercihleri(true, true, "  uyum-konu-123456  "));
        Assert.Equal("uyum-konu-123456", _o.Bildirim.Tercihlerim().TelefonKonusu);

        _o.Bildirim.TercihleriKaydet(new BildirimTercihleri(true, true, "   "));
        Assert.Null(_o.Bildirim.Tercihlerim().TelefonKonusu);
    }

    [Fact]
    public void Uzun_bildirim_metni_300_karaktere_kisaltilir()
    {
        _o.Bildirim.Olustur(_ali, BildirimTuru.Deneme, new string('x', 400));
        _o.GirisYap(_ali);
        Assert.Equal(300, Assert.Single(_o.Bildirim.Listele()).Metin.Length);
    }
}

public sealed class IlanSinirTestleri : IDisposable
{
    private readonly TestOrtami _o = new();
    private readonly int _sahip;
    private readonly int _ogrenci;

    public IlanSinirTestleri()
    {
        _sahip = _o.TamOgrenci("sahip");
        _ogrenci = _o.TamOgrenci("ogrenci");
    }

    public void Dispose() => _o.Dispose();

    private static IlanGirdisi Girdi(string? baslik = null, string? aciklama = null, decimal kira = 3000) =>
        new(baslik ?? "Kampüse yakın oda", aciklama ?? "Eşyalı, faturalar dahil, sessiz ev.", "Bingöl", kira, OdaTipi.TekKisilikOda);

    public static TheoryData<IlanGirdisi> SinirdakiGecerliGirdiler => new()
    {
        Girdi(baslik: new string('b', IlanServisi.AsgariBaslik)),
        Girdi(baslik: new string('b', IlanServisi.AzamiBaslik)),
        Girdi(aciklama: new string('a', IlanServisi.AsgariAciklama)),
        Girdi(aciklama: new string('a', IlanServisi.AzamiAciklama)),
        Girdi(kira: 0.01m),
        Girdi(kira: IlanServisi.AzamiKira),
    };

    [Theory]
    [MemberData(nameof(SinirdakiGecerliGirdiler))]
    public void Sinir_degerlerindeki_ilan_kabul_edilir(IlanGirdisi girdi)
    {
        _o.GirisYap(_sahip);
        var id = _o.Ilan.Olustur(girdi);
        Assert.Equal(girdi.AylikKira, _o.Ilan.Getir(id).AylikKira);
    }

    [Fact]
    public void Basvuru_mesaji_500_karakter_kabul_edilir_bosluklu_mesaj_null_kaydedilir()
    {
        _o.GirisYap(_sahip);
        var ilan1 = _o.Ilan.Olustur(Girdi());
        var ilan2 = _o.Ilan.Olustur(Girdi(baslik: "İkinci oda ilanı"));

        _o.GirisYap(_ogrenci);
        var b1 = _o.Ilan.Basvur(ilan1, new string('m', IlanServisi.AzamiBasvuruMesaji));
        var b2 = _o.Ilan.Basvur(ilan2, "    ");

        var kayitlar = _o.Db.IlanBasvurulari.AsNoTracking().ToDictionary(b => b.Id);
        Assert.Equal(IlanServisi.AzamiBasvuruMesaji, kayitlar[b1].Mesaj!.Length);
        Assert.Null(kayitlar[b2].Mesaj);
    }

    [Fact]
    public void Olmayan_ilan_ve_basvuru_icin_islem_yapilamaz()
    {
        _o.GirisYap(_sahip);
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Guncelle(9999, Girdi()));
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.Basvurular(9999));
        Assert.Throws<IsKuraliHatasi>(() => _o.Ilan.Getir(9999));
        _o.GirisYap(_ogrenci);
        Assert.Throws<YetkisizErisimHatasi>(() => _o.Ilan.GeriCek(9999));
    }

    [Fact]
    public void En_az_ve_en_fazla_kira_esitse_tam_o_kiradaki_ilan_bulunur()
    {
        _o.GirisYap(_sahip);
        _o.Ilan.Olustur(Girdi(kira: 3000));
        _o.Ilan.Olustur(Girdi(baslik: "Biraz daha pahalı oda", kira: 3000.01m));

        _o.GirisYap(_ogrenci);
        Assert.Equal(3000, Assert.Single(_o.Ilan.Ara(new IlanAramasi(EnAzKira: 3000, EnFazlaKira: 3000))).AylikKira);
    }
}
