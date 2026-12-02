using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.DTOs;

/// <summary>
/// Réponse décrivant un membre du personnel.
/// </summary>
public sealed record StaffResponse
{
    public Guid Id { get; init; }
    public string EmployeeNumber { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public StaffType StaffType { get; init; }
    public string Role { get; init; } = string.Empty;
    /// <summary>Service d'affectation du membre du personnel (par exemple Emergency, Surgery). Obligatoire pour le personnel médical.</summary>
    public string? Department { get; init; }
    /// <summary>Spécialités (le personnel médical peut en avoir plusieurs).</summary>
    public IReadOnlyList<string> Specialties { get; init; } = [];
    /// <summary>Créneaux hebdomadaires récurrents du planning ; les services du personnel sont gérés selon ce planning.</summary>
    public IReadOnlyList<StaffScheduleEntryDto> Schedule { get; init; } = [];
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}
