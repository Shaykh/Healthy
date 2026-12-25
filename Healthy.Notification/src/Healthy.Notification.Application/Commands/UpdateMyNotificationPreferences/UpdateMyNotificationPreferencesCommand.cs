using FluentValidation;
using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Commands.UpdateMyNotificationPreferences;

/// <summary>Enregistre mes préférences (<c>updateMyNotificationPreferences</c>) ; les deux champs sont obligatoires.</summary>
public sealed record UpdateMyNotificationPreferencesCommand(bool? Reminders, bool? Email) : ICommand<Result<NotificationPreferencesResponse>>;

/// <summary>La présence des champs est contrôlée par le gestionnaire (code <c>notification.invalid_preferences</c>).</summary>
public sealed class UpdateMyNotificationPreferencesCommandValidator : AbstractValidator<UpdateMyNotificationPreferencesCommand>;

/// <summary>Crée ou remplace les préférences du patient connecté.</summary>
public sealed class UpdateMyNotificationPreferencesCommandHandler(ICurrentUser user, INotificationPreferenceRepository preferences, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateMyNotificationPreferencesCommand, Result<NotificationPreferencesResponse>>
{
    public async Task<Result<NotificationPreferencesResponse>> HandleAsync(UpdateMyNotificationPreferencesCommand command, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } patientId)
            return Result.Failure<NotificationPreferencesResponse>(Error.Forbidden("Only a patient has notification preferences."));
        if (command.Reminders is not { } reminders || command.Email is not { } email)
            return Result.Failure<NotificationPreferencesResponse>(Error.Validation("notification.invalid_preferences", "Both reminders and email are required."));

        var preference = await preferences.GetAsync(patientId, cancellationToken);
        if (preference is null)
        {
            preference = NotificationPreference.Create(patientId);
            await preferences.AddAsync(preference, cancellationToken);
        }

        preference.Update(reminders, email);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(new NotificationPreferencesResponse(preference.Reminders, preference.Email));
    }
}
