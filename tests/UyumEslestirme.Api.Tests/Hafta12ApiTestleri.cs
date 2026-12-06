using System.Net;
using System.Net.Http.Json;
using System.Text;
using UyumEslestirme.Business;

namespace UyumEslestirme.Api.Tests;

// Hafta 12: istatistik ve CSV uclari. Yetki (401/403), yanit icerigi ve dosya bicimi sinanir.
// Kendi sunucusu vardir: sayilar baska test sinifinin verisinden etkilenmez.
public sealed class Hafta12ApiTestleri(ApiFikstur f) : IClassFixture<ApiFikstur>
{
    private readonly ApiFabrikasi _api = f.Fabrika;

    private async Task<Istemci> Yonetici()
    {
        var i = _api.Istemci();
        await i.GirisYap(ApiFabrikasi.YoneticiEposta, ApiFabrikasi.YoneticiParola);
        return i;
    }

    [Fact]
    public async Task Yonetici_istatistikleri_alir_kisisel_bilgi_yoktur()
    {
        var (ae, be) = ($"ist-a-{Guid.NewGuid():N}@ornek.test", $"ist-b-{Guid.NewGuid():N}@ornek.test");
        var a = _api.Istemci();
        var b = _api.Istemci();
        await a.HazirOgrenci(ae, "İstatistik Ayşe");
        await b.HazirOgrenci(be, "İstatistik Burak");
        var bId = (await a.Al<List<AdayOzeti>>("/api/adaylar")).Single(x => x.AdSoyad == "İstatistik Burak").KullaniciId;
        await Istemci.Basarili(await a.Http.PostAsJsonAsync("/api/eslesmeler", new IstekGonderIstegi(bId)));
        var gelen = Assert.Single((await b.Al<EslesmeListeleri>("/api/eslesmeler")).GelenIstekler);
        await Istemci.Basarili(await b.Http.PostAsync($"/api/eslesmeler/{gelen.EslesmeId}/kabul", null));

        var y = await Yonetici();
        var ham = await y.Http.GetStringAsync("/api/yonetim/istatistikler");
        var o = (await y.Al<IstatistikOzeti>("/api/yonetim/istatistikler"));

        Assert.True(o.Kullanicilar.Ogrenci >= 2);
        Assert.True(o.Eslesmeler.Kabul >= 1);
        Assert.NotNull(o.Eslesmeler.KabulOrani);
        Assert.Equal(5, o.UyumDagilimi.Count);
        Assert.Equal(IstatistikServisi.HaftaSayisi, o.Haftalik.Count);
        foreach (var gizli in new[] { ae, be, "İstatistik Ayşe", "İstatistik Burak", ApiFabrikasi.YoneticiEposta })
            Assert.DoesNotContain(gizli, ham);
    }

    [Fact]
    public async Task Ogrenci_403_girissiz_401_alir()
    {
        var o = _api.Istemci();
        await o.HazirOgrenci($"ist-ogr-{Guid.NewGuid():N}@ornek.test", "Yetkisiz Öğrenci");
        Assert.Equal(HttpStatusCode.Forbidden, (await o.Http.GetAsync("/api/yonetim/istatistikler")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await o.Http.GetAsync("/api/yonetim/istatistikler/csv")).StatusCode);

        var anonim = _api.Istemci();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.Http.GetAsync("/api/yonetim/istatistikler")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.Http.GetAsync("/api/yonetim/istatistikler/csv")).StatusCode);
    }

    [Fact]
    public async Task Csv_dosya_olarak_iner_BOM_ve_Turkce_basliklarla()
    {
        var y = await Yonetici();
        var yanit = await y.Http.GetAsync("/api/yonetim/istatistikler/csv");
        await Istemci.Basarili(yanit);

        Assert.Equal("text/csv", yanit.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", yanit.Content.Headers.ContentType?.CharSet);
        Assert.Matches(@"^uyum-istatistikleri-\d{4}-\d{2}-\d{2}\.csv$", yanit.Content.Headers.ContentDisposition?.FileNameStar ?? yanit.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        var bayt = await yanit.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bayt[..3]);
        var metin = new UTF8Encoding(false).GetString(bayt, 3, bayt.Length - 3);
        Assert.StartsWith("Bölüm;Metrik;Değer\r\n", metin);
        Assert.Contains("Kullanıcılar;Yönetici;1", metin);
        Assert.Contains("İlan;Başvuru kabul oranı (%);", metin);
        Assert.DoesNotContain(ApiFabrikasi.YoneticiEposta, metin);
    }
}
