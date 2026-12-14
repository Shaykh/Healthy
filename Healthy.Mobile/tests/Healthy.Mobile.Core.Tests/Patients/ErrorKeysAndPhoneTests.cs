using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Patients;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Patients;

public class ErrorKeysAndPhoneTests
{
    [Theory]
    [InlineData("patient.underage", 400, "errors.patient.underage")]
    [InlineData("compliance.consent_requires_legal_representative", 403, "errors.compliance.consent_requires_legal_representative")]
    [InlineData("patient.unknown_future_code", 409, "errors.common.conflict")]
    [InlineData("x.y", 503, "errors.common.internal")]
    public void Given_Problem_When_ResolvingKey_Then_CodeKeyOrGenericOfStatus(string code, int status, string expected)
    {
        ErrorKeys.For(new ApiProblem { Code = code, Status = status }).ShouldBe(expected);
    }

    [Theory]
    [InlineData("+2250700000001", true)]
    [InlineData(" +2250700000001 ", true)]
    [InlineData("0700000001", false)]
    [InlineData("+22507000000", false)]
    [InlineData("+3360700000001", false)]
    [InlineData(null, false)]
    public void Given_Phone_When_Validating_Then_OnlyIvorianE164Accepted(string? phone, bool expected)
    {
        PhoneFormat.IsValid(phone).ShouldBe(expected);
    }
}
