using Microsoft.EntityFrameworkCore;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Data;

public class Depo<T>(UygulamaDbContext db) where T : class
{
    protected readonly UygulamaDbContext Db = db;

    public T? Bul(params object[] anahtar) => Db.Set<T>().Find(anahtar);

    public List<T> Listele() => Db.Set<T>().AsNoTracking().ToList();

    public T Ekle(T varlik)
    {
        Db.Set<T>().Add(varlik);
        Db.SaveChanges();
        return varlik;
    }

    public void Guncelle(T varlik)
    {
        Db.Set<T>().Update(varlik);
        Db.SaveChanges();
    }

    public void Sil(T varlik)
    {
        Db.Set<T>().Remove(varlik);
        Db.SaveChanges();
    }
}

public class KullaniciDeposu(UygulamaDbContext db) : Depo<Kullanici>(db)
{
    public Kullanici? EpostaIleBul(string eposta) =>
        Db.Kullanicilar.FirstOrDefault(k => k.Eposta == eposta);

    public bool EpostaVarMi(string eposta) =>
        Db.Kullanicilar.Any(k => k.Eposta == eposta);

    public Kullanici? ProfilIleBul(int id) =>
        Db.Kullanicilar.AsNoTracking().Include(k => k.Profil).FirstOrDefault(k => k.Id == id);

    public List<Kullanici> ProfilliOgrenciler(int haricKullaniciId) =>
        Db.Kullanicilar.AsNoTracking()
            .Include(k => k.Profil)
            .Include(k => k.Cevaplar)
            .Where(k => k.Rol == Rol.Ogrenci && k.Id != haricKullaniciId && k.Profil != null)
            .ToList();
}

public class EslesmeDeposu(UygulamaDbContext db) : Depo<Eslesme>(db)
{
    // Iki kisi arasindaki istek, kim gonderdiyse.
    public Eslesme? Arasinda(int a, int b) =>
        Db.Eslesmeler.AsNoTracking().FirstOrDefault(e =>
            (e.GonderenId == a && e.AliciId == b) || (e.GonderenId == b && e.AliciId == a));

    public List<Eslesme> KullanicininEslesmeleri(int kullaniciId) =>
        Db.Eslesmeler.AsNoTracking()
            .Include(e => e.Gonderen).ThenInclude(k => k!.Profil)
            .Include(e => e.Alici).ThenInclude(k => k!.Profil)
            .Where(e => e.GonderenId == kullaniciId || e.AliciId == kullaniciId)
            .OrderByDescending(e => e.OlusturmaTarihi)
            .ToList();

    public int BekleyenGidenSayisi(int kullaniciId) =>
        Db.Eslesmeler.Count(e => e.GonderenId == kullaniciId && e.Durum == EslesmeDurumu.Beklemede);
}

public class UyumSkoruDeposu(UygulamaDbContext db) : Depo<UyumSkoru>(db)
{
    public UyumSkoru? Bul(int a, int b)
    {
        var (kucuk, buyuk) = Sirala(a, b);
        return Db.UyumSkorlari.AsNoTracking()
            .FirstOrDefault(s => s.KullaniciAId == kucuk && s.KullaniciBId == buyuk);
    }

    // Ayni ciftin skoru iki istekte ayni anda hesaplanabilir (iki kullanici ayni anda listeyi acarsa).
    // Ikinci kayit benzersiz indekse takilir; skor ayni formulden geldigi icin bu bir hata degildir:
    // kayit atlanir ve baglam kullanilabilir kalir. Baska bir veritabani hatasi yine firlatilir.
    public void Kaydet(int a, int b, double skor, DateTime simdi)
    {
        var (kucuk, buyuk) = Sirala(a, b);
        var kayit = new UyumSkoru { KullaniciAId = kucuk, KullaniciBId = buyuk, Skor = skor, HesaplamaTarihi = simdi };
        Db.UyumSkorlari.Add(kayit);
        try
        {
            Db.SaveChanges();
        }
        catch (DbUpdateException)
        {
            Db.Entry(kayit).State = EntityState.Detached;
            if (Bul(kucuk, buyuk) is null)
                throw;
        }
    }

    // Tabloda her cift tek satirdir ve kucuk kimlik her zaman A tarafindadir (CHECK kisiti).
    private static (int, int) Sirala(int a, int b) => a < b ? (a, b) : (b, a);
}

public class BildirimDeposu(UygulamaDbContext db) : Depo<Bildirim>(db)
{
    public List<Bildirim> KullanicininBildirimleri(int kullaniciId, int adet) =>
        Db.Bildirimler.AsNoTracking()
            .Where(b => b.KullaniciId == kullaniciId)
            .OrderByDescending(b => b.OlusturmaTarihi).ThenByDescending(b => b.Id)
            .Take(adet)
            .ToList();

    public int OkunmamisSayisi(int kullaniciId) =>
        Db.Bildirimler.Count(b => b.KullaniciId == kullaniciId && !b.Okundu);

    public void TumunuOkundu(int kullaniciId)
    {
        foreach (var b in Db.Bildirimler.Where(b => b.KullaniciId == kullaniciId && !b.Okundu).ToList())
            b.Okundu = true;
        Db.SaveChanges();
    }

    public BildirimTercihi? Tercih(int kullaniciId) => Db.BildirimTercihleri.Find(kullaniciId);

    public void TercihKaydet(BildirimTercihi tercih)
    {
        if (Db.Entry(tercih).State == EntityState.Detached)
            Db.BildirimTercihleri.Add(tercih);
        Db.SaveChanges();
    }
}

public class MesajDeposu(UygulamaDbContext db) : Depo<Mesaj>(db)
{
    // Iki kisi arasindaki son mesajlar, eskiden yeniye.
    public List<Mesaj> Arasinda(int a, int b, int adet) =>
        Db.Mesajlar.AsNoTracking()
            .Where(m => (m.GonderenId == a && m.AliciId == b) || (m.GonderenId == b && m.AliciId == a))
            .OrderByDescending(m => m.GonderimTarihi).ThenByDescending(m => m.Id)
            .Take(adet)
            .AsEnumerable()
            .Reverse()
            .ToList();

    public int GonderilenSayisi(int gonderenId, DateTime baslangic) =>
        Db.Mesajlar.Count(m => m.GonderenId == gonderenId && m.GonderimTarihi > baslangic);

    public void OkunduIsaretle(int aliciId, int gonderenId)
    {
        foreach (var m in Db.Mesajlar.Where(m => m.AliciId == aliciId && m.GonderenId == gonderenId && !m.Okundu).ToList())
            m.Okundu = true;
        Db.SaveChanges();
    }
}

public class IlanDeposu(UygulamaDbContext db) : Depo<Ilan>(db)
{
    // Yalnizca aktif ilanlar, yeniden eskiye. Sehir ve kira suzmesi is katmaninda yapilir:
    // sehir adlari Turkce buyuk/kucuk harfe duyarsiz karsilastirilir, SQLite decimal'i metin olarak saklar.
    public List<Ilan> AktifIlanlar(OdaTipi? odaTipi) =>
        Db.Ilanlar.AsNoTracking()
            .Include(i => i.Sahip)
            .Where(i => i.Aktif && (odaTipi == null || i.OdaTipi == odaTipi))
            .OrderByDescending(i => i.OlusturmaTarihi).ThenByDescending(i => i.Id)
            .ToList();

    public Ilan? SahibiyleBul(int id) =>
        Db.Ilanlar.AsNoTracking().Include(i => i.Sahip).FirstOrDefault(i => i.Id == id);

    public List<Ilan> SahibinIlanlari(int sahipId) =>
        Db.Ilanlar.AsNoTracking()
            .Include(i => i.Sahip)
            .Where(i => i.SahipId == sahipId)
            .OrderByDescending(i => i.Aktif).ThenByDescending(i => i.OlusturmaTarihi).ThenByDescending(i => i.Id)
            .ToList();

    public int AktifIlanSayisi(int sahipId) => Db.Ilanlar.Count(i => i.SahipId == sahipId && i.Aktif);

    public List<string> AktifSehirler() =>
        Db.Ilanlar.AsNoTracking().Where(i => i.Aktif).Select(i => i.Sehir).Distinct().ToList();

    // Ilan kapatilir ve yanit bekleyen basvurular "ilan kapandi" olarak sonuclanir; tek SaveChanges, tek islem.
    // Durumu degisen basvurularin sahipleri dondurulur (bildirim icin).
    public List<int> Kapat(Ilan ilan, DateTime simdi)
    {
        ilan.Aktif = false;
        ilan.GuncellemeTarihi = simdi;
        var bekleyenler = Db.IlanBasvurulari.Where(b => b.IlanId == ilan.Id && b.Durum == BasvuruDurumu.Beklemede).ToList();
        foreach (var b in bekleyenler)
        {
            b.Durum = BasvuruDurumu.IlanKapandi;
            b.YanitTarihi = simdi;
        }
        Db.SaveChanges();
        return bekleyenler.Select(b => b.BasvuranId).ToList();
    }
}

public class IlanBasvuruDeposu(UygulamaDbContext db) : Depo<IlanBasvurusu>(db)
{
    // Takip edilen kayit: durum degisikligi icin. Ilan da yuklenir (sahiplik kontrolu).
    public IlanBasvurusu? IlaniylaBul(int id) =>
        Db.IlanBasvurulari.Include(b => b.Ilan).FirstOrDefault(b => b.Id == id);

    public IlanBasvurusu? Basvurusu(int ilanId, int basvuranId) =>
        Db.IlanBasvurulari.AsNoTracking().FirstOrDefault(b => b.IlanId == ilanId && b.BasvuranId == basvuranId);

    // Kullanicinin basvurulari, ilan kimligine gore (arama sonucunda "basvurdunuz" durumunu gostermek icin).
    public Dictionary<int, IlanBasvurusu> BasvurduguIlanlar(int basvuranId) =>
        Db.IlanBasvurulari.AsNoTracking().Where(b => b.BasvuranId == basvuranId).ToDictionary(b => b.IlanId);

    public List<IlanBasvurusu> Gidenler(int basvuranId) =>
        Db.IlanBasvurulari.AsNoTracking()
            .Include(b => b.Ilan).ThenInclude(i => i!.Sahip)
            .Where(b => b.BasvuranId == basvuranId)
            .OrderByDescending(b => b.OlusturmaTarihi).ThenByDescending(b => b.Id)
            .ToList();

    // Sahibin ilanlarina gelen basvurular (geri cekilenler haric).
    public List<IlanBasvurusu> Gelenler(int sahipId, int? ilanId = null) =>
        Db.IlanBasvurulari.AsNoTracking()
            .Include(b => b.Ilan)
            .Include(b => b.Basvuran).ThenInclude(k => k!.Profil)
            .Where(b => b.Ilan!.SahipId == sahipId && b.Durum != BasvuruDurumu.GeriCekildi
                && (ilanId == null || b.IlanId == ilanId))
            .OrderBy(b => b.Durum).ThenByDescending(b => b.OlusturmaTarihi).ThenByDescending(b => b.Id)
            .ToList();

    public int BekleyenSayisi(int basvuranId) =>
        Db.IlanBasvurulari.Count(b => b.BasvuranId == basvuranId && b.Durum == BasvuruDurumu.Beklemede);

    // Sahibin her ilanindaki yanit bekleyen basvuru sayisi.
    public Dictionary<int, int> BekleyenSayilari(int sahipId) =>
        Db.IlanBasvurulari.AsNoTracking()
            .Where(b => b.Ilan!.SahipId == sahipId && b.Durum == BasvuruDurumu.Beklemede)
            .GroupBy(b => b.IlanId)
            .Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionary(x => x.Key, x => x.Sayi);

    public void Kaydet() => Db.SaveChanges();
}

public class AnketDeposu(UygulamaDbContext db) : Depo<AnketSorusu>(db)
{
    public List<AnketSorusu> AktifSorular() =>
        Db.AnketSorulari.AsNoTracking()
            .Where(s => s.Aktif)
            .OrderBy(s => s.Sira)
            .ToList();

    public List<AnketCevabi> KullaniciCevaplari(int kullaniciId) =>
        Db.AnketCevaplari.AsNoTracking()
            .Include(c => c.Soru)
            .Where(c => c.KullaniciId == kullaniciId)
            .OrderBy(c => c.Soru!.Sira)
            .ToList();

    // Tum degisiklikler tek SaveChanges ile yazilir; EF bunu tek transaction icinde yapar,
    // yarida kalirsa eski cevaplar korunur. ExecuteDelete kullanilmaz: ayni kod web surumundeki
    // bellek ici veritabaninda da calisir.
    public void CevaplariDegistir(int kullaniciId, IReadOnlyList<AnketCevabi> cevaplar)
    {
        var yeniler = cevaplar.ToDictionary(c => c.SoruId);
        foreach (var eski in Db.AnketCevaplari.Where(c => c.KullaniciId == kullaniciId).ToList())
        {
            if (yeniler.Remove(eski.SoruId, out var yeni))
            {
                eski.Deger = yeni.Deger;
                eski.Agirlik = yeni.Agirlik;
            }
            else
            {
                Db.AnketCevaplari.Remove(eski);
            }
        }
        Db.AnketCevaplari.AddRange(yeniler.Values);
        // Cevaplar degisince bu kullaniciya ait onbellekteki uyum skorlari gecersiz olur.
        Db.UyumSkorlari.RemoveRange(Db.UyumSkorlari.Where(s => s.KullaniciAId == kullaniciId || s.KullaniciBId == kullaniciId));
        Db.SaveChanges();
    }
}

// Hafta 12: istatistikler icin yalnizca sayilar ve kimlik/durum izdusumleri. Ad, e-posta gibi kisisel
// alanlar hic sorgulanmaz. Iliskiler veritabaninda cascade silindigi icin silinmis kullanicinin
// eslesme, ilan ve basvurulari da kalmaz; sayilar her zaman var olan kayitlardan uretilir.
public sealed record KullaniciIstatistigi(int Id, Rol Rol, bool ProfilVar);

public sealed record EslesmeIstatistigi(int GonderenId, int AliciId, EslesmeDurumu Durum, DateTime Tarih);

public class IstatistikDeposu(UygulamaDbContext db)
{
    public List<KullaniciIstatistigi> Kullanicilar() =>
        db.Kullanicilar.AsNoTracking()
            .Select(k => new KullaniciIstatistigi(k.Id, k.Rol, k.Profil != null))
            .ToList();

    public List<EslesmeIstatistigi> Eslesmeler() =>
        db.Eslesmeler.AsNoTracking()
            .Select(e => new EslesmeIstatistigi(e.GonderenId, e.AliciId, e.Durum, e.OlusturmaTarihi))
            .ToList();

    // Kullanici kimligine gore anket cevaplari (uyum hesabi icin; tek sorgu).
    public Dictionary<int, Dictionary<int, AnketCevabi>> TumCevaplar() =>
        db.AnketCevaplari.AsNoTracking()
            .ToList()
            .GroupBy(c => c.KullaniciId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(c => c.SoruId));

    public (int Toplam, int Aktif) IlanSayilari() =>
        (db.Ilanlar.Count(), db.Ilanlar.Count(i => i.Aktif));

    public Dictionary<BasvuruDurumu, int> BasvuruDurumlari() =>
        db.IlanBasvurulari.AsNoTracking()
            .GroupBy(b => b.Durum)
            .Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionary(x => x.Key, x => x.Sayi);
}
