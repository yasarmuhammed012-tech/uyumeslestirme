using System.Data;
using Microsoft.EntityFrameworkCore;

namespace UyumEslestirme.Data;

// Sunucu ayni veritabanini ayni anda hem okur hem yazar: HTTP istekleri ve arka plandaki bildirim gondericisi.
// SQLite'in varsayilan "rollback journal" kipinde acik bir okuma, yazmanin tamamlanmasini engeller; yazma
// "database is locked" ile duser (ornek: bildirim durumu kaydedilemez, "Bekliyor"da kalir). WAL kipinde
// okuyucular yazani, yazan da okuyuculari beklemez; iki yazma yine sirayla yapilir.
// Kip veritabani dosyasina yazilir, kalicidir; her acilista yeniden istemek zararsizdir.
public static class SqliteKipi
{
    // Gecerli gunluk kipini dondurur: "wal" beklenir. Bellek ici veritabaninda "memory" doner.
    public static string WalAc(UygulamaDbContext db)
    {
        if (!db.Database.IsSqlite())
            return "";

        var baglanti = db.Database.GetDbConnection();
        var kapaliydi = baglanti.State != ConnectionState.Open;
        if (kapaliydi)
            baglanti.Open();
        try
        {
            using var komut = baglanti.CreateCommand();
            komut.CommandText = "PRAGMA journal_mode=WAL;";
            return Convert.ToString(komut.ExecuteScalar()) ?? "";
        }
        finally
        {
            if (kapaliydi)
                baglanti.Close();
        }
    }
}
