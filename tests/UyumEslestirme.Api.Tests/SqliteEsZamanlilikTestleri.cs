using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using UyumEslestirme.Business;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Api.Tests;

// Hata: GitHub Actions'ta bildirim durumu ara sira "Bekliyor"da kaldi. Sunucu gunlugu: arka plandaki
// gondericinin kaydi "SQLite Error 5: database is locked" ile dustu, cunku ayni anda okuma yapiliyordu
// (rollback journal kipinde acik okuma yazmayi engeller). Duzeltme: sunucu acilista WAL kipine gecer.
// Bu test okumayi bilerek acik tutar; boylece sorun rastlantiya bagli olmadan her calistirmada sinanir.
public sealed class SqliteEsZamanlilikTestleri(Hafta9Fikstur f) : IClassFixture<Hafta9Fikstur>
{
    private const string Konu = "uyum-wal-test-konusu";

    private SqliteConnection Baglanti()
    {
        var b = new SqliteConnection($"Data Source={f.Fabrika.DbDosyasi};Pooling=False");
        b.Open();
        return b;
    }

    [Fact]
    public async Task Sunucu_veritabanini_WAL_kipinde_acar()
    {
        await f.Fabrika.Istemci().Http.GetAsync("/api/saglik");

        using var b = Baglanti();
        using var komut = b.CreateCommand();
        komut.CommandText = "PRAGMA journal_mode;";
        Assert.Equal("wal", Convert.ToString(komut.ExecuteScalar()));
    }

    [Fact]
    public async Task Acik_bir_okuma_varken_istek_ve_bildirim_durumu_kaydedilir()
    {
        var a = f.Fabrika.Istemci();
        var bIstemci = f.Fabrika.Istemci();
        var adB = $"B {Guid.NewGuid():N}";
        await a.HazirOgrenci($"wal-a-{Guid.NewGuid():N}@ornek.test", $"A {Guid.NewGuid():N}");
        await bIstemci.HazirOgrenci($"wal-b-{Guid.NewGuid():N}@ornek.test", adB);
        await Istemci.Basarili(await bIstemci.Http.PutAsJsonAsync("/api/bildirimler/tercihler", new BildirimTercihleri(true, true, Konu)));
        var bId = (await a.Al<List<AdayOzeti>>("/api/adaylar")).Single(x => x.AdSoyad == adB).KullaniciId;

        // Baska bir okuyucu (ornek: ayni anda listeleme yapan bir istek) okuma islemini acik tutuyor.
        using var okuyucu = Baglanti();
        using var islem = okuyucu.BeginTransaction(deferred: true);
        using (var komut = okuyucu.CreateCommand())
        {
            komut.Transaction = islem;
            komut.CommandText = "SELECT COUNT(*) FROM \"Bildirimler\";";
            komut.ExecuteScalar();
        }

        // Istek yazar (eslesme + bildirim), arka plandaki gonderici bildirim durumunu yazar.
        await Istemci.Basarili(await a.Http.PostAsJsonAsync("/api/eslesmeler", new IstekGonderIstegi(bId)));

        var sure = System.Diagnostics.Stopwatch.StartNew();
        BildirimOzeti? son = null;
        while (sure.Elapsed < TimeSpan.FromSeconds(20))
        {
            son = (await bIstemci.Al<List<BildirimOzeti>>("/api/bildirimler")).FirstOrDefault(x => x.Tur == BildirimTuru.EslesmeIstegi);
            if (son is { HariciDurum: not HariciGonderimDurumu.Bekliyor })
                break;
            await Task.Delay(100);
        }

        Assert.True(son?.HariciDurum == HariciGonderimDurumu.Gonderildi,
            $"Bildirim durumu: {son?.HariciDurum.ToString() ?? "yok"}. Sunucu günlüğü:{Environment.NewLine}{string.Join(Environment.NewLine, f.Fabrika.Gunluk)}");
        islem.Rollback();
    }
}
