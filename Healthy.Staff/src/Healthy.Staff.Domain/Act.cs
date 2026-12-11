using Healthy.Shared.Domain.Common;

namespace Healthy.Staff.Domain;

/// <summary>Acte (motif de consultation) d'un professionnel dans un établissement (RG-018), soumis à la RLS.</summary>
public sealed class Act : AggregateRoot, IEstablishmentScoped
{
    private Act()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Professionnel porteur de l'acte.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Libellé.</summary>
    public string Label { get; private set; } = string.Empty;

    /// <summary>Durée en minutes (multiple de 5, de 5 à 240).</summary>
    public int DurationMinutes { get; private set; }

    /// <summary>Tarif en francs CFA (XOF), entier.</summary>
    public int FeeXof { get; private set; }

    /// <summary>Acompte en francs CFA (XOF), entier.</summary>
    public int DepositXof { get; private set; }

    /// <summary>Pris en charge par la CMU.</summary>
    public bool CmuCovered { get; private set; }

    /// <summary>Réservable en ligne.</summary>
    public bool OnlineBooking { get; private set; }

    /// <summary>Crée un acte (RG-018).</summary>
    public static Result<Act> Create(
        Guid establishmentId, Guid professionalId, string label, int durationMinutes, int feeXof, int depositXof, bool cmuCovered, bool onlineBooking)
    {
        var act = new Act { EstablishmentId = establishmentId };
        var applied = act.Apply(professionalId, label, durationMinutes, feeXof, depositXof, cmuCovered, onlineBooking);
        return applied.IsFailure ? Result.Failure<Act>(applied.Error) : Result.Success(act);
    }

    /// <summary>Modifie l'acte ; inchangé en cas d'échec.</summary>
    public Result Update(Guid professionalId, string label, int durationMinutes, int feeXof, int depositXof, bool cmuCovered, bool onlineBooking) =>
        Apply(professionalId, label, durationMinutes, feeXof, depositXof, cmuCovered, onlineBooking);

    private Result Apply(Guid professionalId, string label, int durationMinutes, int feeXof, int depositXof, bool cmuCovered, bool onlineBooking)
    {
        if (durationMinutes is < 5 or > 240 || durationMinutes % 5 != 0)
            return Result.Failure(StaffErrors.ActDurationInvalid);
        if (string.IsNullOrWhiteSpace(label))
            return Result.Failure(StaffErrors.ActInvalid("The act label is required."));
        if (feeXof < 0 || depositXof < 0)
            return Result.Failure(StaffErrors.ActInvalid("Amounts in XOF cannot be negative."));

        ProfessionalId = professionalId;
        Label = label.Trim();
        DurationMinutes = durationMinutes;
        FeeXof = feeXof;
        DepositXof = depositXof;
        CmuCovered = cmuCovered;
        OnlineBooking = onlineBooking;
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }
}
