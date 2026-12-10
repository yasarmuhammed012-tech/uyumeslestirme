using System.Net;
using System.Net.Http.Json;
using System.Text;
using UyumEslestirme.Business;

namespace UyumEslestirme.Api.Tests;

// Hafta 13: API'de hata senaryolari (bozuk veya eksik govde, olmayan kayit, gecersiz adres) ve
// ayni anda yapilan ters yonlu eslesme istekleri.
public sealed class Hafta13ApiTestleri(ApiFikstur f) : IClassFixture<ApiFikstur>
{
    private readonly ApiFabrikasi _api = f.Fabrika;
    private static string Eposta(string ad) => $"{ad}-{Guid.NewGuid():N}@ornek.test";

    private async Task<Istemci> Ogrenci()
    {
        var i = _api.Istemci();
        await i.HazirOgrenci(Eposta("h13"), $"H13 {Guid.NewGuid():N}");
        return i;
    }

    private static StringContent Json(string govde) => new(govde, Encoding.UTF8, "application/json");

    [Theory]
    [InlineData("{bozuk")]
    [InlineData("")]
    [InlineData("{\"baslik\": \"Kampüse yakın oda\"}")]
    [InlineData("{\"baslik\": null, \"aciklama\": \"Eşyalı, faturalar dahil, sessiz ev.\", \"sehir\": \"Bingöl\", \"aylikKira\": 3000, \"odaTipi\": 0}")]
    [InlineData("{\"baslik\": \"Kampüse yakın oda\", \"aciklama\": \"Eşyalı, faturalar dahil, sessiz ev.\", \"sehir\": \"Bingöl\", \"aylikKira\": \"çok\", \"odaTipi\": 0}")]
    public async Task Bozuk_eksik_veya_null_alanli_govde_400_doner_kayit_olusmaz(string govde)
    {
        var o = await Ogrenci();
        var y = await o.Http.PostAsync("/api/ilanlar", Json(govde));
        Assert.Equal(HttpStatusCode.BadRequest, y.StatusCode);
        Assert.Empty(await o.Al<List<IlanOzeti>>("/api/ilanlar/benim"));
    }

    [Fact]
    public async Task Olmayan_ilan_400_olmayan_basvuru_ve_istek_403_doner()
    {
        var o = await Ogrenci();
        Assert.Contains("bulunamadı", await Istemci.HataMesaji(await o.Http.GetAsync("/api/ilanlar/999999"), HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.Forbidden, (await o.Http.PostAsync("/api/basvurular/999999/kabul", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await o.Http.DeleteAsync("/api/eslesmeler/999999")).StatusCode);
    }

    [Theory]
    [InlineData("/api/ilanlar/abc")]
    [InlineData("/api/eslesmeler/abc/kabul")]
    [InlineData("/api/olmayan-uc")]
    public async Task Gecersiz_api_adresi_404_doner_web_sayfasi_donmez(string adres)
    {
        var o = await Ogrenci();
        var y = await o.Http.GetAsync(adres);
        Assert.Equal(HttpStatusCode.NotFound, y.StatusCode);
        Assert.DoesNotContain("<html", await y.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    // Hafta 13 hatasi: iki kisi ayni anda birbirine istek gonderince ikisi de "aralarinda istek yok"
    // kontrolunu gecip iki satir olusabiliyordu. Kac istek ayni anda gelirse gelsin aralarinda tek kayit kalmali.
    [Fact]
    public async Task Ayni_anda_ters_yonlu_istekler_tek_eslesme_kaydi_birakir()
    {
        for (var tur = 0; tur < 5; tur++)
        {
            var (aAdi, bAdi) = ($"Yarış A {Guid.NewGuid():N}", $"Yarış B {Guid.NewGuid():N}");
            var a = _api.Istemci();
            var b = _api.Istemci();
            await a.HazirOgrenci(Eposta("yaris-a"), aAdi);
            await b.HazirOgrenci(Eposta("yaris-b"), bAdi);
            var bId = (await a.Al<List<AdayOzeti>>("/api/adaylar")).Single(x => x.AdSoyad == bAdi).KullaniciId;
            var aId = (await b.Al<List<AdayOzeti>>("/api/adaylar")).Single(x => x.AdSoyad == aAdi).KullaniciId;

            var yanitlar = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => i % 2 == 0
                ? a.Http.PostAsJsonAsync("/api/eslesmeler", new IstekGonderIstegi(bId))
                : b.Http.PostAsJsonAsync("/api/eslesmeler", new IstekGonderIstegi(aId))));

            Assert.All(yanitlar, y => Assert.Contains(y.StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.BadRequest, HttpStatusCode.Conflict }));
            var l = await a.Al<EslesmeListeleri>("/api/eslesmeler");
            Assert.Equal(1, l.GelenIstekler.Count + l.GonderilenIstekler.Count + l.Eslesmeler.Count);
        }
    }
}
