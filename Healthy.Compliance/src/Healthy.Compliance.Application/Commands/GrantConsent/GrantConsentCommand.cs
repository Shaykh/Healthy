using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Commands.GrantConsent;

/// <summary>Commande d'octroi d'un consentement (<c>grantConsent</c>).</summary>
/// <param name="PatientId">Personne à charge concernée ; absent, le demandeur.</param>
/// <param name="Kind">Nature du consentement.</param>
/// <param name="Version">Version du texte, qui doit être celle en vigueur.</param>
public sealed record GrantConsentCommand(Guid? PatientId, string Kind, string Version) : ICommand<Result<ConsentResponse>>;
