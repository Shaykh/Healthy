using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Domain;

namespace Healthy.Staff.Application.Common;

/// <summary>Construction de <c>staff.act-changed</c> (consommé par Directory et Appointment) ; l'établissement figure dans l'enveloppe.</summary>
internal static class ActEvents
{
    /// <summary>Événement décrivant l'état courant de l'acte.</summary>
    public static ActChangedIntegrationEvent Changed(Act act, bool deleted) => new()
    {
        ActId = act.Id,
        ProfessionalId = act.ProfessionalId,
        Label = act.Label,
        DurationMinutes = act.DurationMinutes,
        FeeXof = act.FeeXof,
        DepositXof = act.DepositXof,
        CmuCovered = act.CmuCovered,
        OnlineBooking = act.OnlineBooking,
        Deleted = deleted,
        EstablishmentId = act.EstablishmentId
    };
}
