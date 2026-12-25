using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetWaitlistOffer;

/// <summary>Valide l'identifiant.</summary>
public sealed class GetWaitlistOfferQueryValidator : AbstractValidator<GetWaitlistOfferQuery>
{
    public GetWaitlistOfferQueryValidator()
    {
        RuleFor(x => x.OfferId).NotEmpty();
    }
}
