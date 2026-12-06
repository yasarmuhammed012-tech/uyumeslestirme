using UyumEslestirme.Api.Kimlik;
using UyumEslestirme.Business;
using UyumEslestirme.Domain;

namespace UyumEslestirme.Api;

// Uc noktalar ince bir katmandir: istegi alir, is katmanindaki servisi cagirir, sonucu dondurur.
// Kural kontrolleri (gizlilik, istek siniri, kilit...) servislerin icindedir; burada tekrar yazilmaz.
// Kullanici kimligi hicbir ucta parametre olarak alinmaz; Servisler token'dan acilan oturumu kullanir.
public static class Uclar
{
    public const string GirisSiniri = "giris";
    public const string OneriSiniri = "oneri";

    public static void Esle(WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/saglik", () => Results.Ok(new { durum = "ok", surum = UygulamaSurumu.Metin }));

        // ---- Kimlik ----
        var kimlik = api.MapGroup("/kimlik");

        kimlik.MapPost("/kayit", (KayitIstegi i, Servisler s) =>
        {
            s.Kimlik.KayitOl(i.AdSoyad, i.Eposta, i.Parola, i.ParolaTekrar);
            return Results.NoContent();
        }).RequireRateLimiting(GirisSiniri);

        kimlik.MapPost("/giris", (GirisIstegi i, Servisler s, TokenServisi token) =>
        {
            s.Kimlik.GirisYap(i.Eposta, i.Parola);
            return Results.Ok(token.Uret(s.Oturum));
        }).RequireRateLimiting(GirisSiniri);

        kimlik.MapPost("/cikis", (HttpContext http, IptalListesi iptaller) =>
        {
            var id = http.User.FindFirst(Talepler.TokenId)?.Value;
            var bitis = long.TryParse(http.User.FindFirst("exp")?.Value, out var exp)
                ? DateTimeOffset.FromUnixTimeSeconds(exp)
                : DateTimeOffset.UtcNow + TokenServisi.Sure;
            if (id is not null)
                iptaller.Ekle(id, bitis);
            return Results.NoContent();
        }).RequireAuthorization();

        // ---- Giris yapmis her kullanici ----
        var oturum = api.MapGroup("").RequireAuthorization();

        oturum.MapGet("/profil", (Servisler s) =>
            s.Profil.BenimProfilim() is { } p ? Results.Ok(ProfilBilgisi.Olustur(p)) : Results.NoContent());

        oturum.MapPut("/profil", (ProfilGirdisi girdi, Servisler s) =>
        {
            s.Profil.Kaydet(girdi);
            return Results.NoContent();
        });

        oturum.MapPut("/profil/gorunurluk", (GorunurlukIstegi i, Servisler s) =>
        {
            s.Profil.GorunurlukAyarla(i.Gorunur);
            return Results.NoContent();
        });

        oturum.MapGet("/anket/sorular", (Servisler s) => s.Anket.Sorular().Select(SoruBilgisi.Olustur).ToList());

        oturum.MapGet("/anket/cevaplarim", (Servisler s) =>
            s.Anket.BenimCevaplarim().Select(c => new CevapGirdisi(c.SoruId, c.Deger, c.Agirlik)).ToList());

        oturum.MapPut("/anket/cevaplarim", (List<CevapGirdisi> cevaplar, Servisler s) =>
        {
            s.Anket.CevaplariKaydet(cevaplar);
            return Results.NoContent();
        });

        oturum.MapGet("/anket/ozet", (Servisler s) => s.Anket.TercihOzeti());

        oturum.MapGet("/adaylar", (Servisler s) => s.Adaylar.Adaylar());

        oturum.MapGet("/eslesmeler", (Servisler s) => s.Eslesme.Listele());

        oturum.MapPost("/eslesmeler", (IstekGonderIstegi i, Servisler s) =>
        {
            s.Eslesme.IstekGonder(i.AliciId);
            return Results.NoContent();
        });

        oturum.MapPost("/eslesmeler/{id:int}/kabul", (int id, Servisler s) =>
        {
            s.Eslesme.Yanitla(id, kabul: true);
            return Results.NoContent();
        });

        oturum.MapPost("/eslesmeler/{id:int}/red", (int id, Servisler s) =>
        {
            s.Eslesme.Yanitla(id, kabul: false);
            return Results.NoContent();
        });

        oturum.MapDelete("/eslesmeler/{id:int}", (int id, Servisler s) =>
        {
            s.Eslesme.GeriCek(id);
            return Results.NoContent();
        });

        // ---- Hafta 9: bildirimler ----
        var bildirim = oturum.MapGroup("/bildirimler");

        bildirim.MapGet("", (Servisler s) => s.Bildirim.Listele());

        bildirim.MapGet("/okunmamis", (Servisler s) => new { sayi = s.Bildirim.OkunmamisSayisi() });

        bildirim.MapPost("/okundu", (Servisler s) =>
        {
            s.Bildirim.TumunuOkundu();
            return Results.NoContent();
        });

        bildirim.MapGet("/tercihler", (Servisler s) => s.Bildirim.Tercihlerim());

        bildirim.MapPut("/tercihler", (BildirimTercihleri t, Servisler s) =>
        {
            s.Bildirim.TercihleriKaydet(t);
            return Results.NoContent();
        });

        bildirim.MapPost("/deneme", (Servisler s) =>
        {
            s.Bildirim.DenemeGonder();
            return Results.Accepted();
        }).RequireRateLimiting(OneriSiniri);

        // ---- Mesajlar (yalnizca eslesmis kisiler arasinda) ----
        oturum.MapGet("/mesajlar/{kisiId:int}", (int kisiId, Servisler s) => s.Mesaj.Konusma(kisiId));

        oturum.MapPost("/mesajlar", (MesajGonderIstegi i, Servisler s) =>
        {
            s.Mesaj.Gonder(i.KisiId, i.Icerik);
            return Results.NoContent();
        });

        // ---- Hafta 11: ilan (oda/ev) ve basvurular ----
        // Sahiplik, kapali ilan, tek basvuru gibi kurallar IlanServisi icindedir.
        var ilan = oturum.MapGroup("/ilanlar");

        ilan.MapGet("", (string? sehir, decimal? enAzKira, decimal? enFazlaKira, OdaTipi? odaTipi, Servisler s) =>
            s.Ilan.Ara(new IlanAramasi(sehir, enAzKira, enFazlaKira, odaTipi)));

        ilan.MapGet("/sehirler", (Servisler s) => s.Ilan.Sehirler());

        ilan.MapGet("/benim", (Servisler s) => s.Ilan.Ilanlarim());

        ilan.MapGet("/{id:int}", (int id, Servisler s) => s.Ilan.Getir(id));

        ilan.MapPost("", (IlanGirdisi girdi, Servisler s) =>
        {
            var id = s.Ilan.Olustur(girdi);
            return Results.Created($"/api/ilanlar/{id}", new IlanOlusturmaYaniti(id));
        });

        ilan.MapPut("/{id:int}", (int id, IlanGirdisi girdi, Servisler s) =>
        {
            s.Ilan.Guncelle(id, girdi);
            return Results.NoContent();
        });

        ilan.MapPost("/{id:int}/kapat", (int id, Servisler s) =>
        {
            s.Ilan.Kapat(id);
            return Results.NoContent();
        });

        // Ilan sahibi: bu ilana gelen basvurular.
        ilan.MapGet("/{id:int}/basvurular", (int id, Servisler s) => s.Ilan.Basvurular(id).Gelenler);

        ilan.MapPost("/{id:int}/basvurular", (int id, BasvuruIstegi i, Servisler s) =>
        {
            s.Ilan.Basvur(id, i.Mesaj);
            return Results.NoContent();
        });

        var basvuru = oturum.MapGroup("/basvurular");

        basvuru.MapGet("", (Servisler s) => s.Ilan.Basvurular());

        basvuru.MapPost("/{id:int}/kabul", (int id, Servisler s) =>
        {
            s.Ilan.Yanitla(id, kabul: true);
            return Results.NoContent();
        });

        basvuru.MapPost("/{id:int}/red", (int id, Servisler s) =>
        {
            s.Ilan.Yanitla(id, kabul: false);
            return Results.NoContent();
        });

        basvuru.MapDelete("/{id:int}", (int id, Servisler s) =>
        {
            s.Ilan.GeriCek(id);
            return Results.NoContent();
        });

        // ---- Hafta 10: aciklamali uyum onerisi ----
        oturum.MapGet("/oneriler", (Servisler s, CancellationToken iptal) => s.Oneri.Oner(iptal))
            .RequireRateLimiting(OneriSiniri);

        // ---- Yalnizca yonetici ----
        // Rol hem burada (403) hem YonetimServisi icinde denetlenir.
        var yonetim = api.MapGroup("/yonetim").RequireAuthorization(p => p.RequireRole(nameof(Rol.Yonetici)));

        yonetim.MapGet("/kullanicilar", (Servisler s) => s.Yonetim.KullanicilariListele());

        // Hafta 12: eslesme istatistikleri (yalnizca sayilar) ve CSV olarak indirme.
        yonetim.MapGet("/istatistikler", (Servisler s) => s.Istatistik.Hesapla());

        yonetim.MapGet("/istatistikler/csv", (Servisler s, TimeProvider saat) =>
            Results.File(s.Istatistik.CsvOlustur(), "text/csv; charset=utf-8", IstatistikServisi.CsvDosyaAdi(saat.GetUtcNow().UtcDateTime)));
    }
}
