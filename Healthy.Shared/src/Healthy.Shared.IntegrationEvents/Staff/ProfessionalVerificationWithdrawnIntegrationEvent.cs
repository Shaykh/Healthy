namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.professional-verification-withdrawn</c>) lorsqu'un profil <c>verified</c> ou <c>pending</c> repasse à <c>draft</c> parce qu'un champ vérifié (profession ou numéro d'Ordre)
/// a changé (D6). Consommé par Directory : le professionnel n'est plus vérifié, la publication de ses établissements est recalculée (RG-013).
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record ProfessionalVerificationWithdrawnIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
}
