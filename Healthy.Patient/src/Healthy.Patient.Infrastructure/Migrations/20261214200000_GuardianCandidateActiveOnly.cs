using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Patient.Infrastructure.Migrations
{
    /// <summary>
    /// REV-13-007 : deux fonctions <c>SECURITY DEFINER</c> bornées (mêmes garde-fous que <c>patient_find_active_account_by_phone</c> : <c>search_path</c> fixé, <c>REVOKE</c> à <c>PUBLIC</c>, <c>EXECUTE</c> pour
    /// <c>healthy_app</c>, valeur minimale renvoyée). L'unicité du téléphone (index et fonction de REV-13-005) est inchangée.
    /// <list type="bullet">
    /// <item><description><c>patient_find_guardian_candidate_by_phone</c> : identifiant du compte dont le statut est <c>Active</c> seulement, pour désigner un second responsable (D3).</description></item>
    /// <item><description><c>patient_is_co_guardian_pending_deletion</c> : indique si un co-responsable de l'appelant (une personne à charge en commun, au sens de <c>patient_is_guardian_of</c>) est en attente
    /// de suppression ; le statut d'un compte qui n'est pas un co-responsable n'est jamais révélé (<c>false</c>).</description></item>
    /// </list>
    /// </summary>
    public partial class GuardianCandidateActiveOnly : Migration
    {
        /// <summary>SQL appliqué par <c>Up</c> (exposé aux tests).</summary>
        public const string UpSql = """
            CREATE FUNCTION patient_find_guardian_candidate_by_phone(account_phone text) RETURNS uuid
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT p."Id" FROM "Patients" p
              WHERE p."PhoneNumber" = account_phone AND p."KeycloakUserId" IS NOT NULL AND p."Status" = 'Active' AND p."DeletedAt" IS NULL
              LIMIT 1
            $$;

            CREATE FUNCTION patient_is_co_guardian_pending_deletion(guardian_id uuid) RETURNS boolean
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT EXISTS (
                SELECT 1 FROM "Patients" p
                WHERE p."Id" = guardian_id AND p."Status" = 'DeletionPending' AND p."DeletedAt" IS NULL
                  AND EXISTS (
                    SELECT 1 FROM "Dependencies" d
                    WHERE d."GuardianPatientId" = guardian_id AND patient_is_guardian_of(d."DependentPatientId")))
            $$;

            REVOKE ALL ON FUNCTION patient_find_guardian_candidate_by_phone(text) FROM PUBLIC;
            REVOKE ALL ON FUNCTION patient_is_co_guardian_pending_deletion(uuid) FROM PUBLIC;
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                GRANT EXECUTE ON FUNCTION patient_find_guardian_candidate_by_phone(text) TO healthy_app;
                GRANT EXECUTE ON FUNCTION patient_is_co_guardian_pending_deletion(uuid) TO healthy_app;
              END IF;
            END
            $$;
            """;

        /// <summary>SQL appliqué par <c>Down</c> (inverse de <see cref="UpSql"/>).</summary>
        public const string DownSql = """
            DROP FUNCTION IF EXISTS patient_is_co_guardian_pending_deletion(uuid);
            DROP FUNCTION IF EXISTS patient_find_guardian_candidate_by_phone(text);
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(UpSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(DownSql);
        }
    }
}
