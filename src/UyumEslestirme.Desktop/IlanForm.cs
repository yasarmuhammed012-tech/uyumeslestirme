using UyumEslestirme.Business;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Desktop;

// Yeni ilan ve ilan duzenleme penceresi. Dogrulama IlanServisi icindedir; hata olursa pencere acik kalir.
public sealed class IlanForm : Form
{
    public IlanForm(IlanServisi ilan, IlanOzeti? mevcut = null)
    {
        Text = mevcut is null ? "Yeni ilan" : "İlanı düzenle";
        Font = Tema.Govde;
        BackColor = Color.White;
        ClientSize = new Size(520, 560);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var form = Tema.Yigin();
        form.Controls.Add(Tema.Etiket(Text, Tema.Baslik, Tema.Metin));
        var baslik = Tema.Alan(form, "Başlık", new TextBox { MaxLength = IlanServisi.AzamiBaslik, Text = mevcut?.Baslik ?? "" });
        var sehir = Tema.Alan(form, "Şehir", new TextBox { MaxLength = 60, Text = mevcut?.Sehir ?? "" });
        var kira = Tema.Alan(form, "Aylık kira (TL)", new NumericUpDown
        {
            Minimum = 0,
            Maximum = IlanServisi.AzamiKira,
            DecimalPlaces = 2,
            Increment = 250,
            ThousandsSeparator = true,
            Value = mevcut?.AylikKira ?? 0,
        });
        var tip = Tema.Alan(form, "Oda tipi", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList });
        foreach (var t in Enum.GetValues<OdaTipi>())
            tip.Items.Add(new Secenek<OdaTipi>(t, IlanServisi.OdaTipiAdi(t)));
        tip.SelectedIndex = (int)(mevcut?.OdaTipi ?? OdaTipi.TekKisilikOda);
        var aciklama = Tema.Alan(form, $"Açıklama ({IlanServisi.AsgariAciklama}-{IlanServisi.AzamiAciklama} karakter)", new TextBox
        {
            Multiline = true,
            Height = 120,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = IlanServisi.AzamiAciklama,
            Text = mevcut?.Aciklama ?? "",
        });

        var kaydet = Tema.BirincilDugme(mevcut is null ? "İlanı yayınla" : "Değişiklikleri kaydet");
        kaydet.Dock = DockStyle.Fill;
        kaydet.Margin = new Padding(0, 16, 0, 0);
        form.Controls.Add(kaydet);

        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(32, 24, 32, 20), AutoScroll = true };
        panel.Controls.Add(form);
        Controls.Add(panel);

        kaydet.Click += (_, _) =>
        {
            var girdi = new IlanGirdisi(baslik.Text, aciklama.Text, sehir.Text, kira.Value, ((Secenek<OdaTipi>)tip.SelectedItem!).Deger);
            var basarili = Arayuz.Dene(() =>
            {
                if (mevcut is null)
                    ilan.Olustur(girdi);
                else
                    ilan.Guncelle(mevcut.Id, girdi);
            });
            if (basarili)
                DialogResult = DialogResult.OK;
        };
    }
}

// ComboBox ogesi: ekranda Turkce ad, arkada deger.
internal sealed record Secenek<T>(T Deger, string Ad)
{
    public override string ToString() => Ad;
}

// Ilana basvururken istege bagli mesaj soran kucuk pencere.
internal sealed class BasvuruForm : Form
{
    public string? Mesaj { get; private set; }

    public BasvuruForm(string ilanBasligi)
    {
        Text = "İlana başvur";
        Font = Tema.Govde;
        BackColor = Color.White;
        ClientSize = new Size(460, 300);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var form = Tema.Yigin();
        form.Controls.Add(Tema.Etiket(ilanBasligi, Tema.AltBaslik, Tema.Metin, 390));
        var mesaj = Tema.Alan(form, "Kısa bir mesaj (isteğe bağlı)", new TextBox
        {
            Multiline = true,
            Height = 110,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = IlanServisi.AzamiBasvuruMesaji,
        });

        var gonder = Tema.BirincilDugme("Başvuruyu gönder");
        gonder.Dock = DockStyle.Fill;
        gonder.Margin = new Padding(0, 14, 0, 0);
        form.Controls.Add(gonder);

        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 20, 28, 16) };
        panel.Controls.Add(form);
        Controls.Add(panel);

        gonder.Click += (_, _) =>
        {
            Mesaj = mesaj.Text;
            DialogResult = DialogResult.OK;
        };
    }
}
