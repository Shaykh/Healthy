using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Patient.Infrastructure.Migrations
{
    /// <summary>
    /// RLS <b>activée et forcée</b> sur <c>Patients</c> (refus de l'écart du point d'arrêt 2, D6, P4), avec un accès explicite pour chaque chemin légitime :
    /// <list type="bullet">
    /// <item><description><c>patient_self_or_guardian</c> : le patient (<c>Id = app.patient_id</c>, ou <c>KeycloakUserId = app.keycloak_user_id</c>, le <c>sub</c> du jeton, seule clé connue au premier appel
    /// et avant la résolution de l'identifiant) et ses proches (<c>patient_is_guardian_of</c>, responsable lié par <c>Dependencies</c>), en lecture comme en écriture.</description></item>
    /// <item><description><c>patient_dependent_creation</c> (<c>INSERT</c> seulement) : un patient sous contexte crée une personne <b>sans compte</b> (<c>KeycloakUserId</c> nul) ; le lien est créé dans la
    /// même transaction, ce qui rend l'ordre des écritures indifférent. La personne n'est ensuite lisible que de ses responsables.</description></item>
    /// <item><description><c>patient_system_access</c> : accès système nommé (<c>app.patient_system = 'on'</c>, posé seulement par <c>IPatientSystemAccess.Begin</c>) pour les routes héritées du
    /// personnel, les consommateurs <c>patient.identity-sync.*</c>, le changement de numéro du support et la liste de la tâche de suppression.</description></item>
    /// <item><description><c>patient_owner_read</c> (<c>SELECT</c>, rôle de migration seulement) : <c>FORCE</c> soumet aussi le propriétaire ; sans cette politique, la vue <c>support_patient_accounts</c>
    /// (exécutée avec les droits de son propriétaire) et les fonctions <c>SECURITY DEFINER</c> ne liraient plus rien. Les services n'utilisent jamais ce rôle.</description></item>
    /// </list>
    /// Deux fonctions <c>SECURITY DEFINER</c> bornées : <c>patient_find_active_account_by_phone</c> (identifiant seul d'un compte actif, D3) et <c>patient_max_number_sequence</c> (plus grand suffixe de
    /// numéro de patient d'une année, pour l'initialisation du compteur annuel, qui doit voir toutes les lignes).
    /// </summary>
    public partial class PatientsRowLevelSecurity : Migration
    {
        /// <summary>SQL appliqué par <c>Up</c> (exposé aux tests).</summary>
        internal const string RlsSql = """
            CREATE FUNCTION patient_find_active_account_by_phone(account_phone text) RETURNS uuid
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT p."Id" FROM "Patients" p
              WHERE p."PhoneNumber" = account_phone AND p."KeycloakUserId" IS NOT NULL AND p."Status" = 'Active' AND p."DeletedAt" IS NULL
              LIMIT 1
            $$;

            CREATE FUNCTION patient_max_number_sequence(number_pattern text, suffix_start integer) RETURNS integer
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT COALESCE(MAX(CAST(substring("PatientNumber" FROM suffix_start) AS integer)), 0) FROM "Patients" WHERE "PatientNumber" LIKE number_pattern
            $$;

            REVOKE ALL ON FUNCTION patient_find_active_account_by_phone(text) FROM PUBLIC;
            REVOKE ALL ON FUNCTION patient_max_number_sequence(text, integer) FROM PUBLIC;
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                GRANT EXECUTE ON FUNCTION patient_find_active_account_by_phone(text) TO healthy_app;
                GRANT EXECUTE ON FUNCTION patient_max_number_sequence(text, integer) TO healthy_app;
              END IF;
            END
            $$;

            ALTER TABLE "Patients" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Patients" FORCE ROW LEVEL SECURITY;

            CREATE POLICY patient_self_or_guardian ON "Patients"
              USING (
                "Id" = NULLIF(current_setting('app.patient_id', true), '')::uuid
                OR ("KeycloakUserId" IS NOT NULL AND "KeycloakUserId" = NULLIF(current_setting('app.keycloak_user_id', true), ''))
                OR patient_is_guardian_of("Id"))
              WITH CHECK (
                "Id" = NULLIF(current_setting('app.patient_id', true), '')::uuid
                OR ("KeycloakUserId" IS NOT NULL AND "KeycloakUserId" = NULLIF(current_setting('app.keycloak_user_id', true), ''))
                OR patient_is_guardian_of("Id"));

            CREATE POLICY patient_dependent_creation ON "Patients" FOR INSERT
              WITH CHECK ("KeycloakUserId" IS NULL AND NULLIF(current_setting('app.patient_id', true), '') IS NOT NULL);

            CREATE POLICY patient_system_access ON "Patients"
              USING (current_setting('app.patient_system', true) = 'on')
              WITH CHECK (current_setting('app.patient_system', true) = 'on');

            CREATE POLICY patient_owner_read ON "Patients" FOR SELECT TO CURRENT_USER USING (true);
            """;

        /// <summary>SQL appliqué par <c>Down</c> (inverse de <see cref="RlsSql"/>).</summary>
        internal const string RevokeSql = """
            DROP POLICY IF EXISTS patient_owner_read ON "Patients";
            DROP POLICY IF EXISTS patient_system_access ON "Patients";
            DROP POLICY IF EXISTS patient_dependent_creation ON "Patients";
            DROP POLICY IF EXISTS patient_self_or_guardian ON "Patients";
            ALTER TABLE "Patients" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "Patients" DISABLE ROW LEVEL SECURITY;
            DROP FUNCTION IF EXISTS patient_max_number_sequence(text, integer);
            DROP FUNCTION IF EXISTS patient_find_active_account_by_phone(text);
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RevokeSql);
        }
    }
}
