using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.ListMyWaitlistEntries;

/// <summary>Inscriptions actives du patient et de ses proches (<c>listMyWaitlistEntries</c>).</summary>
public sealed record ListMyWaitlistEntriesQuery : IQuery<Result<IReadOnlyList<WaitlistEntryResponse>>>;
