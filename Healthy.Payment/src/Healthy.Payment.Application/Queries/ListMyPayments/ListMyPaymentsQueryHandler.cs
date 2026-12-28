using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.ListMyPayments;

/// <summary>Paiements du patient connecté et de ses personnes à charge ; les critères sont explicites, quel que soit l'en-tête d'établissement.</summary>
public sealed class ListMyPaymentsQueryHandler(
    ICurrentUser user,
    IAccessGuard guard,
    IGuardianshipDirectory guardianships,
    IPaymentRepository payments,
    IRefundRepository refunds) : IQueryHandler<ListMyPaymentsQuery, Result<PagedPaymentsResponse>>
{
    public async Task<Result<PagedPaymentsResponse>> HandleAsync(ListMyPaymentsQuery query, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } caller)
            return Fail(PaymentErrors.PatientNotFound());
        if (!ListFilters.TryGuid(query.AppointmentId, out var appointmentId) || !ListFilters.TryGuid(query.PatientId, out var patientId))
            return Fail(PaymentErrors.InvalidQuery("A query parameter is malformed."));

        IReadOnlyCollection<Guid> patients;
        if (patientId is { } requested)
        {
            if ((await guard.IsSelfOrGuardianAsync(requested, cancellationToken)).IsFailure)
                return Fail(PaymentErrors.PatientNotFound());
            patients = [requested];
        }
        else
        {
            patients = [caller, .. await guardianships.ListDependentIdsAsync(caller, cancellationToken)];
        }

        var (page, pageSize) = ListFilters.Paging(query.Page, query.PageSize);
        var (items, total) = await payments.ListAsync(new PaymentFilter(PatientIds: patients, AppointmentId: appointmentId), page, pageSize, cancellationToken);
        var related = await refunds.ListByPaymentsAsync(items.Select(p => p.Id).ToList(), cancellationToken);
        return Result.Success(new PagedPaymentsResponse(items.Select(p => p.ToResponse(related, PaymentAudience.Patient)).ToList(), page, pageSize, total));
    }

    private static Result<PagedPaymentsResponse> Fail(Error error) => Result.Failure<PagedPaymentsResponse>(error);
}
