using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Guardianships;

/// <summary>Contexte EF Core qui porte la projection <c>guardianships</c> (le <c>DbContext</c> du service appelle <see cref="GuardianshipModelBuilderExtensions.ConfigureGuardianships"/>).</summary>
public interface IGuardianshipsDbContext
{
    /// <summary>Liens de responsabilité projetés.</summary>
    DbSet<GuardianshipEntry> Guardianships { get; }
}
