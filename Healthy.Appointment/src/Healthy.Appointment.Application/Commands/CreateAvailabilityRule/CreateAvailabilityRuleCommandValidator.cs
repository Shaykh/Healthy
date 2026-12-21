using FluentValidation;

namespace Healthy.Appointment.Application.Commands.CreateAvailabilityRule;

/// <summary>
/// Validateur de <see cref="CreateAvailabilityRuleCommand"/>. Les contrôles de forme (heures, jour, actes, validité, références) sont faits par le handler, qui répond avec le code
/// stable <c>appointment.invalid_availability_rule</c> du contrat (un échec de validateur donnerait <c>common.validation</c>).
/// </summary>
public sealed class CreateAvailabilityRuleCommandValidator : AbstractValidator<CreateAvailabilityRuleCommand>
{
}
