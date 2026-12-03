using System.Data;
using Microsoft.EntityFrameworkCore;

namespace UyumEslestirme.Data;

// EF Core, migration uygularken "__EFMigrationsLock" tablosuna tek bir kilit satiri yazar ve is bitince siler.
// Surec migration sirasinda kesilirse (ornek: barindirma ortami uygulamayi durdurdu) satir kalir; sonraki
// acilista Migrate() kilidi alamaz ve "INSERT OR IGNORE" denemesini sonsuza kadar tekrarlar.
// SQLite veritabanini tek sunucu sureci kullanir ve bu adim acilista, migration'dan hemen once calisir;
// o anda kilidi tutan baska bir surec olamaz, bu yuzden kalan satir eskidir ve silinmesi guvenlidir.
public static class MigrationKilidi
{
    public const string Tablo = "__EFMigrationsLock";

    // Silinen kilit satiri sayisini dondurur. Tablo yoksa (ilk kurulum, eski EF surumu) hicbir sey yapmaz.
    public static int EskiKilidiTemizle(UygulamaDbContext db)
    {
        if (!db.Database.IsSqlite())
            return 0;

        var baglanti = db.Database.GetDbConnection();
        var kapaliydi = baglanti.State != ConnectionState.Open;
        if (kapaliydi)
            baglanti.Open();
        try
        {
            using var komut = baglanti.CreateCommand();
            komut.CommandText = $"SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '{Tablo}'";
            if (Convert.ToInt64(komut.ExecuteScalar()) == 0)
                return 0;

            komut.CommandText = $"DELETE FROM \"{Tablo}\"";
            return komut.ExecuteNonQuery();
        }
        finally
        {
            if (kapaliydi)
                baglanti.Close();
        }
    }
}
