using System.Drawing.Drawing2D;
using UyumEslestirme.Business;

namespace UyumEslestirme.Desktop;

internal sealed record GrafikSerisi(string Ad, Color Renk, IReadOnlyList<int> Degerler);

// Cubuk veya cizgi grafik (GDI+). Web grafikleriyle ayni kurallar: y ekseni 0'dan baslar ve
// is katmanindaki ayni yuvarlak olcegi kullanir, eksenlerin basligi vardir, tum degerler 0 ise
// grafik yerine "Henuz veri yok." yazar. Ekran okuyucu icin veriler AccessibleDescription'da.
internal sealed class GrafikKontrolu : Control
{
    public enum Tur { Cubuk, Cizgi }

    private const int Sol = 56, Ust = 34, Sag = 20, Alt = 64;

    private readonly Tur _tur;
    private readonly string _baslik, _xEkseni, _yEkseni;
    private readonly IReadOnlyList<string> _kategoriler;
    private readonly IReadOnlyList<GrafikSerisi> _seriler;

    public GrafikKontrolu(Tur tur, string baslik, string xEkseni, string yEkseni, IReadOnlyList<string> kategoriler, IReadOnlyList<GrafikSerisi> seriler)
    {
        (_tur, _baslik, _xEkseni, _yEkseni, _kategoriler, _seriler) = (tur, baslik, xEkseni, yEkseni, kategoriler, seriler);
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;
        Font = Tema.Kucuk;
        AccessibleName = baslik;
        AccessibleDescription = string.Join("; ", kategoriler.Select((k, i) => $"{k}: " + string.Join(", ", seriler.Select(s => $"{s.Ad} {s.Degerler[i]}"))));
    }

    private bool VeriYok => _kategoriler.Count == 0 || _seriler.Count == 0 || _seriler.All(s => s.Degerler.All(d => d == 0));

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        TextRenderer.DrawText(g, _baslik, Tema.KucukKalin, new Point(0, 4), Tema.Metin);

        if (VeriYok)
        {
            TextRenderer.DrawText(g, "Henüz veri yok.", Tema.Govde, ClientRectangle, Tema.SolukMetin,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var alan = new Rectangle(Sol, Ust, Math.Max(10, Width - Sol - Sag), Math.Max(10, Height - Ust - Alt));
        var (ust, adim) = IstatistikServisi.EksenOlcegi(_seriler.SelectMany(s => s.Degerler).Max());
        float Y(int d) => alan.Bottom - (float)alan.Height * d / ust;

        using var izgara = new Pen(Tema.Kenar);
        using var eksen = new Pen(Tema.SolukMetin, 1.2f);
        for (var d = 0; d <= ust; d += adim)
        {
            var y = Y(d);
            g.DrawLine(izgara, alan.Left, y, alan.Right, y);
            TextRenderer.DrawText(g, d.ToString(), Font, new Rectangle(0, (int)y - 9, Sol - 8, 18), Tema.SolukMetin,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
        g.DrawLine(eksen, alan.Left, alan.Top, alan.Left, alan.Bottom);
        g.DrawLine(eksen, alan.Left, alan.Bottom, alan.Right, alan.Bottom);

        if (_tur == Tur.Cubuk)
            CubuklariCiz(g, alan, Y);
        else
            CizgileriCiz(g, alan, Y);

        // Eksen basliklari ve lejant.
        TextRenderer.DrawText(g, _xEkseni, Tema.KucukKalin, new Rectangle(alan.Left, alan.Bottom + 22, alan.Width, 18), Tema.Metin, TextFormatFlags.HorizontalCenter);
        var durum = g.Save();
        g.TranslateTransform(4, alan.Top + alan.Height / 2f);
        g.RotateTransform(-90);
        using (var firca = new SolidBrush(Tema.Metin))
        using (var bicim = new StringFormat { Alignment = StringAlignment.Center })
            g.DrawString(_yEkseni, Tema.KucukKalin, firca, 0, 0, bicim);
        g.Restore(durum);

        var x = alan.Left;
        foreach (var s in _seriler)
        {
            using var f = new SolidBrush(s.Renk);
            g.FillRectangle(f, x, alan.Bottom + 46, 12, 12);
            TextRenderer.DrawText(g, s.Ad, Font, new Point(x + 16, alan.Bottom + 44), Tema.SolukMetin);
            x += 24 + TextRenderer.MeasureText(s.Ad, Font).Width;
        }
    }

    private void CubuklariCiz(Graphics g, Rectangle alan, Func<int, float> y)
    {
        var grup = (float)alan.Width / _kategoriler.Count;
        var cubuk = Math.Min(36f, grup * 0.7f / _seriler.Count);
        for (var k = 0; k < _kategoriler.Count; k++)
        {
            var merkez = alan.Left + grup * (k + 0.5f);
            var bas = merkez - cubuk * _seriler.Count / 2;
            for (var s = 0; s < _seriler.Count; s++)
            {
                var deger = _seriler[s].Degerler[k];
                var ustY = y(deger);
                using var f = new SolidBrush(_seriler[s].Renk);
                g.FillRectangle(f, bas + s * cubuk + 1, ustY, cubuk - 2, alan.Bottom - ustY);
                TextRenderer.DrawText(g, deger.ToString(), Font, new Rectangle((int)(bas + s * cubuk) - 10, (int)ustY - 18, (int)cubuk + 20, 16),
                    Tema.Metin, TextFormatFlags.HorizontalCenter);
            }
            TextRenderer.DrawText(g, _kategoriler[k], Font, new Rectangle((int)(merkez - grup / 2), alan.Bottom + 4, (int)grup, 18),
                Tema.SolukMetin, TextFormatFlags.HorizontalCenter);
        }
    }

    private void CizgileriCiz(Graphics g, Rectangle alan, Func<int, float> y)
    {
        float X(int i) => _kategoriler.Count == 1 ? alan.Left + alan.Width / 2f : alan.Left + 12 + (alan.Width - 24f) * i / (_kategoriler.Count - 1);
        var etiketAdimi = Math.Max(1, (int)Math.Ceiling(_kategoriler.Count / 8.0));
        for (var k = 0; k < _kategoriler.Count; k += etiketAdimi)
            TextRenderer.DrawText(g, _kategoriler[k], Font, new Rectangle((int)X(k) - 30, alan.Bottom + 4, 60, 18), Tema.SolukMetin, TextFormatFlags.HorizontalCenter);

        foreach (var s in _seriler)
        {
            var noktalar = s.Degerler.Select((d, i) => new PointF(X(i), y(d))).ToArray();
            using var kalem = new Pen(s.Renk, 2.5f);
            using var f = new SolidBrush(s.Renk);
            if (noktalar.Length > 1)
                g.DrawLines(kalem, noktalar);
            foreach (var p in noktalar)
                g.FillEllipse(f, p.X - 4, p.Y - 4, 8, 8);
        }
    }
}
