using FluentValidation;

namespace Healthy.Directory.Application.Commands.UpdateEstablishmentSettings;

/// <summary>
/// Validateur de <see cref="UpdateEstablishmentSettingsCommand"/> : les bornes (<c>EstablishmentSettingsBounds</c>) sont contrôlées par le domaine, pour répondre
/// le code stable <c>directory.setting_out_of_bounds</c> (le décorateur de validation ne renvoie que <c>common.validation</c>).
/// </summary>
public sealed class UpdateEstablishmentSettingsCommandValidator : AbstractValidator<UpdateEstablishmentSettingsCommand>
{
    public UpdateEstablishmentSettingsCommandValidator()
    {
        RuleFor(x => x.EstablishmentId).NotEmpty();
        RuleForEach(x => x.Reminders).NotEmpty().MaximumLength(32);
    }
}
