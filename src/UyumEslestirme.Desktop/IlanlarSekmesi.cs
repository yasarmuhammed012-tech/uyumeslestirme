using UyumEslestirme.Business;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Desktop;

// Ilan arama (sehir, kira araligi, oda tipi), ilana basvurma ve kullanicinin kendi basvurulari.
public sealed class IlanlarSekmesi : UserControl
{
    private const string Tumu = "Tümü";

    private readonly IlanServisi _ilan;
    private readonly ComboBox _sehir = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly NumericUpDown _enAz = KiraKutusu();
    private readonly NumericUpDown _enFazla = KiraKutusu();
    private readonly ComboBox _tip = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly FlowLayoutPanel _liste = Arayuz.KartListesi();

    public IlanlarSekmesi(IlanServisi ilan)
    {
        _ilan = ilan;

        _tip.Items.Add(Tumu);
        foreach (var t in Enum.GetValues<OdaTipi>())
            _tip.Items.Add(new Secenek<OdaTipi>(t, IlanServisi.OdaTipiAdi(t)));
        _tip.SelectedIndex = 0;

        var ara = Tema.BirincilDugme("Ara");
        ara.Click += (_, _) => Listele();
        var temizle = Tema.IkincilDugme("Temizle");
        temizle.Click += (_, _) =>
        {
            _sehir.SelectedIndex = 0;
            _enAz.Value = 0;
            _enFazla.Value = 0;
            _tip.SelectedIndex = 0;
            Listele();
        };

        var filtre = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, WrapContents = false };
        filtre.Controls.Add(FiltreAlani("Şehir", _sehir));
        filtre.Controls.Add(FiltreAlani("En az kira (TL)", _enAz));
        filtre.Controls.Add(FiltreAlani("En fazla kira (0 = sınırsız)", _enFazla));
        filtre.Controls.Add(FiltreAlani("Oda tipi", _tip));
        ara.Margin = new Padding(0, 22, 6, 0);
        temizle.Margin = new Padding(0, 22, 0, 0);
        filtre.Controls.Add(ara);
        filtre.Controls.Add(temizle);

        Controls.Add(_liste);
        Controls.Add(filtre);
        Controls.Add(Tema.SayfaBasligi("İlanlar", "Oda ve ev ilanlarını arayın, beğendiğiniz ilana başvurun. Kabulde iletişim bilgisi görünür."));

        _liste.Resize += (_, _) => Arayuz.KartlariGenislet(_liste);
    }

    private static NumericUpDown KiraKutusu() => new()
    {
        Minimum = 0,
        Maximum = IlanServisi.AzamiKira,
        Increment = 250,
        ThousandsSeparator = true,
        Width = 150,
    };

    private static Control FiltreAlani(string etiket, Control alan)
    {
        var yigin = Tema.Yigin();
        yigin.Dock = DockStyle.None;
        yigin.Margin = new Padding(0, 0, 12, 0);
        yigin.Controls.Add(Tema.Etiket(etiket, Tema.KucukKalin, Tema.SolukMetin));
        alan.Margin = new Padding(0);
        yigin.Controls.Add(alan);
        return yigin;
    }

    // Sayfa acilinca: sehir listesi yenilenir, secim korunur.
    public void Yenile() => Arayuz.Dene(() =>
    {
        var secili = _sehir.SelectedItem as string;
        var sehirler = _ilan.Sehirler();
        _sehir.Items.Clear();
        _sehir.Items.Add(Tumu);
        foreach (var s in sehirler)
            _sehir.Items.Add(s);
        _sehir.SelectedItem = secili is not null && sehirler.Contains(secili) ? secili : Tumu;
        Listele();
    });

    private IlanAramasi Arama() => new(
        _sehir.SelectedItem is string s && s != Tumu ? s : null,
        _enAz.Value > 0 ? _enAz.Value : null,
        _enFazla.Value > 0 ? _enFazla.Value : null,
        (_tip.SelectedItem as Secenek<OdaTipi>)?.Deger);

    private void Listele() => Arayuz.Dene(() =>
    {
        var ilanlar = _ilan.Ara(Arama());
        var basvurular = _ilan.Basvurular().Gidenler;

        _liste.SuspendLayout();
        Arayuz.ListeyiTemizle(_liste);

        _liste.Controls.Add(Arayuz.BolumBasligi($"Açık ilanlar ({ilanlar.Count})"));
        if (ilanlar.Count == 0)
            _liste.Controls.Add(BosMetin("Bu ölçütlere uyan açık ilan yok. Filtreleri genişletmeyi deneyin."));
        foreach (var i in ilanlar)
            _liste.Controls.Add(Arayuz.IlanKarti(i, IlanEylemleri(i)));

        _liste.Controls.Add(Arayuz.BolumBasligi($"Başvurularım ({basvurular.Count})"));
        if (basvurular.Count == 0)
            _liste.Controls.Add(BosMetin("Henüz bir ilana başvurmadınız."));
        foreach (var b in basvurular)
        {
            var satirlar = new List<string> { $"{b.Sehir}  ·  {IlanServisi.KiraMetni(b.AylikKira)}  ·  İlan sahibi: {b.KisiAdi}" };
            if (b.Mesaj is not null)
                satirlar.Add($"Mesajınız: {b.Mesaj}");
            if (b.Eposta is not null)
                satirlar.Add($"İletişim: {b.Eposta}");
            var eylemler = new List<Control> { Arayuz.DurumEtiketi(IlanServisi.DurumAdi(b.Durum), Arayuz.DurumRengi(b.Durum)) };
            if (b.Durum == BasvuruDurumu.Beklemede)
                eylemler.Add(GeriCekDugmesi(b.Id, b.IlanBasligi));
            _liste.Controls.Add(Arayuz.KisiKarti(b.IlanBasligi, satirlar, b.UyumYuzdesi, [.. eylemler]));
        }

        _liste.ResumeLayout();
        Arayuz.KartlariGenislet(_liste);
    });

    private Control[] IlanEylemleri(IlanOzeti i)
    {
        if (i.Benim)
            return [Arayuz.DurumEtiketi("Sizin ilanınız", Tema.SolukMetin)];
        if (i.BasvurumDurumu is { } durum)
        {
            var etiket = Arayuz.DurumEtiketi(IlanServisi.DurumAdi(durum), Arayuz.DurumRengi(durum));
            return durum == BasvuruDurumu.Beklemede ? [etiket, GeriCekDugmesi(i.BasvurumId!.Value, i.Baslik)] : [etiket];
        }

        var basvur = Tema.BirincilDugme("Başvur");
        basvur.AccessibleName = $"Başvur: {i.Baslik}";
        basvur.Click += (_, _) =>
        {
            using var form = new BasvuruForm(i.Baslik);
            if (form.ShowDialog(this) == DialogResult.OK)
                Islem(() => _ilan.Basvur(i.Id, form.Mesaj));
        };
        return [basvur];
    }

    private Button GeriCekDugmesi(int basvuruId, string baslik)
    {
        var dugme = Tema.IkincilDugme("Geri çek");
        dugme.AccessibleName = $"Başvuruyu geri çek: {baslik}";
        dugme.Click += (_, _) =>
        {
            var onay = MessageBox.Show(this, $"\"{baslik}\" ilanına başvurunuz geri çekilsin mi? Aynı ilana yeniden başvuramazsınız.",
                "Başvuruyu geri çek", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (onay == DialogResult.Yes)
                Islem(() => _ilan.GeriCek(basvuruId));
        };
        return dugme;
    }

    private static Label BosMetin(string metin)
    {
        var etiket = Tema.Etiket(metin, Tema.Kucuk, Tema.SolukMetin);
        etiket.Margin = new Padding(0, 0, 0, 8);
        return etiket;
    }

    // Liste, tiklanan dugmenin kendi olayi bittikten sonra yeniden kurulur.
    private void Islem(Action islem)
    {
        if (Arayuz.Dene(islem))
            BeginInvoke(Listele);
    }
}
