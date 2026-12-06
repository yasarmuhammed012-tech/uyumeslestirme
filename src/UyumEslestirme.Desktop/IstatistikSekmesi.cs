using UyumEslestirme.Business;

namespace UyumEslestirme.Desktop;

// Yonetici istatistik ekrani: sayilar, uyum dagilimi (cubuk) ve haftalik istekler (cizgi), CSV'ye kaydetme.
// Hesaplar ve yetki kontrolu IstatistikServisi'ndedir; bu ekran yalnizca gosterir.
public sealed class IstatistikSekmesi : UserControl
{
    private readonly IstatistikServisi _istatistik;
    private readonly FlowLayoutPanel _liste = Arayuz.KartListesi();

    public IstatistikSekmesi(IstatistikServisi istatistik)
    {
        _istatistik = istatistik;

        var yenile = Tema.IkincilDugme("Yenile");
        yenile.Dock = DockStyle.Left;
        yenile.Click += (_, _) => Yenile();
        var csv = Tema.BirincilDugme("CSV olarak kaydet");
        csv.Width = 170;
        csv.Dock = DockStyle.Left;
        csv.Click += (_, _) => CsvKaydet();
        var ust = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(0, 0, 0, 8) };
        ust.Controls.Add(csv);
        ust.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 8 });
        ust.Controls.Add(yenile);

        Controls.Add(_liste);
        Controls.Add(ust);
        Controls.Add(Tema.SayfaBasligi("İstatistikler",
            "Yalnızca sayılar; kişisel bilgi yok. Başarılı eşleşme: kabul edilen eşleşme isteği. \"—\": paydası 0 olan oran."));

        _liste.Resize += (_, _) => Arayuz.KartlariGenislet(_liste);
    }

    public void Yenile() => Arayuz.Dene(() =>
    {
        var o = _istatistik.Hesapla();
        string Y(double? d) => IstatistikServisi.YuzdeMetni(d);

        _liste.SuspendLayout();
        Arayuz.ListeyiTemizle(_liste);

        _liste.Controls.Add(Ozet("Kullanıcılar",
            $"Toplam kullanıcı: {o.Kullanicilar.Toplam}  ({o.Kullanicilar.Ogrenci} öğrenci, {o.Kullanicilar.Yonetici} yönetici)",
            $"Profili dolu öğrenci: {o.Kullanicilar.ProfiliDolu}  ({Y(IstatistikServisi.Oran(o.Kullanicilar.ProfiliDolu, o.Kullanicilar.Ogrenci))})",
            $"Anketi tamam öğrenci: {o.Kullanicilar.AnketiTamam}  ({Y(IstatistikServisi.Oran(o.Kullanicilar.AnketiTamam, o.Kullanicilar.Ogrenci))})"));

        _liste.Controls.Add(Ozet("Eşleşmeler",
            $"Gönderilen istek: {o.Eslesmeler.Gonderilen}   Kabul (başarılı eşleşme): {o.Eslesmeler.Kabul}   Ret: {o.Eslesmeler.Red}   Bekleyen: {o.Eslesmeler.Bekleyen}",
            $"Kabul oranı, kabul / (kabul + ret): {Y(o.Eslesmeler.KabulOrani)}",
            $"Ortalama uyum: tüm istekler {Y(o.Uyum.IstekOrtalamasi)}, başarılı eşleşmeler {Y(o.Uyum.BasariliOrtalamasi)}",
            $"Uyumu hesaplanamayan istek (anket eksik): {o.Uyum.HesaplanamayanIstek}  — ortalamaya ve dağılıma girmez"));

        _liste.Controls.Add(Grafik(new GrafikKontrolu(GrafikKontrolu.Tur.Cubuk,
            "Uyum yüzdesine göre eşleşme istekleri", "Uyum yüzdesi aralığı", "İstek sayısı",
            o.UyumDagilimi.Select(a => a.Etiket).ToList(),
            [new("Gönderilen istek", Tema.Birincil, o.UyumDagilimi.Select(a => a.Istek).ToList()),
             new("Kabul edilen", Tema.Basari, o.UyumDagilimi.Select(a => a.Kabul).ToList())])));

        _liste.Controls.Add(Grafik(new GrafikKontrolu(GrafikKontrolu.Tur.Cizgi,
            $"Haftalara göre eşleşme istekleri (son {IstatistikServisi.HaftaSayisi} hafta)", "Hafta başı (pazartesi)", "İstek sayısı",
            o.Haftalik.Select(h => h.HaftaBasi.ToString("dd.MM")).ToList(),
            [new("Gönderilen istek", Tema.Birincil, o.Haftalik.Select(h => h.Istek).ToList()),
             new("Kabul edilen", Tema.Basari, o.Haftalik.Select(h => h.Kabul).ToList())])));

        _liste.Controls.Add(Ozet("İlanlar ve başvurular",
            $"İlan: {o.Ilanlar.Toplam} ({o.Ilanlar.Aktif} açık)   Başvuru: {o.Ilanlar.Basvuru}   Bekleyen: {o.Ilanlar.Bekleyen}",
            $"Kabul: {o.Ilanlar.Kabul}   Ret: {o.Ilanlar.Red}   Başvuru kabul oranı, kabul / (kabul + ret): {Y(o.Ilanlar.BasvuruKabulOrani)}",
            $"Geri çekilen: {o.Ilanlar.GeriCekildi}   İlan kapandığı için sonuçlanan: {o.Ilanlar.IlanKapandi}  — ilan sahibinin kararı olmadığı için orana girmez"));

        _liste.ResumeLayout();
        Arayuz.KartlariGenislet(_liste);
    });

    private static KartPanel Ozet(string baslik, params string[] satirlar)
    {
        var yigin = Tema.Yigin();
        yigin.Controls.Add(Tema.Etiket(baslik, Tema.AltBaslik, Tema.Metin));
        foreach (var s in satirlar)
            yigin.Controls.Add(Tema.Etiket(s, Tema.Govde, Tema.Metin, 900));
        var kart = new KartPanel { Height = 50 + satirlar.Length * 26, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(18, 14, 18, 10) };
        kart.Controls.Add(yigin);
        return kart;
    }

    private static KartPanel Grafik(GrafikKontrolu grafik)
    {
        grafik.Dock = DockStyle.Fill;
        var kart = new KartPanel { Height = 360, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(18, 14, 18, 10) };
        kart.Controls.Add(grafik);
        return kart;
    }

    private void CsvKaydet()
    {
        byte[] dosya = [];
        if (!Arayuz.Dene(() => dosya = _istatistik.CsvOlustur()))
            return;

        using var pencere = new SaveFileDialog
        {
            Filter = "CSV dosyası (*.csv)|*.csv",
            FileName = IstatistikServisi.CsvDosyaAdi(DateTime.UtcNow),
            Title = "İstatistikleri kaydet",
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            File.WriteAllBytes(pencere.FileName, dosya);
            MessageBox.Show(this, "İstatistikler kaydedildi.", "CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Dosya kaydedilemedi: {h.Message}", "CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
