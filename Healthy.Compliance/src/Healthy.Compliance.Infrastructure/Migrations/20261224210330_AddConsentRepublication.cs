using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Compliance.Infrastructure.Migrations
{
    /// <summary>
    /// Rattrapage des consentements vers Appointment (itération 16) : une fonction <c>SECURITY DEFINER</c> bornée rend les seuls identifiants des patients qui ont un consentement actif
    /// d'une nature donnée. <c>consents</c> est sous RLS forcée : la politique <c>consents_owner_read</c> (lecture seule, rôle de migration, que les services n'utilisent jamais) permet à la
    /// fonction de les voir ; la ligne elle-même est ensuite lue sous le contexte du patient.
    /// </summary>
    public partial class AddConsentRepublication : Migration
    {
        /// <summary>SQL appliqué par <c>Up</c> (exposé aux tests).</summary>
        internal const string RepublicationSql = """
            CREATE FUNCTION compliance_patients_with_active_consent(consent_kind text) RETURNS SETOF uuid
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT DISTINCT c.patient_id FROM consents c WHERE c.kind = consent_kind AND c.revoked_at IS NULL AND c.deleted_at IS NULL
            $$;

            CREATE POLICY consents_owner_read ON consents FOR SELECT TO CURRENT_USER USING (true);

            REVOKE ALL ON FUNCTION compliance_patients_with_active_consent(text) FROM PUBLIC;
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                GRANT EXECUTE ON FUNCTION compliance_patients_with_active_consent(text) TO healthy_app;
              END IF;
            END
            $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RepublicationSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS consents_owner_read ON consents;
                DROP FUNCTION IF EXISTS compliance_patients_with_active_consent(text);
                """);
        }
    }
}
