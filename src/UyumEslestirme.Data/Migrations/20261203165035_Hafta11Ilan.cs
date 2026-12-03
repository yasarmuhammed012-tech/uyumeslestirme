using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UyumEslestirme.Data.Migrations
{
    /// <inheritdoc />
    public partial class Hafta11Ilan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "GuncellemeTarihi",
                table: "Ilanlar",
                type: "TEXT",
                nullable: true);

            // Mevcut ilanlar "tek kisilik oda" (0) olarak kalir; sahibi duzenleyerek degistirebilir.
            migrationBuilder.AddColumn<int>(
                name: "OdaTipi",
                table: "Ilanlar",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Mevcut tercih satirlarinda ilan bildirimi, diger bildirim turleri gibi acik baslar.
            migrationBuilder.AddColumn<bool>(
                name: "IlanBildirimi",
                table: "BildirimTercihleri",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "IlanBasvurulari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IlanId = table.Column<int>(type: "INTEGER", nullable: false),
                    BasvuranId = table.Column<int>(type: "INTEGER", nullable: false),
                    Mesaj = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Durum = table.Column<int>(type: "INTEGER", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false),
                    YanitTarihi = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IlanBasvurulari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IlanBasvurulari_Ilanlar_IlanId",
                        column: x => x.IlanId,
                        principalTable: "Ilanlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IlanBasvurulari_Kullanicilar_BasvuranId",
                        column: x => x.BasvuranId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ilan_OdaTipi",
                table: "Ilanlar",
                sql: "\"OdaTipi\" BETWEEN 0 AND 3");

            migrationBuilder.CreateIndex(
                name: "IX_IlanBasvurulari_BasvuranId_Durum",
                table: "IlanBasvurulari",
                columns: new[] { "BasvuranId", "Durum" });

            migrationBuilder.CreateIndex(
                name: "IX_IlanBasvurulari_IlanId_BasvuranId",
                table: "IlanBasvurulari",
                columns: new[] { "IlanId", "BasvuranId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IlanBasvurulari");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ilan_OdaTipi",
                table: "Ilanlar");

            migrationBuilder.DropColumn(
                name: "GuncellemeTarihi",
                table: "Ilanlar");

            migrationBuilder.DropColumn(
                name: "OdaTipi",
                table: "Ilanlar");

            migrationBuilder.DropColumn(
                name: "IlanBildirimi",
                table: "BildirimTercihleri");
        }
    }
}
