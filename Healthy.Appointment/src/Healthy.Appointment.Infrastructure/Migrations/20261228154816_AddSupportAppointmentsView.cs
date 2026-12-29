using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Appointment.Infrastructure.Migrations
{
    /// <summary>
    /// Vue en lecture seule <c>support_patient_appointments</c> de l'assistance (D16) : ni acte, ni motif, ni montant. Le rôle système n'a que les colonnes de la vue ; <c>security_invoker</c> fait porter ses droits et la RLS sur lui.
    /// La colonne <c>guardianships</c> est lue par la politique patient de la table, évaluée pour tout rôle. Le rôle absent n'arrête pas la migration (voir <c>docs/RUNBOOKS.md</c>).
    /// </summary>
    public partial class AddSupportAppointmentsView : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE VIEW support_patient_appointments WITH (security_invoker = true) AS
                  SELECT "PatientId", "Code", "Start", "ProfessionalDisplayName", "SiteName", "Status" FROM "Appointments";
                """);
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_appointment_system') THEN
                    GRANT SELECT ON support_patient_appointments TO healthy_appointment_system;
                    GRANT SELECT ("PatientId", "Code", "Start", "ProfessionalDisplayName", "SiteName", "Status") ON "Appointments" TO healthy_appointment_system;
                    GRANT SELECT (dependent_patient_id, guardian_patient_id, removed_at) ON guardianships TO healthy_appointment_system;

                    CREATE POLICY support_read ON "Appointments" FOR SELECT TO healthy_appointment_system USING (true);
                  ELSE
                    RAISE WARNING 'healthy_appointment_system is missing: support grants skipped (see docs/RUNBOOKS.md, section Agenda)';
                  END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS support_read ON "Appointments";
                DROP VIEW IF EXISTS support_patient_appointments;
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_appointment_system') THEN
                    REVOKE SELECT ("PatientId", "Code", "Start", "ProfessionalDisplayName", "SiteName", "Status") ON "Appointments" FROM healthy_appointment_system;
                    REVOKE SELECT (dependent_patient_id, guardian_patient_id, removed_at) ON guardianships FROM healthy_appointment_system;
                  END IF;
                END
                $$;
                """);
        }
    }
}
