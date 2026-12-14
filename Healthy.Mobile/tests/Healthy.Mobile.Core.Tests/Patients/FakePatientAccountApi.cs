using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.Tests.Patients;

/// <summary>Port du compte patient contrôlé par les tests : chaque résultat est réglable, chaque appel est compté.</summary>
internal sealed class FakePatientAccountApi : IPatientAccountApi
{
    public static ApiProblem Problem(string code, int status = 400) => new() { Code = code, Status = status };

    public ApiResult<PatientProfileModel> Profile { get; set; } = ApiResult<PatientProfileModel>.Success(new PatientProfileModel { FirstName = "Awa", LastName = "Kone" });

    public ApiResult<PatientProfileModel> SaveResult { get; set; } = ApiResult<PatientProfileModel>.Success(new PatientProfileModel { FirstName = "Awa", LastName = "Kone" });

    public ApiResult<IReadOnlyList<PatientProfileModel>> Dependents { get; set; } = ApiResult<IReadOnlyList<PatientProfileModel>>.Success([]);

    public ApiResult<PatientProfileModel> DependentResult { get; set; } = ApiResult<PatientProfileModel>.Success(new PatientProfileModel());

    public ApiResult RemoveResult { get; set; } = ApiResult.Success();

    public ApiResult<ConsentsModel> Consents { get; set; } = ApiResult<ConsentsModel>.Success(new ConsentsModel(null, false, []));

    public ApiResult<IReadOnlyList<ConsentRequirementModel>> Requirements { get; set; } = ApiResult<IReadOnlyList<ConsentRequirementModel>>.Success(
        [new ConsentRequirementModel("terms_of_use", "2026-12", true, "CGU"), new ConsentRequirementModel("data_processing", "2026-12", true, "Donnees")]);

    public ApiResult<ConsentModel> ConsentResult { get; set; } = ApiResult<ConsentModel>.Success(new ConsentModel(Guid.NewGuid(), "terms_of_use", "2026-12", DateTimeOffset.UtcNow, null));

    public ApiResult<IReadOnlyList<CommuneModel>> Communes { get; set; } = ApiResult<IReadOnlyList<CommuneModel>>.Success([new CommuneModel("ABJ", "Abidjan")]);

    public ApiResult<DeletionRequestModel> Deletion { get; set; } = ApiResult<DeletionRequestModel>.Success(new DeletionRequestModel(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30)));

    public PatientProfileForm? SavedForm { get; set; }

    public DependentForm? DependentForm { get; private set; }

    public Guid? UpdatedDependent { get; private set; }

    public Guid? RemovedDependent { get; private set; }

    public (Guid Id, string Phone, bool Legal)? Guardian { get; private set; }

    public List<(string Kind, string Version, Guid? PatientId)> Granted { get; } = [];

    public List<Guid> Revoked { get; } = [];

    public int DeletionCalls { get; private set; }

    public Task<ApiResult<PatientProfileModel>> GetProfileAsync(CancellationToken cancellationToken = default) => Task.FromResult(Profile);

    public Task<ApiResult<PatientProfileModel>> SaveProfileAsync(PatientProfileForm form, CancellationToken cancellationToken = default)
    {
        SavedForm = form;
        return Task.FromResult(SaveResult);
    }

    public Task<ApiResult<IReadOnlyList<PatientProfileModel>>> ListDependentsAsync(CancellationToken cancellationToken = default) => Task.FromResult(Dependents);

    public Task<ApiResult<PatientProfileModel>> AddDependentAsync(DependentForm form, CancellationToken cancellationToken = default)
    {
        DependentForm = form;
        return Task.FromResult(DependentResult);
    }

    public Task<ApiResult<PatientProfileModel>> UpdateDependentAsync(Guid dependentId, DependentForm form, CancellationToken cancellationToken = default)
    {
        UpdatedDependent = dependentId;
        DependentForm = form;
        return Task.FromResult(DependentResult);
    }

    public Task<ApiResult> RemoveDependentAsync(Guid dependentId, CancellationToken cancellationToken = default)
    {
        RemovedDependent = dependentId;
        return Task.FromResult(RemoveResult);
    }

    public Task<ApiResult<PatientProfileModel>> AddGuardianAsync(Guid dependentId, string phone, bool legalRepresentative, CancellationToken cancellationToken = default)
    {
        Guardian = (dependentId, phone, legalRepresentative);
        return Task.FromResult(DependentResult);
    }

    public Task<ApiResult<ConsentsModel>> GetConsentsAsync(Guid? patientId, CancellationToken cancellationToken = default) => Task.FromResult(Consents);

    public Task<ApiResult<IReadOnlyList<ConsentRequirementModel>>> GetConsentRequirementsAsync(CancellationToken cancellationToken = default) => Task.FromResult(Requirements);

    public Task<ApiResult<ConsentModel>> GrantConsentAsync(string kind, string version, Guid? patientId, CancellationToken cancellationToken = default)
    {
        Granted.Add((kind, version, patientId));
        return Task.FromResult(ConsentResult);
    }

    public Task<ApiResult<ConsentModel>> RevokeConsentAsync(Guid consentId, CancellationToken cancellationToken = default)
    {
        Revoked.Add(consentId);
        return Task.FromResult(ConsentResult);
    }

    public Task<ApiResult<IReadOnlyList<CommuneModel>>> ListCommunesAsync(CancellationToken cancellationToken = default) => Task.FromResult(Communes);

    public Task<ApiResult<DeletionRequestModel>> RequestAccountDeletionAsync(CancellationToken cancellationToken = default)
    {
        DeletionCalls++;
        return Task.FromResult(Deletion);
    }
}

/// <summary>Mémoire du bandeau « suppression annulée », en mémoire.</summary>
internal sealed class InMemoryBannerStore : IDeletionBannerStore
{
    public DateTimeOffset? LastShownCancelledAt { get; private set; }

    public void MarkShown(DateTimeOffset cancelledAt) => LastShownCancelledAt = cancelledAt;
}
