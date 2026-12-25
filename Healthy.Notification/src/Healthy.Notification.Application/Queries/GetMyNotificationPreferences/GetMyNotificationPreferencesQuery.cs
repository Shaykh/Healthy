using FluentValidation;
using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.GetMyNotificationPreferences;

/// <summary>Préférences du patient connecté (<c>getMyNotificationPreferences</c>).</summary>
public sealed record GetMyNotificationPreferencesQuery : IQuery<Result<NotificationPreferencesResponse>>;

/// <summary>Aucun paramètre à valider.</summary>
public sealed class GetMyNotificationPreferencesQueryValidator : AbstractValidator<GetMyNotificationPreferencesQuery>;

/// <summary>Sans enregistrement, les valeurs par défaut.</summary>
public sealed class GetMyNotificationPreferencesQueryHandler(ICurrentUser user, INotificationPreferenceRepository preferences)
    : IQueryHandler<GetMyNotificationPreferencesQuery, Result<NotificationPreferencesResponse>>
{
    public async Task<Result<NotificationPreferencesResponse>> HandleAsync(GetMyNotificationPreferencesQuery query, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } patientId)
            return Result.Failure<NotificationPreferencesResponse>(Error.Forbidden("Only a patient has notification preferences."));

        var preference = await preferences.GetAsync(patientId, cancellationToken) ?? NotificationPreference.Create(patientId);
        return Result.Success(new NotificationPreferencesResponse(preference.Reminders, preference.Email));
    }
}
