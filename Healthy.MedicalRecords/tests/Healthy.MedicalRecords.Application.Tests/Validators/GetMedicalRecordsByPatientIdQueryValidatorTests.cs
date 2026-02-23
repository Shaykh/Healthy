using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests.Validators;

public class GetMedicalRecordsByPatientIdQueryValidatorTests
{
    private readonly GetMedicalRecordsByPatientIdQueryValidator _validator = new();

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        var query = new GetMedicalRecordsByPatientIdQuery(Guid.Empty, null, 1, 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetMedicalRecordsByPatientIdQuery.PatientId));
    }

    [Fact]
    public async Task GivenPageLessThanOne_WhenValidating_ThenHasError()
    {
        var query = new GetMedicalRecordsByPatientIdQuery(Guid.NewGuid(), null, 0, 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetMedicalRecordsByPatientIdQuery.Page));
    }

    [Fact]
    public async Task GivenPageSizeOutOfRange_WhenValidating_ThenHasError()
    {
        var query = new GetMedicalRecordsByPatientIdQuery(Guid.NewGuid(), null, 1, 101);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetMedicalRecordsByPatientIdQuery.PageSize));
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        var query = new GetMedicalRecordsByPatientIdQuery(Guid.NewGuid(), null, 1, 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
