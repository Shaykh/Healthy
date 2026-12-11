using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetEstablishmentForVerification;

/// <summary>Dossier d'un établissement pour le back-office (<c>getEstablishmentForVerification</c>, POL-190).</summary>
public sealed record GetEstablishmentForVerificationQuery(Guid EstablishmentId) : IQuery<Result<EstablishmentVerificationFileResponse>>;
