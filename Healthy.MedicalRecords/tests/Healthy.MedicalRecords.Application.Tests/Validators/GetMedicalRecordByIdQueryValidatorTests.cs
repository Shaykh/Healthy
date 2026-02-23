using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests.Validators;

public class GetMedicalRecordByIdQueryValidatorTests
{
    private readonly GetMedicalRecordByIdQueryValidator _validator = new();

    [Fact]
    public async Task GivenEmptyRecordId_WhenValidating_ThenHasError()
    {
        var query = new GetMedicalRecordByIdQuery(Guid.Empty);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetMedicalRecordByIdQuery.RecordId));
    }

    [Fact]
    public async Task GivenValidRecordId_WhenValidating_ThenNoErrors()
    {
        var query = new GetMedicalRecordByIdQuery(Guid.NewGuid());

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
