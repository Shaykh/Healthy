using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Domain;

/// <summary>Genres de référentiels du contrat (<c>listReferentials</c>, <c>upsertReferential</c>).</summary>
public static class ReferentialKinds
{
    /// <summary>Spécialités.</summary>
    public const string Specialties = "specialties";
    /// <summary>Professions.</summary>
    public const string Professions = "professions";
    /// <summary>Communes.</summary>
    public const string Communes = "communes";
    /// <summary>Quartiers.</summary>
    public const string Neighbourhoods = "neighbourhoods";

    /// <summary>Genres connus.</summary>
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { Specialties, Professions, Communes, Neighbourhoods };
}

/// <summary>
/// Entrée d'un référentiel transverse (non soumis à la RLS, D3, D15). Une entrée désactivée n'est plus proposée mais reste lisible par les profils qui la portent.
/// </summary>
public sealed class ReferentialEntry
{
    private ReferentialEntry()
    {
    }

    /// <summary>Genre (<see cref="ReferentialKinds"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Code stable (kebab-case ASCII).</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Libellé français.</summary>
    public string Label { get; private set; } = string.Empty;

    /// <summary>Code parent (la commune d'un quartier), ou <see langword="null"/>.</summary>
    public string? ParentCode { get; private set; }

    /// <summary>Entrée proposée.</summary>
    public bool Active { get; private set; } = true;

    /// <summary>Professions seulement : inscription à un Ordre exigée (pièce de RG-010).</summary>
    public bool? RequiresOrderRegistration { get; private set; }

    /// <summary>Crée une entrée après contrôle du genre, du code et du libellé.</summary>
    public static Result<ReferentialEntry> Create(string kind, string code, string label, string? parentCode, bool active, bool? requiresOrderRegistration)
    {
        var validation = Validate(kind, code, label);
        if (validation.IsFailure)
            return Result.Failure<ReferentialEntry>(validation.Error);

        var entry = new ReferentialEntry { Kind = kind, Code = code.Trim() };
        entry.Apply(label, parentCode, active, requiresOrderRegistration);
        return Result.Success(entry);
    }

    /// <summary>Met à jour l'entrée (libellé, parent, activation, exigence d'Ordre pour les professions).</summary>
    public Result Update(string label, string? parentCode, bool active, bool? requiresOrderRegistration)
    {
        var validation = Validate(Kind, Code, label);
        if (validation.IsFailure)
            return validation;

        Apply(label, parentCode, active, requiresOrderRegistration);
        return Result.Success();
    }

    private void Apply(string label, string? parentCode, bool active, bool? requiresOrderRegistration)
    {
        Label = label.Trim();
        ParentCode = string.IsNullOrWhiteSpace(parentCode) ? null : parentCode.Trim();
        Active = active;
        RequiresOrderRegistration = Kind == ReferentialKinds.Professions ? requiresOrderRegistration ?? false : null;
    }

    private static Result Validate(string kind, string code, string label)
    {
        if (!ReferentialKinds.All.Contains(kind))
            return Result.Failure(DirectoryErrors.UnknownReferentialKind(kind));
        if (string.IsNullOrWhiteSpace(code) || code.Length > 100)
            return Result.Failure(DirectoryErrors.InvalidReferentialItem("The code is required (100 characters at most)."));
        if (string.IsNullOrWhiteSpace(label) || label.Length > 200)
            return Result.Failure(DirectoryErrors.InvalidReferentialItem("The label is required (200 characters at most)."));
        return Result.Success();
    }
}
