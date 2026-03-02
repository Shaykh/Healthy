using Healthy.Patient.Application.DTOs;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Application.Queries.GetPatients;

/// <summary>
/// Query to get a paginated list of patients with optional search.
/// </summary>
public sealed record GetPatientsQuery(
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<PatientResponse>>>;
