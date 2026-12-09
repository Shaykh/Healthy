using System;
using System.Collections.Generic;
using System.Linq;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Staff.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Staff.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProfessionalsMembershipsActs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Acts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    FeeXof = table.Column<int>(type: "integer", nullable: false),
                    DepositXof = table.Column<int>(type: "integer", nullable: false),
                    CmuCovered = table.Column<bool>(type: "boolean", nullable: false),
                    OnlineBooking = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Acts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MembershipLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: true),
                    LinkedEstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Roles = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingPractitionerGrant = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipLinks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Memberships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstablishmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: true),
                    Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    Roles = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InvitedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AcceptedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PendingPractitionerGrant = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Memberships", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcessedIntegrationMessages",
                columns: table => new
                {
                    MessageId = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessedIntegrationMessages", x => x.MessageId);
                });

            migrationBuilder.CreateTable(
                name: "ProfessionalDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfessionalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfessionalDocuments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Professionals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KeycloakUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Profession = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SpecialtyCodes = table.Column<string>(type: "jsonb", nullable: false),
                    OrderNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Bio = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RejectionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    SuspensionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    SuspendedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VerifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RegisteredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Professionals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReferentialProjections",
                columns: table => new
                {
                    Kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresOrderRegistration = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferentialProjections", x => new { x.Kind, x.Code });
                });

            migrationBuilder.CreateIndex(
                name: "IX_Acts_EstablishmentId",
                table: "Acts",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Acts_EstablishmentId_ProfessionalId",
                table: "Acts",
                columns: new[] { "EstablishmentId", "ProfessionalId" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipLinks_LinkedEstablishmentId",
                table: "MembershipLinks",
                column: "LinkedEstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipLinks_ProfessionalId",
                table: "MembershipLinks",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_EstablishmentId",
                table: "Memberships",
                column: "EstablishmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_EstablishmentId_Email",
                table: "Memberships",
                columns: new[] { "EstablishmentId", "Email" });

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_ProfessionalId",
                table: "Memberships",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_TokenHash",
                table: "Memberships",
                column: "TokenHash");

            migrationBuilder.CreateIndex(
                name: "IX_ProfessionalDocuments_ProfessionalId",
                table: "ProfessionalDocuments",
                column: "ProfessionalId");

            migrationBuilder.CreateIndex(
                name: "IX_Professionals_Email",
                table: "Professionals",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Professionals_KeycloakUserId",
                table: "Professionals",
                column: "KeycloakUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Professionals_Status_SubmittedAt",
                table: "Professionals",
                columns: new[] { "Status", "SubmittedAt" });

            // Isolation par établissement (DAT § 3) : RLS forcée et politique « establishment_isolation » sur chaque table multi-établissements.
            // Professionals, MembershipLinks, ProfessionalDocuments et ReferentialProjections sont transverses (aucune RLS, documenté dans la note de l'itération 12).
            migrationBuilder.EnableEstablishmentRls("Memberships", establishmentColumn: "EstablishmentId");
            migrationBuilder.EnableEstablishmentRls("Acts", establishmentColumn: "EstablishmentId");

            // Migration de données (D15) : projection initiale des professions et spécialités, copie du seed de Directory (un test vérifie l'absence de dérive).
            // Le premier directory.referential-changed fait ensuite foi (UpdatedAt du seed antérieur à tout événement).
            var seed = new List<(string Kind, string Code, bool RequiresOrder)>();
            seed.AddRange(ReferentialSeed.Professions.Select(p => ("professions", p.Code, p.RequiresOrderRegistration)));
            seed.AddRange(ReferentialSeed.Specialties.Select(code => ("specialties", code, false)));
            var values = new object[seed.Count, 5];
            for (var i = 0; i < seed.Count; i++)
            {
                values[i, 0] = seed[i].Kind;
                values[i, 1] = seed[i].Code;
                values[i, 2] = true;
                values[i, 3] = seed[i].RequiresOrder;
                values[i, 4] = ReferentialSeed.SeededAt;
            }

            migrationBuilder.InsertData(
                table: "ReferentialProjections",
                columns: ["Kind", "Code", "Active", "RequiresOrderRegistration", "UpdatedAt"],
                values: values);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Acts");

            migrationBuilder.DropTable(
                name: "MembershipLinks");

            migrationBuilder.DropTable(
                name: "Memberships");

            migrationBuilder.DropTable(
                name: "ProcessedIntegrationMessages");

            migrationBuilder.DropTable(
                name: "ProfessionalDocuments");

            migrationBuilder.DropTable(
                name: "Professionals");

            migrationBuilder.DropTable(
                name: "ReferentialProjections");
        }
    }
}
