using System.Net;
using System.Net.Http.Json;
using UyumEslestirme.Business;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Api.Tests;

// Hafta 11: ilan ve basvuru uclari. Kurallar is katmaninda; burada HTTP durum kodlari, sorgu
// parametreleri (kulturden bagimsiz ondalik, enum) ve token'dan gelen kimligin kullanildigi sinanir.
// Her test kendine ozgu bir sehir adi kullanir, boylece paylasilan veritabaninda birbirini etkilemez.
public sealed class Hafta11ApiTestleri(ApiFikstur f) : IClassFixture<ApiFikstur>
{
    private readonly ApiFabrikasi _api = f.Fabrika;
    private static string Eposta(string ad) => $"{ad}-{Guid.NewGuid():N}@ornek.test";
    private static string Sehir() => $"Şehir {Guid.NewGuid():N}"[..14];

    private static IlanGirdisi Girdi(string sehir, decimal kira = 3000, OdaTipi tip = OdaTipi.TekKisilikOda, string baslik = "Kampüse yakın oda") =>
        new(baslik, "Eşyalı, faturalar dahil, sessiz bir ev arkadaşı arıyorum.", sehir, kira, tip);

    private async Task<(Istemci Sahip, Istemci Ogrenci, string SahipEposta, string OgrenciEposta)> IkiOgrenci()
    {
        var (se, oe) = (Eposta("sahip"), Eposta("ogrenci"));
        var sahip = _api.Istemci();
        var ogrenci = _api.Istemci();
        await sahip.HazirOgrenci(se, "İlan Sahibi");
        await ogrenci.HazirOgrenci(oe, "Başvuran Öğrenci");
        return (sahip, ogrenci, se, oe);
    }

    private static async Task<int> IlanVer(Istemci i, IlanGirdisi girdi)
    {
        var y = await i.Http.PostAsJsonAsync("/api/ilanlar", girdi);
        Assert.Equal(HttpStatusCode.Created, y.StatusCode);
        var id = (await y.Content.ReadFromJsonAsync<IlanOlusturmaYaniti>())!.Id;
        Assert.Equal($"/api/ilanlar/{id}", y.Headers.Location?.OriginalString);
        return id;
    }

    [Fact]
    public async Task Ilan_ver_basvur_kabul_et_kapat_akisi()
    {
        var (sahip, ogrenci, sahipEposta, ogrenciEposta) = await IkiOgrenci();
        var sehir = Sehir();
        var id = await IlanVer(sahip, Girdi(sehir));

        // Ogrenci arar ve basvurur; sahibin e-postasi henuz gorunmez.
        var bulunan = Assert.Single(await ogrenci.Al<List<IlanOzeti>>($"/api/ilanlar?sehir={Uri.EscapeDataString(sehir.ToUpperInvariant())}"));
        Assert.Equal(id, bulunan.Id);
        Assert.Null(bulunan.SahipEposta);
        Assert.DoesNotContain(sahipEposta, await ogrenci.Http.GetStringAsync($"/api/ilanlar/{id}"));
        await Istemci.Basarili(await ogrenci.Http.PostAsJsonAsync($"/api/ilanlar/{id}/basvurular", new BasvuruIstegi("Merhaba")));

        // Sahip bildirimi ve basvuruyu gorur.
        Assert.Contains(await sahip.Al<List<BildirimOzeti>>("/api/bildirimler"), b => b.Tur == BildirimTuru.IlanBasvurusu);
        var gelen = Assert.Single(await sahip.Al<List<BasvuruOzeti>>($"/api/ilanlar/{id}/basvurular"));
        Assert.Equal("Başvuran Öğrenci", gelen.KisiAdi);
        Assert.Equal(100, gelen.UyumYuzdesi);
        Assert.Null(gelen.Eposta);

        await Istemci.Basarili(await sahip.Http.PostAsync($"/api/basvurular/{gelen.Id}/kabul", null));

        // Kabulden sonra iki taraf da birbirinin e-postasini gorur, basvurana bildirim gider.
        Assert.Equal(ogrenciEposta, Assert.Single((await sahip.Al<BasvuruListeleri>("/api/basvurular")).Gelenler).Eposta);
        var giden = Assert.Single((await ogrenci.Al<BasvuruListeleri>("/api/basvurular")).Gidenler);
        Assert.Equal(BasvuruDurumu.Kabul, giden.Durum);
        Assert.Equal(sahipEposta, giden.Eposta);
        Assert.Contains(await ogrenci.Al<List<BildirimOzeti>>("/api/bildirimler"), b => b.Tur == BildirimTuru.BasvuruYaniti);

        await Istemci.Basarili(await sahip.Http.PostAsync($"/api/ilanlar/{id}/kapat", null));
        Assert.Empty(await ogrenci.Al<List<IlanOzeti>>($"/api/ilanlar?sehir={Uri.EscapeDataString(sehir)}"));
        Assert.False(Assert.Single(await sahip.Al<List<IlanOzeti>>("/api/ilanlar/benim")).Aktif);
    }

    [Fact]
    public async Task Kira_araligi_ve_oda_tipi_sorgu_parametreleriyle_suzulur()
    {
        var (sahip, ogrenci, _, _) = await IkiOgrenci();
        var sehir = Sehir();
        await IlanVer(sahip, Girdi(sehir, 2000, OdaTipi.PaylasimliOda, "Ucuz paylaşımlı oda"));
        await IlanVer(sahip, Girdi(sehir, 3250.5m, OdaTipi.Studyo, "Orta fiyatlı stüdyo"));
        await IlanVer(sahip, Girdi(sehir, 9000, OdaTipi.TumEv, "Pahalı ev"));

        async Task<List<string>> Ara(string sorgu) =>
            (await ogrenci.Al<List<IlanOzeti>>($"/api/ilanlar?sehir={Uri.EscapeDataString(sehir)}&{sorgu}")).Select(i => i.Baslik).Order().ToList();

        // Ondalik sayi kulturden bagimsiz (nokta ile) gonderilir.
        Assert.Equal(["Orta fiyatlı stüdyo"], await Ara("enAzKira=3250.5&enFazlaKira=3250.5"));
        Assert.Equal(["Orta fiyatlı stüdyo", "Ucuz paylaşımlı oda"], await Ara("enFazlaKira=5000"));
        Assert.Equal(["Pahalı ev"], await Ara($"odaTipi={(int)OdaTipi.TumEv}"));
        Assert.Equal(["Pahalı ev"], await Ara("odaTipi=TumEv"));
        Assert.Contains(sehir, await ogrenci.Al<List<string>>("/api/ilanlar/sehirler"));

        var hata = await Istemci.HataMesaji(await ogrenci.Http.GetAsync("/api/ilanlar?enAzKira=5000&enFazlaKira=100"), HttpStatusCode.BadRequest);
        Assert.Contains("En az kira", hata);
        await Istemci.HataMesaji(await ogrenci.Http.GetAsync("/api/ilanlar?odaTipi=99"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Baskasinin_ilani_ve_basvurusu_uzerinde_islem_403_doner()
    {
        var (sahip, ogrenci, _, _) = await IkiOgrenci();
        var id = await IlanVer(sahip, Girdi(Sehir()));
        await Istemci.Basarili(await ogrenci.Http.PostAsJsonAsync($"/api/ilanlar/{id}/basvurular", new BasvuruIstegi(null)));
        var basvuruId = Assert.Single((await ogrenci.Al<BasvuruListeleri>("/api/basvurular")).Gidenler).Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await ogrenci.Http.PutAsJsonAsync($"/api/ilanlar/{id}", Girdi("Başka şehir"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ogrenci.Http.PostAsync($"/api/ilanlar/{id}/kapat", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ogrenci.Http.GetAsync($"/api/ilanlar/{id}/basvurular")).StatusCode);
        // Basvuran kendi basvurusunu kabul edemez; sahip de baskasinin basvurusunu geri cekemez.
        Assert.Equal(HttpStatusCode.Forbidden, (await ogrenci.Http.PostAsync($"/api/basvurular/{basvuruId}/kabul", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sahip.Http.DeleteAsync($"/api/basvurular/{basvuruId}")).StatusCode);

        // Basvuran geri cekebilir; sonra ayni ilana yeniden basvuramaz.
        await Istemci.Basarili(await ogrenci.Http.DeleteAsync($"/api/basvurular/{basvuruId}"));
        Assert.Equal(BasvuruDurumu.GeriCekildi, Assert.Single((await ogrenci.Al<BasvuruListeleri>("/api/basvurular")).Gidenler).Durum);
        await Istemci.HataMesaji(await ogrenci.Http.PostAsJsonAsync($"/api/ilanlar/{id}/basvurular", new BasvuruIstegi(null)), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Is_kurali_ihlalleri_400_ve_anlasilir_mesaj_doner()
    {
        var (sahip, ogrenci, _, _) = await IkiOgrenci();
        var id = await IlanVer(sahip, Girdi(Sehir()));

        Assert.Contains("Kendi ilanınıza", await Istemci.HataMesaji(
            await sahip.Http.PostAsJsonAsync($"/api/ilanlar/{id}/basvurular", new BasvuruIstegi(null)), HttpStatusCode.BadRequest));

        await Istemci.Basarili(await ogrenci.Http.PostAsJsonAsync($"/api/ilanlar/{id}/basvurular", new BasvuruIstegi(null)));
        Assert.Contains("zaten başvurdunuz", await Istemci.HataMesaji(
            await ogrenci.Http.PostAsJsonAsync($"/api/ilanlar/{id}/basvurular", new BasvuruIstegi(null)), HttpStatusCode.BadRequest));

        Assert.Contains("Başlık", await Istemci.HataMesaji(
            await sahip.Http.PostAsJsonAsync("/api/ilanlar", Girdi("Bingöl", baslik: "Oda")), HttpStatusCode.BadRequest));
        Assert.Contains("kira", await Istemci.HataMesaji(
            await sahip.Http.PostAsJsonAsync("/api/ilanlar", Girdi("Bingöl", kira: 0)), HttpStatusCode.BadRequest));

        var ikinciIlan = await IlanVer(sahip, Girdi(Sehir()));
        await Istemci.Basarili(await sahip.Http.PostAsync($"/api/ilanlar/{ikinciIlan}/kapat", null));
        Assert.Contains("kapatılmış", await Istemci.HataMesaji(
            await ogrenci.Http.PostAsJsonAsync($"/api/ilanlar/{ikinciIlan}/basvurular", new BasvuruIstegi(null)), HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Giris_yapmadan_ilan_uclari_401_doner()
    {
        var anonim = _api.Istemci();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.Http.GetAsync("/api/ilanlar")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.Http.PostAsJsonAsync("/api/ilanlar", Girdi("Bingöl"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.Http.GetAsync("/api/basvurular")).StatusCode);
    }

    [Fact]
    public async Task Ilan_bildirimi_tercihi_kaydedilir_eski_istemci_alani_gondermezse_acik_kalir()
    {
        var i = _api.Istemci();
        await i.HazirOgrenci(Eposta("tercih"), "Tercih Deneme");

        await Istemci.Basarili(await i.Http.PutAsJsonAsync("/api/bildirimler/tercihler", new BildirimTercihleri(true, true, null, IlanBildirimi: false)));
        Assert.False((await i.Al<BildirimTercihleri>("/api/bildirimler/tercihler")).IlanBildirimi);

        // Hafta 9 istemcisi IlanBildirimi alanini bilmez.
        await Istemci.Basarili(await i.Http.PutAsJsonAsync("/api/bildirimler/tercihler", new { eslesmeBildirimi = true, mesajBildirimi = true, telefonKonusu = (string?)null }));
        Assert.True((await i.Al<BildirimTercihleri>("/api/bildirimler/tercihler")).IlanBildirimi);
    }
}
