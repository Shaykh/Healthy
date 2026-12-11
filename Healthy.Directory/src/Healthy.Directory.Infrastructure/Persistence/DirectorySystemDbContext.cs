using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>Ligne de la vue <c>pending_establishment_verifications</c> (file de vérification, identifiants et libellés seulement).</summary>
public sealed class PendingEstablishmentVerificationRow
{
    /// <summary>Identifiant de l'établissement (colonne <c>EstablishmentId</c> de la vue).</summary>
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public DateTime SubmittedAt { get; init; }
    public Guid[] DocumentIds { get; init; } = [];
}

/// <summary>Ligne de la vue <c>practitioner_establishments</c> : établissements d'un professionnel (identifiants seulement).</summary>
public sealed class PractitionerEstablishmentRow
{
    /// <summary>Identifiant de l'établissement (colonne <c>EstablishmentId</c> de la vue).</summary>
    public Guid Id { get; init; }
    public Guid ProfessionalId { get; init; }
}

/// <summary>Ligne de la vue <c>admin_establishment_search</c> (RCT-12-20) : identifiant, nom, type et statut d'un établissement non supprimé ; aucune adresse ni contact.</summary>
public sealed class AdminEstablishmentSearchRow
{
    /// <summary>Identifiant de l'établissement (colonne <c>EstablishmentId</c> de la vue).</summary>
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}

/// <summary>
/// Contexte « système » de Directory (D3), sous le rôle <c>healthy_directory_system</c> (chaîne <c>ConnectionStrings:DirectorySystem</c>) : lecture seule de trois
/// vues <c>security_invoker</c> qui traversent la RLS d'établissement (file des établissements en attente ; établissements d'un professionnel, pour réagir à
/// ses événements ; recherche de l'administrateur de plateforme, RCT-12-20). Aucun intercepteur de RLS : ce rôle n'a pas besoin du contexte d'établissement. Seul ce contexte utilise cette chaîne (vérifié par un test d'architecture).
/// </summary>
public sealed class DirectorySystemDbContext(DbContextOptions<DirectorySystemDbContext> options) : DbContext(options)
{
    public DbSet<PendingEstablishmentVerificationRow> PendingEstablishmentVerifications { get; set; } = null!;
    public DbSet<PractitionerEstablishmentRow> PractitionerEstablishments { get; set; } = null!;
    public DbSet<AdminEstablishmentSearchRow> AdminEstablishmentSearch { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PendingEstablishmentVerificationRow>(e =>
        {
            e.HasNoKey();
            e.ToView("pending_establishment_verifications");
            e.Property(x => x.Id).HasColumnName("EstablishmentId");
            e.Property(x => x.Name).HasColumnName("Name");
            e.Property(x => x.SubmittedAt).HasColumnName("SubmittedAt");
            e.Property(x => x.DocumentIds).HasColumnName("DocumentIds");
        });
        modelBuilder.Entity<PractitionerEstablishmentRow>(e =>
        {
            e.HasNoKey();
            e.ToView("practitioner_establishments");
            e.Property(x => x.Id).HasColumnName("EstablishmentId");
            e.Property(x => x.ProfessionalId).HasColumnName("ProfessionalId");
        });
        modelBuilder.Entity<AdminEstablishmentSearchRow>(e =>
        {
            e.HasNoKey();
            e.ToView("admin_establishment_search");
            e.Property(x => x.Id).HasColumnName("EstablishmentId");
            e.Property(x => x.Name).HasColumnName("Name");
            e.Property(x => x.Kind).HasColumnName("Kind");
            e.Property(x => x.Status).HasColumnName("Status");
        });
    }
}
