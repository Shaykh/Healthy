using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Directory.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// RCT-12-20, extension de D3 : troisième vue en lecture seule du rôle système <c>healthy_directory_system</c>, <c>admin_establishment_search</c> (identifiant, nom, type
    /// et statut des établissements non supprimés ; aucune adresse, aucun contact), lue par la recherche de l'administrateur de plateforme. Comme les deux premières, la vue est
    /// <c>security_invoker</c> : le rôle ne reçoit que <c>SELECT</c> sur la vue, sur les colonnes <c>Kind</c> et <c>DeletedAt</c> en plus de celles déjà accordées, et une
    /// politique <c>SELECT</c> sur les établissements non supprimés. Pas de fichier Designer : le modèle EF n'est pas modifié (les vues ne sont pas dans le modèle applicatif).
    /// </summary>
    [DbContext(typeof(DirectoryDbContext))]
    [Migration("20261211120000_AddAdminEstablishmentSearchView")]
    public partial class AddAdminEstablishmentSearchView : Migration
    {
        /// <summary>Création de la vue de recherche (sans condition de rôle : la vue est inerte tant qu'aucun droit ne l'ouvre).</summary>
        internal const string ViewSql = """
            CREATE VIEW admin_establishment_search WITH (security_invoker = true) AS
            SELECT e."Id" AS "EstablishmentId",
                   e."Name" AS "Name",
                   e."Kind" AS "Kind",
                   e."Status" AS "Status"
            FROM "Establishments" e
            WHERE e."DeletedAt" IS NULL;
            """;

        /// <summary>Droits du rôle système sur la vue, ses colonnes de base et la politique de lecture des établissements non supprimés.</summary>
        internal const string GrantsSql = """
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_directory_system') THEN
                GRANT SELECT ON admin_establishment_search TO healthy_directory_system;
                GRANT SELECT ("Kind", "DeletedAt") ON "Establishments" TO healthy_directory_system;

                CREATE POLICY system_read_search ON "Establishments" FOR SELECT TO healthy_directory_system
                  USING ("DeletedAt" IS NULL);
              END IF;
            END
            $$;
            """;

        /// <summary>Retrait des droits et de la politique (inverse de <see cref="GrantsSql"/>).</summary>
        internal const string RevokeSql = """
            DO $$
            BEGIN
              IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'healthy_directory_system') THEN
                DROP POLICY IF EXISTS system_read_search ON "Establishments";
                REVOKE SELECT ("Kind", "DeletedAt") ON "Establishments" FROM healthy_directory_system;
                REVOKE SELECT ON admin_establishment_search FROM healthy_directory_system;
              END IF;
            END
            $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(ViewSql);
            migrationBuilder.Sql(GrantsSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RevokeSql);
            migrationBuilder.Sql("DROP VIEW IF EXISTS admin_establishment_search;");
        }
    }
}
