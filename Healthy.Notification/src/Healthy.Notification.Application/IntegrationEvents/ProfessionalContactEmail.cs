using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>Résout les coordonnées d'un professionnel pour les e-mails qui lui sont destinés.</summary>
internal static class ProfessionalContactEmail
{
    /// <summary>
    /// Lit la projection ; son absence est transitoire (<c>staff.professional-registered</c> peut arriver plus tard) : l'exception provoque une reprise puis la file morte.
    /// </summary>
    public static async Task<ProfessionalContact> RequireAsync(IEmailProjectionRepository projections, Guid professionalId, CancellationToken cancellationToken) =>
        await projections.GetContactAsync(professionalId, cancellationToken)
        ?? throw new InvalidOperationException($"No contact projected yet for professional {professionalId}.");

    public static Task SendAsync(
        IEmailDispatcher dispatcher, Guid eventId, string template, ProfessionalContact contact, RenderedEmail email, CancellationToken cancellationToken) =>
        dispatcher.SendOnceAsync(eventId, template, contact.Id.ToString(), contact.Email, email, cancellationToken);
}
