using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Establishments;

/// <summary>Ligne de la table de test <c>isolation_items</c>, rattachée à un établissement et à un patient.</summary>
public sealed class IsolationItem : IEstablishmentScoped, IPatientScoped
{
    /// <summary>Identifiant de la ligne.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <inheritdoc />
    public Guid EstablishmentId { get; set; }

    /// <inheritdoc />
    public Guid PatientId { get; set; }

    /// <summary>Libellé libre, utilisé pour reconnaître les lignes dans les assertions.</summary>
    public string Label { get; set; } = string.Empty;
}

/// <summary>
/// <c>DbContext</c> de test de l'isolation (itération 09) : table <c>isolation_items</c> (<c>id</c>, <c>establishment_id</c>, <c>patient_id</c>, <c>label</c>)
/// avec le filtre global (<c>ApplyEstablishmentQueryFilters</c>) ; la RLS est créée par la migration de test. L'établissement et le patient actifs sont lus
/// dans <see cref="IEstablishmentContext"/> à la construction, comme le fera chaque <c>DbContext</c> de service (D11).
/// </summary>
public sealed class IsolationTestDbContext(DbContextOptions<IsolationTestDbContext> options, IEstablishmentContext establishmentContext)
    : DbContext(options), IEstablishmentFilterSource
{
    /// <inheritdoc />
    public Guid? CurrentEstablishmentId { get; } = establishmentContext.EstablishmentId;

    /// <inheritdoc />
    public Guid? CurrentPatientId { get; } = establishmentContext.PatientId;

    /// <summary>Lignes de la table <c>isolation_items</c>.</summary>
    public DbSet<IsolationItem> Items => Set<IsolationItem>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IsolationItem>(entity =>
        {
            entity.ToTable("isolation_items");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.EstablishmentId).HasColumnName("establishment_id");
            entity.Property(e => e.PatientId).HasColumnName("patient_id");
            entity.Property(e => e.Label).HasColumnName("label");
        });

        modelBuilder.ApplyEstablishmentQueryFilters(this);
    }
}

/// <summary>Migration de test : crée <c>isolation_items</c> puis active la RLS par <c>EnableEstablishmentRls</c>.</summary>
[DbContext(typeof(IsolationTestDbContext))]
[Migration("20261203000000_CreateIsolationItems")]
public sealed class CreateIsolationItems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "isolation_items",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                establishment_id = table.Column<Guid>(type: "uuid", nullable: false),
                patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                label = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table => table.PrimaryKey("pk_isolation_items", x => x.id));

        migrationBuilder.EnableEstablishmentRls("isolation_items", patientColumn: "patient_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("isolation_items");
}
