using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>Erreurs de l'agenda (codes stables <c>appointment.*</c> du contrat <c>openapi.yaml</c>).</summary>
public static class AgendaErrors
{
    /// <summary>Plage invalide (heures, jour, acte, site, praticien, validité) : 400 <c>appointment.invalid_availability_rule</c>.</summary>
    public static Error InvalidAvailabilityRule(string message) => Error.Validation("appointment.invalid_availability_rule", message);

    /// <summary>Plage qui recoupe une autre plage du praticien (RG-033) : 409 <c>appointment.availability_overlap</c> avec l'extension <c>conflicts</c>.</summary>
    public static Error AvailabilityOverlap(IReadOnlyList<AvailabilityConflict> conflicts) =>
        Error.Conflict("appointment.availability_overlap", "The availability overlaps another availability of the practitioner.")
            .WithExtension("conflicts", conflicts.Select(c => new
            {
                weekday = c.Weekday,
                startTime = c.StartTime.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                endTime = c.EndTime.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                sameEstablishment = c.SameEstablishment
            }).ToList());

    /// <summary>Plage inconnue ou d'un autre établissement : 404 <c>appointment.availability_rule_not_found</c>.</summary>
    public static Error AvailabilityRuleNotFound(Guid ruleId) => Error.NotFound("appointment.availability_rule_not_found", "Availability rule", ruleId);

    /// <summary>Blocage inconnu ou d'un autre établissement : 404 <c>appointment.block_not_found</c>.</summary>
    public static Error BlockNotFound(Guid blockId) => Error.NotFound("appointment.block_not_found", "Block", blockId);

    /// <summary>Blocage invalide (<c>to</c> non postérieur à <c>from</c>) : 400 <c>appointment.invalid_block</c>.</summary>
    public static Error InvalidBlock(string message) => Error.Validation("appointment.invalid_block", message);

    /// <summary>Blocage qui contient des rendez-vous (RG-045) : 409 <c>appointment.block_has_appointments</c> avec l'extension <c>appointments</c>.</summary>
    public static Error BlockHasAppointments(IReadOnlyList<(Guid Id, DateTime Start)> appointments) =>
        Error.Conflict("appointment.block_has_appointments", "The period contains appointments to handle first.")
            .WithExtension("appointments", appointments.Select(a => new { id = a.Id, start = DateTime.SpecifyKind(a.Start, DateTimeKind.Utc) }).ToList());

    /// <summary>Blocage qui recoupe un autre blocage du praticien : 409 <c>appointment.block_overlap</c>.</summary>
    public static Error BlockOverlap() => Error.Conflict("appointment.block_overlap", "The period overlaps another block of the practitioner.");

    /// <summary>Requête de créneaux invalide : 400 <c>appointment.invalid_slot_query</c>.</summary>
    public static Error InvalidSlotQuery(string message) => Error.Validation("appointment.invalid_slot_query", message);

    /// <summary>Requête d'agenda invalide (paramètre absent, fenêtre inversée ou de plus de 42 jours) : 400 <c>appointment.invalid_agenda_query</c>.</summary>
    public static Error InvalidAgendaQuery(string message) => Error.Validation("appointment.invalid_agenda_query", message);

    /// <summary>Un praticien qui agit sur l'agenda d'un confrère : 403 <c>appointment.agenda_not_allowed</c>.</summary>
    public static Error AgendaNotAllowed() => Error.Forbidden("appointment.agenda_not_allowed", "The agenda of another practitioner cannot be managed.");

    /// <summary>Praticien étranger à l'établissement actif : 404 <c>appointment.professional_not_found</c>.</summary>
    public static Error ProfessionalNotFound(Guid professionalId) => Error.NotFound("appointment.professional_not_found", "Professional", professionalId);
}
