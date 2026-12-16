using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Api.Generated.Models;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Serialization;

namespace Healthy.Mobile.Core.Patients;

/// <summary>
/// Adaptateur de <see cref="IPatientAccountApi"/> sur le client d'API généré (Kiota). Les créations portent un <c>Idempotency-Key</c> (UUID) ;
/// une erreur du serveur (problem+json) ou du réseau est rendue en <see cref="ApiResult"/>.
/// </summary>
public sealed class PatientAccountApi : IPatientAccountApi
{
    private readonly HealthyApiClient _client;

    /// <summary>Crée l'adaptateur sur le client d'API.</summary>
    public PatientAccountApi(HealthyApiClient client)
    {
        _client = client;
    }

    /// <inheritdoc />
    public Task<ApiResult<PatientProfileModel>> GetProfileAsync(CancellationToken cancellationToken = default) =>
        CallAsync(async () => ToModel(await _client.Api.V1.Patients.Me.GetAsync(cancellationToken: cancellationToken)));

    /// <inheritdoc />
    public Task<ApiResult<PatientProfileModel>> SaveProfileAsync(PatientProfileForm form, CancellationToken cancellationToken = default) =>
        CallAsync(async () => ToModel(await _client.Api.V1.Patients.Me.PutAsync(ToInput(form), cancellationToken: cancellationToken)));

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<PatientProfileModel>>> ListDependentsAsync(CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<PatientProfileModel>>(async () =>
            (await _client.Api.V1.Patients.Me.Dependents.GetAsync(cancellationToken: cancellationToken) ?? []).Select(ToModel).ToList());

    /// <inheritdoc />
    public Task<ApiResult<PatientProfileModel>> AddDependentAsync(DependentForm form, CancellationToken cancellationToken = default) =>
        CallAsync(async () => ToModel(await _client.Api.V1.Patients.Me.Dependents.PostAsync(ToInput(form), Idempotent, cancellationToken)));

    /// <inheritdoc />
    public Task<ApiResult<PatientProfileModel>> UpdateDependentAsync(Guid dependentId, DependentForm form, CancellationToken cancellationToken = default) =>
        CallAsync(async () => ToModel(await _client.Api.V1.Patients.Me.Dependents[dependentId].PutAsync(ToInput(form), cancellationToken: cancellationToken)));

    /// <inheritdoc />
    public async Task<ApiResult> RemoveDependentAsync(Guid dependentId, CancellationToken cancellationToken = default)
    {
        var result = await CallAsync(async () =>
        {
            await _client.Api.V1.Patients.Me.Dependents[dependentId].DeleteAsync(cancellationToken: cancellationToken);
            return true;
        });
        return result.IsSuccess ? ApiResult.Success() : ApiResult.Failure(result.Problem!);
    }

    /// <inheritdoc />
    public Task<ApiResult<PatientProfileModel>> AddGuardianAsync(Guid dependentId, string phone, bool legalRepresentative, CancellationToken cancellationToken = default) =>
        CallAsync(async () => ToModel(await _client.Api.V1.Patients.Me.Dependents[dependentId].Guardians.PostAsync(
            new DependentGuardianInput { Phone = phone, LegalRepresentative = legalRepresentative }, Idempotent, cancellationToken)));

    /// <inheritdoc />
    public Task<ApiResult<ConsentsModel>> GetConsentsAsync(Guid? patientId, CancellationToken cancellationToken = default) =>
        CallAsync(async () =>
        {
            var consents = await _client.Api.V1.Consents.Me.GetAsync(c => c.QueryParameters.PatientId = patientId, cancellationToken);
            return new ConsentsModel(consents?.PatientId, consents?.ConsentsComplete ?? false, (consents?.Items ?? []).Select(ToModel).ToList());
        });

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<ConsentRequirementModel>>> GetConsentRequirementsAsync(CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<ConsentRequirementModel>>(async () =>
            (await _client.Api.V1.Consents.Requirements.GetAsync(cancellationToken: cancellationToken))?.Items?
                .Select(r => new ConsentRequirementModel(Wire(r.Kind), r.Version ?? string.Empty, r.Required ?? false, r.Text ?? string.Empty)).ToList() ?? []);

    /// <inheritdoc />
    public Task<ApiResult<ConsentModel>> GrantConsentAsync(string kind, string version, Guid? patientId, CancellationToken cancellationToken = default) =>
        CallAsync(async () => ToModel(await _client.Api.V1.Consents.PostAsync(
            new ConsentInput { Kind = ParseKind(kind), Version = version, PatientId = patientId }, Idempotent, cancellationToken)));

    /// <inheritdoc />
    public Task<ApiResult<ConsentModel>> RevokeConsentAsync(Guid consentId, CancellationToken cancellationToken = default) =>
        CallAsync(async () => ToModel(await _client.Api.V1.Consents[consentId].Revoke.PostAsync(cancellationToken: cancellationToken)));

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<CommuneModel>>> ListCommunesAsync(CancellationToken cancellationToken = default) =>
        CallAsync<IReadOnlyList<CommuneModel>>(async () =>
            (await _client.Api.V1.Directory.Referentials["communes"].GetAsync(cancellationToken: cancellationToken) ?? [])
                .Where(i => !string.IsNullOrEmpty(i.Code)).Select(i => new CommuneModel(i.Code!, i.Label ?? i.Code!)).ToList());

    /// <inheritdoc />
    public Task<ApiResult<DeletionRequestModel>> RequestAccountDeletionAsync(CancellationToken cancellationToken = default) =>
        CallAsync(async () =>
        {
            var request = await _client.Api.V1.Patients.Me.DeletionRequest.PostAsync(Idempotent, cancellationToken);
            return new DeletionRequestModel(request?.RequestedAt, request?.EffectiveAt);
        });

    private static void Idempotent(RequestConfiguration<DefaultQueryParameters> configuration) =>
        configuration.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

    private static async Task<ApiResult<T>> CallAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return ApiResult<T>.Success(await call());
        }
        catch (Problem problem)
        {
            return ApiResult<T>.Failure(ApiProblem.From(problem));
        }
        catch (ApiException exception)
        {
            return ApiResult<T>.Failure(new ApiProblem { Status = exception.ResponseStatusCode, Code = ApiProblemReader.GenericCodeFor(exception.ResponseStatusCode) });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return ApiResult<T>.Failure(new ApiProblem { Status = 502, Code = ApiProblemReader.GenericCodeFor(502) });
        }
    }

    private static string Wire(ConsentRequirement_kind? kind) => kind switch
    {
        ConsentRequirement_kind.Terms_of_use => "terms_of_use",
        ConsentRequirement_kind.Data_processing => "data_processing",
        _ => string.Empty,
    };

    private static ConsentInput_kind? ParseKind(string kind) => kind switch
    {
        "terms_of_use" => ConsentInput_kind.Terms_of_use,
        "data_processing" => ConsentInput_kind.Data_processing,
        "health_data_processing" => ConsentInput_kind.Health_data_processing,
        "teleconsultation" => ConsentInput_kind.Teleconsultation,
        "record_sharing" => ConsentInput_kind.Record_sharing,
        "marketing" => ConsentInput_kind.Marketing,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown consent kind."),
    };

    private static DateOnly? ToDateOnly(Date? date) => date is { } value ? new DateOnly(value.Year, value.Month, value.Day) : null;

    private static Date? ToDate(DateOnly? date) => date is { } value ? new Date(value.Year, value.Month, value.Day) : null;

    private static string? Wire(Coverage_kind? kind) => kind switch
    {
        Coverage_kind.Cmu => "cmu",
        Coverage_kind.Insurance => "insurance",
        _ => null,
    };

    private static PatientProfileModel ToModel(PatientProfile? profile) => profile is null ? new PatientProfileModel() : new PatientProfileModel
    {
        Id = profile.Id,
        FirstName = profile.FirstName,
        LastName = profile.LastName,
        DateOfBirth = ToDateOnly(profile.DateOfBirth),
        Gender = profile.Gender,
        Phone = profile.Phone,
        Email = profile.Email,
        Address = profile.Address,
        CommuneCode = profile.CommuneCode,
        EmergencyContact = profile.EmergencyContact is null ? null : new EmergencyContactModel(profile.EmergencyContact.Name, profile.EmergencyContact.Phone),
        Coverages = (profile.Coverages ?? []).Select(c => new CoverageModel(Wire(c.Kind) ?? string.Empty, c.Number, c.InsurerCode, ToDateOnly(c.ValidTo), c.Verified ?? false)).ToList(),
        Guardians = (profile.Guardians ?? []).Select(g => new DependentGuardianModel(g.FirstName ?? string.Empty, g.LastName ?? string.Empty, g.LegalRepresentative ?? false, g.Self ?? false)).ToList(),
        Status = profile.Status switch
        {
            PatientProfile_status.Active => PatientStatuses.Active,
            PatientProfile_status.Deletion_pending => PatientStatuses.DeletionPending,
            _ => null,
        },
        DeletionEffectiveAt = profile.DeletionEffectiveAt,
        DeletionCancelledAt = profile.DeletionCancelledAt,
        MissingFields = (profile.MissingFields ?? []).Select(f => f switch
        {
            PatientProfile_missingFields.FirstName => "firstName",
            PatientProfile_missingFields.LastName => "lastName",
            PatientProfile_missingFields.DateOfBirth => "dateOfBirth",
            PatientProfile_missingFields.Gender => "gender",
            _ => string.Empty,
        }).Where(f => f.Length > 0).ToList(),
        Relationship = profile.Relationship,
        LegalRepresentative = profile.LegalRepresentative,
    };

    private static ConsentModel ToModel(Consent? consent) => new(
        consent?.Id ?? Guid.Empty,
        consent?.Kind ?? string.Empty,
        consent?.Version ?? string.Empty,
        consent?.GrantedAt,
        consent?.RevokedAt);

    private static PatientProfileInput ToInput(PatientProfileForm form) => new()
    {
        FirstName = form.FirstName,
        LastName = form.LastName,
        DateOfBirth = ToDate(form.DateOfBirth),
        Gender = form.Gender,
        Email = form.Email,
        Address = form.Address,
        CommuneCode = form.CommuneCode,
        EmergencyContact = form.EmergencyContact is null ? null : new EmergencyContact { Name = form.EmergencyContact.Name, Phone = form.EmergencyContact.Phone },
        Coverages = form.Coverages.Select(c => new Coverage
        {
            Kind = c.Kind switch
            {
                "cmu" => Coverage_kind.Cmu,
                "insurance" => Coverage_kind.Insurance,
                _ => null,
            },
            Number = c.Number,
            InsurerCode = c.InsurerCode,
            ValidTo = ToDate(c.ValidTo),
        }).ToList(),
    };

    private static DependentInput ToInput(DependentForm form) => new()
    {
        FirstName = form.FirstName,
        LastName = form.LastName,
        DateOfBirth = ToDate(form.DateOfBirth),
        Gender = form.Gender,
        Relationship = form.Relationship,
        LegalRepresentative = form.LegalRepresentative,
    };
}
