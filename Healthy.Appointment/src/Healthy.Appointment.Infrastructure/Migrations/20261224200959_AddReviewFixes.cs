using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Appointment.Infrastructure.Migrations
{
    /// <summary>Correctifs de la revue de l'itération 16 : libération à laquelle répond une offre (REV-16-005) et jeton de concurrence des rendez-vous (REV-16-007).</summary>
    public partial class AddReviewFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WaitlistOffers_EntryId_SlotId",
                table: "WaitlistOffers");

            migrationBuilder.AddColumn<Guid>(
                name: "ReleaseId",
                table: "WaitlistOffers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Le jeton de concurrence des rendez-vous est la colonne système xmin : aucune colonne à créer.

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistOffers_EntryId_SlotId_ReleaseId",
                table: "WaitlistOffers",
                columns: new[] { "EntryId", "SlotId", "ReleaseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistOffers_SlotId_Status",
                table: "WaitlistOffers",
                columns: new[] { "SlotId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WaitlistOffers_EntryId_SlotId_ReleaseId",
                table: "WaitlistOffers");

            migrationBuilder.DropIndex(
                name: "IX_WaitlistOffers_SlotId_Status",
                table: "WaitlistOffers");

            migrationBuilder.DropColumn(
                name: "ReleaseId",
                table: "WaitlistOffers");

            // REV-16-023 : l'ancien index unique n'admet qu'une offre par inscription et créneau ; seule la plus récente de chaque couple est gardée. La RLS est suspendue le temps
            // de la suppression (le rôle de migration y est soumis par FORCE et ne verrait aucune ligne).
            migrationBuilder.Sql("""
                ALTER TABLE "WaitlistOffers" NO FORCE ROW LEVEL SECURITY;
                DELETE FROM "WaitlistOffers" o
                USING "WaitlistOffers" newer
                WHERE newer."EntryId" = o."EntryId" AND newer."SlotId" = o."SlotId"
                  AND (newer."CreatedAt", newer."Id") > (o."CreatedAt", o."Id");
                ALTER TABLE "WaitlistOffers" FORCE ROW LEVEL SECURITY;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistOffers_EntryId_SlotId",
                table: "WaitlistOffers",
                columns: new[] { "EntryId", "SlotId" },
                unique: true);
        }
    }
}
