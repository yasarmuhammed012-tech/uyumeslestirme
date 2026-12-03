using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UyumEslestirme.Data;

namespace UyumEslestirme.Tests;

// Canli sunucudaki sorun: migration sirasinda kesilen surec "__EFMigrationsLock" tablosunda kilit satiri
// birakti, sonraki acilista Migrate() kilidi bekleyip takildi. Acilistaki temizlik adimi bunu cozer.
public sealed class MigrationKilidiTestleri : IDisposable
{
    private const string OncekiMigration = "20261126120000_Hafta9Bildirim";

    private readonly string _dosya = Path.Combine(Path.GetTempPath(), $"uyum-kilit-{Guid.NewGuid():N}.db");

    private UygulamaDbContext Ac() => new(new DbContextOptionsBuilder<UygulamaDbContext>()
        .UseSqlite($"Data Source={_dosya};Pooling=False").Options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_dosya);
    }

    // Kesilen sureci taklit eder: veritabani onceki haftanin semasinda, kilit satiri kalmis.
    private void YarimKalmisMigration()
    {
        using var db = Ac();
        db.GetService<IMigrator>().Migrate(OncekiMigration);
        db.Database.ExecuteSqlRaw($"INSERT INTO \"{MigrationKilidi.Tablo}\" (\"Id\", \"Timestamp\") VALUES (1, '2026-12-03 17:00:00')");
    }

    private int KilitSatiri()
    {
        using var baglanti = new SqliteConnection($"Data Source={_dosya};Pooling=False");
        baglanti.Open();
        using var komut = baglanti.CreateCommand();
        komut.CommandText = $"SELECT COUNT(*) FROM \"{MigrationKilidi.Tablo}\"";
        return Convert.ToInt32(komut.ExecuteScalar());
    }

    [Fact]
    public async Task Kalan_kilit_Migratei_bekletir_temizlik_sonrasi_migration_tamamlanir()
    {
        YarimKalmisMigration();

        // Hata: kilit satiri varken Migrate() bitmez (canli sunucudaki takilma).
        var takilan = Task.Run(() =>
        {
            using var db = Ac();
            db.Database.Migrate();
        });
        var ilk = await Task.WhenAny(takilan, Task.Delay(TimeSpan.FromSeconds(3)));
        Assert.NotSame(takilan, ilk);

        // Acilistaki temizlik adimi kilidi siler; bekleyen Migrate() de kilidi alip tamamlanir.
        using (var db = Ac())
            Assert.Equal(1, MigrationKilidi.EskiKilidiTemizle(db));
        await takilan.WaitAsync(TimeSpan.FromSeconds(60));

        using var son = Ac();
        Assert.Empty(son.Database.GetPendingMigrations());
        Assert.Equal(0, KilitSatiri());
    }

    [Fact]
    public async Task Acilis_sirasi_temizlik_sonra_Migrate_takilmadan_calisir()
    {
        YarimKalmisMigration();

        // VeritabaniHazirlayici'daki sira: once temizlik, sonra Migrate. Takilirsa 60 sn sonra TimeoutException.
        await Task.Run(() =>
        {
            using var db = Ac();
            Assert.Equal(1, MigrationKilidi.EskiKilidiTemizle(db));
            db.Database.Migrate();
        }).WaitAsync(TimeSpan.FromSeconds(60));

        using var son = Ac();
        Assert.Empty(son.Database.GetPendingMigrations());
        Assert.Contains(son.Database.GetAppliedMigrations(), m => m.EndsWith("_Hafta11Ilan"));
    }

    [Fact]
    public void Kilit_tablosu_yoksa_hicbir_sey_yapmaz_ve_tablo_olusturmaz()
    {
        using var db = Ac();

        Assert.Equal(0, MigrationKilidi.EskiKilidiTemizle(db));

        using var baglanti = new SqliteConnection($"Data Source={_dosya};Pooling=False");
        baglanti.Open();
        using var komut = baglanti.CreateCommand();
        komut.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table'";
        Assert.Equal(0L, Convert.ToInt64(komut.ExecuteScalar()));
    }

    [Fact]
    public void Kilit_yoksa_sifir_doner_ve_veriye_dokunmaz()
    {
        using var db = Ac();
        db.Database.Migrate();
        var sorular = VeriTohumlayici.SorulariTohumla(db).Count;

        Assert.Equal(0, MigrationKilidi.EskiKilidiTemizle(db));
        Assert.Equal(sorular, db.AnketSorulari.Count());
        // Baglanti disaridan acik birakildiysa acik kalir (EF'nin kendi baglanti yonetimi bozulmaz).
        db.Database.OpenConnection();
        MigrationKilidi.EskiKilidiTemizle(db);
        Assert.Equal(System.Data.ConnectionState.Open, db.Database.GetDbConnection().State);
        db.Database.CloseConnection();
    }
}
