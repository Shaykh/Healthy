using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetBookingConditions;

/// <summary>La présence des paramètres est contrôlée par le gestionnaire (code stable du contrat).</summary>
public sealed class GetBookingConditionsQueryValidator : AbstractValidator<GetBookingConditionsQuery>;
