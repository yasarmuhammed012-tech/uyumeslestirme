using System.Globalization;
using UyumEslestirme.Business;

namespace UyumEslestirme.Web.Bilesenler;

// Grafikteki bir veri serisi. Sinif: CSS'teki renk sinifi (seri-1, seri-2).
public sealed record GrafikSerisi(string Ad, string Sinif, IReadOnlyList<int> Degerler);

public static class GrafikOlcegi
{
    // Olcek is katmanindan gelir: masaustu grafikleriyle ayni eksenler (0'dan baslar, yuvarlak adim).
    public static (int Ust, int Adim) Hesapla(int enBuyuk) => IstatistikServisi.EksenOlcegi(enBuyuk);

    // SVG koordinatlari kulturden bagimsiz yazilir (Turkcede ondalik ayraci virguldur).
    public static string S(double sayi) => sayi.ToString("0.##", CultureInfo.InvariantCulture);
}
