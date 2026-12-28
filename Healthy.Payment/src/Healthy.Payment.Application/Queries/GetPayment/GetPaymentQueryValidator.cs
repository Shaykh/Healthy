using FluentValidation;

namespace Healthy.Payment.Application.Queries.GetPayment;

public sealed class GetPaymentQueryValidator : AbstractValidator<GetPaymentQuery>
{
    public GetPaymentQueryValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}
