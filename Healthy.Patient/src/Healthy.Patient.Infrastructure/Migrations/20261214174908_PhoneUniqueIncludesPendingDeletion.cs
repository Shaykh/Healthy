using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Patient.Infrastructure.Migrations
{
    /// <summary>
    /// REV-13-005 : le téléphone est unique parmi tous les comptes <b>non supprimés</b> (<c>Active</c> et <c>DeletionPending</c>), et non parmi les seuls comptes actifs. Un compte en attente de suppression
    /// occupe son numéro jusqu'à l'anonymisation : sans cela, le support pourrait le réattribuer, et l'annulation de la suppression (reconnexion) violerait l'index unique. Index (nom conservé) et fonction
    /// <c>SECURITY DEFINER</c> <c>patient_find_active_account_by_phone</c> (mêmes garde-fous : <c>search_path</c> fixé, <c>EXECUTE</c> inchangé, identifiant seul renvoyé) portent le même filtre.
    /// </summary>
    public partial class PhoneUniqueIncludesPendingDeletion : Migration
    {
        /// <summary>Corps de la fonction après la migration (statut différent de <c>Deleted</c>).</summary>
        public const string FindOccupiedSql = """
            CREATE OR REPLACE FUNCTION patient_find_active_account_by_phone(account_phone text) RETURNS uuid
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT p."Id" FROM "Patients" p
              WHERE p."PhoneNumber" = account_phone AND p."KeycloakUserId" IS NOT NULL AND p."Status" <> 'Deleted' AND p."DeletedAt" IS NULL
              LIMIT 1
            $$;
            """;

        /// <summary>Corps de la fonction avant la migration (comptes actifs seulement).</summary>
        public const string FindActiveOnlySql = """
            CREATE OR REPLACE FUNCTION patient_find_active_account_by_phone(account_phone text) RETURNS uuid
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT p."Id" FROM "Patients" p
              WHERE p."PhoneNumber" = account_phone AND p."KeycloakUserId" IS NOT NULL AND p."Status" = 'Active' AND p."DeletedAt" IS NULL
              LIMIT 1
            $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Patients_PhoneNumber_ActiveAccounts",
                table: "Patients");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_PhoneNumber_ActiveAccounts",
                table: "Patients",
                column: "PhoneNumber",
                unique: true,
                filter: "\"KeycloakUserId\" IS NOT NULL AND \"Status\" <> 'Deleted'");

            // CREATE OR REPLACE conserve les droits d'exécution (REVOKE PUBLIC, GRANT healthy_app) posés par la migration précédente.
            migrationBuilder.Sql(FindOccupiedSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(FindActiveOnlySql);

            migrationBuilder.DropIndex(
                name: "IX_Patients_PhoneNumber_ActiveAccounts",
                table: "Patients");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_PhoneNumber_ActiveAccounts",
                table: "Patients",
                column: "PhoneNumber",
                unique: true,
                filter: "\"KeycloakUserId\" IS NOT NULL AND \"Status\" = 'Active'");
        }
    }
}
