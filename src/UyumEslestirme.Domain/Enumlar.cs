namespace UyumEslestirme.Domain;

public enum Rol
{
    Ogrenci = 0,
    Yonetici = 1,
}

public enum SoruKategorisi
{
    UykuDuzeni = 0,
    Temizlik = 1,
    Sosyallik = 2,
    Gurultu = 3,
    Ders = 4,
}

public enum EslesmeDurumu
{
    Beklemede = 0,
    Kabul = 1,
    Red = 2,
}

public enum BildirimTuru
{
    EslesmeIstegi = 0,
    IstekKabul = 1,
    YeniMesaj = 2,
    Deneme = 3,
    IlanBasvurusu = 4,
    BasvuruYaniti = 5,
}

public enum HariciGonderimDurumu
{
    Kapali = 0,      // tercih kapali veya konu tanimli degil
    Bekliyor = 1,    // kuyrukta
    Gonderildi = 2,
    Basarisiz = 3,
}

// Hafta 11: ilanda kiralanan yerin turu.
public enum OdaTipi
{
    TekKisilikOda = 0,   // evde ayri bir oda
    PaylasimliOda = 1,   // odayi baska biriyle paylasma
    Studyo = 2,          // 1+0
    TumEv = 3,           // evin/dairenin tamami (birlikte tutmak icin arkadas araniyor)
}

public enum BasvuruDurumu
{
    Beklemede = 0,
    Kabul = 1,
    Red = 2,
    GeriCekildi = 3,   // basvuran vazgecti
    IlanKapandi = 4,   // ilan sahibi ilani kapatti, basvuru yanitlanmadan sonuclandi
}
