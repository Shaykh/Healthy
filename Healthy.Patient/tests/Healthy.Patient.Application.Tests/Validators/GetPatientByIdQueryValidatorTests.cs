using Healthy.Patient.Application.Queries.GetPatientById;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Validators;

public class GetPatientByIdQueryValidatorTests
{
    private readonly GetPatientByIdQueryValidator _validator;

    public GetPatientByIdQueryValidatorTests()
    {
        _validator = new GetPatientByIdQueryValidator();
    }

    [Fact]
    public async Task GivenValidPatientId_WhenValidating_ThenNoErrors()
    {
        var query = new GetPatientByIdQuery(Guid.NewGuid());

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        var query = new GetPatientByIdQuery(Guid.Empty);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetPatientByIdQuery.PatientId));
    }
}
