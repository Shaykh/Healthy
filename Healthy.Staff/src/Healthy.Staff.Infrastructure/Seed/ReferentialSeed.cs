namespace Healthy.Staff.Infrastructure.Seed;

/// <summary>
/// Projection initiale des professions et spécialités (D15) : copie des codes et du drapeau <c>requiresOrderRegistration</c> du seed de Directory
/// (<c>Healthy.Directory.Infrastructure/Seed/referentials.json</c>), pour que Staff fonctionne avant le premier <c>directory.referential-changed</c>. Un test compare
/// cette liste au fichier de Directory ; ensuite, l'événement fait foi (mise à jour idempotente de la projection).
/// </summary>
public static class ReferentialSeed
{
    /// <summary>Instant d'initialisation : antérieur à tout événement, qui l'emporte donc toujours.</summary>
    public static readonly DateTime SeededAt = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Professions : code et inscription à un Ordre exigée.</summary>
    public static readonly IReadOnlyList<(string Code, bool RequiresOrderRegistration)> Professions =
    [
        ("medecin", true), ("chirurgien-dentiste", true), ("pharmacien", true), ("sage-femme", true), ("infirmier", false),
        ("kinesitherapeute", false), ("psychologue", false), ("orthophoniste", false), ("dieteticien", false), ("technicien-laboratoire", false)
    ];

    /// <summary>Codes des spécialités.</summary>
    public static readonly IReadOnlyList<string> Specialties =
    [
        "medecine-generale", "medecine-interne", "pediatrie", "gynecologie-obstetrique", "cardiologie", "dermatologie", "ophtalmologie", "orl",
        "gastro-enterologie", "neurologie", "psychiatrie", "rhumatologie", "endocrinologie-diabetologie", "pneumologie", "nephrologie", "urologie",
        "infectiologie", "chirurgie-generale", "traumatologie-orthopedie", "radiologie", "odontologie-generale", "orthodontie"
    ];
}
