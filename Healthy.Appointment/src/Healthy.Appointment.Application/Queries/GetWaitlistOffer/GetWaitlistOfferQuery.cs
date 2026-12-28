using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetWaitlistOffer;

/// <summary>Lit une offre de liste d'attente (<c>getWaitlistOffer</c>).</summary>
public sealed record GetWaitlistOfferQuery(Guid OfferId) : IQuery<Result<WaitlistOfferResponse>>;
