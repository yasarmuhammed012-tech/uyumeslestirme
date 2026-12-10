using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UyumEslestirme.Data.Migrations
{
    // Hafta 13: iki kisi arasinda yonu ne olursa olsun tek eslesme kaydi.
    // (GonderenId, AliciId) benzersiz indeksi yalnizca ayni yonu engelliyordu: iki kisi ayni anda
    // birbirine istek gonderince servis kontrolunu ikisi de gecip A->B ve B->A satirlari olusabiliyordu.
    // Ifade indeksi (kucuk kimlik, buyuk kimlik) EF modelinde tanimlanamadigi icin SQL ile eklenir.
    // Not: ileride Eslesmeler tablosu EF ile yeniden olusturulursa (tablo yeniden kurma) bu indeks
    // yeniden eklenmelidir; EslesmeVeMesajSinirTestleri bunu yakalar.
    /// <inheritdoc />
    public partial class EslesmeCiftBenzersiz : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Yaris sonucu olusmus olabilecek ters yonlu cift kayitlardan biri kaldirilir, yoksa indeks
            // olusturulamaz. Kabul edilmis kayit korunur; ikisi de ayni durumdaysa once gonderilen kalir.
            migrationBuilder.Sql(
                """
                DELETE FROM "Eslesmeler" WHERE "Id" IN (
                    SELECT b."Id" FROM "Eslesmeler" AS a
                    JOIN "Eslesmeler" AS b ON a."GonderenId" = b."AliciId" AND a."AliciId" = b."GonderenId"
                    WHERE (a."Durum" = 1 AND b."Durum" <> 1)
                       OR ((a."Durum" = 1) = (b."Durum" = 1) AND a."Id" < b."Id"));
                """);

            migrationBuilder.Sql(
                """
                CREATE UNIQUE INDEX "IX_Eslesmeler_Cift" ON "Eslesmeler" (min("GonderenId", "AliciId"), max("GonderenId", "AliciId"));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX IF EXISTS "IX_Eslesmeler_Cift";""");
        }
    }
}
