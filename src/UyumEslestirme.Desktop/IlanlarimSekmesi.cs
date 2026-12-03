using UyumEslestirme.Business;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Desktop;

// Kullanicinin kendi ilanlari (olustur, duzenle, kapat) ve bu ilanlara gelen basvurular (kabul, ret).
public sealed class IlanlarimSekmesi : UserControl
{
    private readonly IlanServisi _ilan;
    private readonly FlowLayoutPanel _liste = Arayuz.KartListesi();

    public IlanlarimSekmesi(IlanServisi ilan)
    {
        _ilan = ilan;

        var yeni = Tema.BirincilDugme("+ Yeni ilan");
        yeni.Width = 140;
        yeni.Dock = DockStyle.Left;
        yeni.Click += (_, _) => FormAc(null);
        var ust = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(0, 0, 0, 8) };
        ust.Controls.Add(yeni);

        Controls.Add(_liste);
        Controls.Add(ust);
        Controls.Add(Tema.SayfaBasligi("İlanlarım", "İlan verin, gelen başvuruları uyum yüzdesiyle görün ve yanıtlayın."));

        _liste.Resize += (_, _) => Arayuz.KartlariGenislet(_liste);
    }

    public void Yenile() => Arayuz.Dene(() =>
    {
        var ilanlar = _ilan.Ilanlarim();
        var gelenler = _ilan.Basvurular().Gelenler;

        _liste.SuspendLayout();
        Arayuz.ListeyiTemizle(_liste);

        _liste.Controls.Add(Arayuz.BolumBasligi($"Gelen başvurular ({gelenler.Count(b => b.Durum == BasvuruDurumu.Beklemede)} yanıt bekliyor)"));
        if (gelenler.Count == 0)
            _liste.Controls.Add(BosMetin("İlanlarınıza henüz başvuru yok."));
        foreach (var b in gelenler)
        {
            var satirlar = new List<string> { $"İlan: {b.IlanBasligi}", $"{b.Bolum ?? "Profil yok"}  ·  Başvuru: {b.Tarih.ToLocalTime():dd.MM.yyyy HH:mm}" };
            if (b.Mesaj is not null)
                satirlar.Add($"Mesaj: {b.Mesaj}");
            if (b.Eposta is not null)
                satirlar.Add($"İletişim: {b.Eposta}");
            _liste.Controls.Add(Arayuz.KisiKarti(b.KisiAdi, satirlar, b.UyumYuzdesi, BasvuruEylemleri(b)));
        }

        _liste.Controls.Add(Arayuz.BolumBasligi($"İlanlarım ({ilanlar.Count})"));
        if (ilanlar.Count == 0)
            _liste.Controls.Add(BosMetin("Henüz ilan vermediniz. \"+ Yeni ilan\" ile ilk ilanınızı oluşturun."));
        foreach (var i in ilanlar)
            _liste.Controls.Add(Arayuz.IlanKarti(i, IlanEylemleri(i)));

        _liste.ResumeLayout();
        Arayuz.KartlariGenislet(_liste);
    });

    private Control[] IlanEylemleri(IlanOzeti i)
    {
        if (!i.Aktif)
            return [Arayuz.DurumEtiketi("Kapatıldı", Tema.SolukMetin)];

        var duzenle = Tema.IkincilDugme("Düzenle");
        duzenle.AccessibleName = $"Düzenle: {i.Baslik}";
        duzenle.Click += (_, _) => FormAc(i);

        var kapat = Tema.IkincilDugme("Kapat");
        kapat.AccessibleName = $"İlanı kapat: {i.Baslik}";
        kapat.Click += (_, _) =>
        {
            var onay = MessageBox.Show(this,
                $"\"{i.Baslik}\" ilanı kapatılsın mı? İlan aramada görünmez, yanıt bekleyen başvurular sonuçlanır. Bu işlem geri alınamaz.",
                "İlanı kapat", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (onay == DialogResult.Yes)
                Islem(() => _ilan.Kapat(i.Id));
        };
        return [duzenle, kapat];
    }

    private Control[] BasvuruEylemleri(BasvuruOzeti b)
    {
        if (b.Durum != BasvuruDurumu.Beklemede)
            return [Arayuz.DurumEtiketi(IlanServisi.DurumAdi(b.Durum), Arayuz.DurumRengi(b.Durum))];

        var kabul = Tema.BirincilDugme("Kabul et");
        kabul.AccessibleName = $"Başvuruyu kabul et: {b.KisiAdi}";
        kabul.Click += (_, _) => Islem(() => _ilan.Yanitla(b.Id, kabul: true));

        var red = Tema.IkincilDugme("Reddet");
        red.AccessibleName = $"Başvuruyu reddet: {b.KisiAdi}";
        red.Click += (_, _) =>
        {
            var onay = MessageBox.Show(this, $"{b.KisiAdi} kişisinin başvurusu reddedilsin mi?", "Başvuruyu reddet",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (onay == DialogResult.Yes)
                Islem(() => _ilan.Yanitla(b.Id, kabul: false));
        };
        return [kabul, red];
    }

    private void FormAc(IlanOzeti? mevcut)
    {
        using var form = new IlanForm(_ilan, mevcut);
        if (form.ShowDialog(this) == DialogResult.OK)
            Yenile();
    }

    private static Label BosMetin(string metin)
    {
        var etiket = Tema.Etiket(metin, Tema.Kucuk, Tema.SolukMetin);
        etiket.Margin = new Padding(0, 0, 0, 8);
        return etiket;
    }

    private void Islem(Action islem)
    {
        if (Arayuz.Dene(islem))
            BeginInvoke(Yenile);
    }
}
