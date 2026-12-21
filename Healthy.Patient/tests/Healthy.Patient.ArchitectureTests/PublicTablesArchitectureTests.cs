using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Patient.ArchitectureTests;

/// <summary>
/// Exception « table publique sans RLS » de la projection <c>directory_listings</c> (itération 14, D8) : la liste des entités du modèle qui ne portent pas le marqueur
/// <see cref="IPatientScoped"/> est <b>figée</b>. Ajouter une entité à cette liste est une décision explicite ; <c>DirectoryListing</c> ne stocke que des données publiques
/// (nature, identifiant, nom affiché, publication, date de l'événement), vérifié ci-dessous, comme <c>search_entries</c> de Directory.
/// </summary>
public sealed class PublicTablesArchitectureTests
{
    /// <summary>Entités sans marqueur de patient : <c>Patients</c> et <c>Dependencies</c> (RLS sur leurs propres colonnes), compteur annuel (<c>AnnualNumberCounter</c>), messagerie et la projection publique de l'itération 14.</summary>
    private static readonly string[] ExpectedEntitiesWithoutPatientScope = ["AnnualNumberCounter", "Dependency", "DirectoryListing", "OutboxMessage", "Patient", "ProcessedIntegrationMessage"];

    /// <summary>Colonnes autorisées de la projection publique.</summary>
    private static readonly string[] DirectoryListingColumns = ["DisplayName", "Published", "TargetId", "TargetKind", "UpdatedAt"];

    private static IReadOnlyList<Microsoft.EntityFrameworkCore.Metadata.IEntityType> EntityTypes()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>().UseNpgsql("Host=localhost;Database=model-only;Username=x;Password=x").Options;
        using var context = new PatientDbContext(options);
        return context.Model.GetEntityTypes().ToList();
    }

    [Fact]
    public void Given_PatientModel_When_ListingEntitiesWithoutPatientScope_Then_TheListIsTheFrozenOne()
    {
        var withoutScope = EntityTypes()
            .Where(type => !typeof(IPatientScoped).IsAssignableFrom(type.ClrType))
            .Select(type => type.ClrType.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        withoutScope.ShouldBe(ExpectedEntitiesWithoutPatientScope);
    }

    [Fact]
    public void Given_DirectoryListingProjection_When_ReadingItsColumns_Then_OnlyPublicColumnsExist()
    {
        var columns = EntityTypes().Single(type => type.ClrType.Name == "DirectoryListing").GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();

        columns.ShouldBe(DirectoryListingColumns);
    }

    [Fact]
    public void Given_FavoriteEntity_When_CheckingItsScope_Then_ItIsPatientScoped()
    {
        typeof(IPatientScoped).IsAssignableFrom(EntityTypes().Single(type => type.ClrType.Name == "Favorite").ClrType).ShouldBeTrue();
    }
}
