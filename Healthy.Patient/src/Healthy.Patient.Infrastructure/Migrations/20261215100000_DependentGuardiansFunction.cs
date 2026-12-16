using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Patient.Infrastructure.Migrations
{
    /// <summary>
    /// EVO-13-001 : fonction <c>SECURITY DEFINER</c> bornée <c>patient_dependent_guardians</c> qui donne, à un responsable d'une personne à charge, le prénom, le nom, la nature du lien et l'indicateur
    /// <c>is_self</c> de chacun des responsables de cette personne. Sans cette fonction, la RLS de <c>Patients</c> (<c>patient_self_or_guardian</c>) cache la fiche de l'autre responsable ; la portée système
    /// <c>app.patient_system</c> (quatre motifs figés) n'est pas utilisée. Garde-fous identiques aux autres fonctions : <c>search_path</c> fixé, <c>REVOKE</c> à <c>PUBLIC</c>, <c>EXECUTE</c> pour
    /// <c>healthy_app</c>. Rien n'est renvoyé si l'appelant (<c>app.patient_id</c>) n'est pas responsable de la personne ; les comptes anonymisés (supprimés) sont écartés, un responsable en attente de
    /// suppression reste listé (il est encore responsable). Aucun téléphone ni identifiant de compte n'est renvoyé.
    /// </summary>
    public partial class DependentGuardiansFunction : Migration
    {
        /// <summary>SQL appliqué par <c>Up</c> (exposé aux tests).</summary>
        public const string UpSql = """
            CREATE FUNCTION patient_dependent_guardians(dependent uuid)
            RETURNS TABLE (first_name text, last_name text, legal_representative boolean, is_self boolean)
            LANGUAGE sql STABLE SECURITY DEFINER SET search_path = public, pg_temp AS $$
              SELECT p."FirstName"::text, p."LastName"::text, d."LegalRepresentative",
                     d."GuardianPatientId" = NULLIF(current_setting('app.patient_id', true), '')::uuid
              FROM "Dependencies" d
              JOIN "Patients" p ON p."Id" = d."GuardianPatientId"
              WHERE d."DependentPatientId" = dependent
                AND patient_is_guardian_of(dependent)
                AND p."Status" <> 'Deleted' AND p."DeletedAt" IS NULL
              ORDER BY d."CreatedAt", d."Id"
            $$;

            REVOKE ALL ON FUNCTION patient_dependent_guardians(uuid) FROM PUBLIC;
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_app') THEN
                GRANT EXECUTE ON FUNCTION patient_dependent_guardians(uuid) TO healthy_app;
              END IF;
            END
            $$;
            """;

        /// <summary>SQL appliqué par <c>Down</c> (inverse de <see cref="UpSql"/>).</summary>
        public const string DownSql = """
            DROP FUNCTION IF EXISTS patient_dependent_guardians(uuid);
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
