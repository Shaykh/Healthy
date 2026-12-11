using FluentValidation;

namespace Healthy.Directory.Application.Queries.GetMyEstablishments;

/// <summary>Validateur de <see cref="GetMyEstablishmentsQuery"/>.</summary>
public sealed class GetMyEstablishmentsQueryValidator : AbstractValidator<GetMyEstablishmentsQuery>
{
    public GetMyEstablishmentsQueryValidator()
    {
        RuleFor(x => x.EstablishmentIds).NotNull();
    }
}
