using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Commands.UpdateEstablishmentSettings;

/// <summary>
/// Modification des paramètres de l'établissement actif (<c>updateEstablishmentSettings</c>, US-019) : une valeur absente garde la valeur en vigueur.
/// Chaque modification crée une version (D11).
/// </summary>
public sealed record UpdateEstablishmentSettingsCommand(
    Guid EstablishmentId,
    int? BookingHorizonDays,
    int? MinimumNoticeHours,
    int? FreeCancellationHours,
    bool? OnSitePaymentAllowed,
    int? DepositPercent,
    IReadOnlyList<string>? Reminders) : ICommand<Result<EstablishmentSettingsResponse>>;
