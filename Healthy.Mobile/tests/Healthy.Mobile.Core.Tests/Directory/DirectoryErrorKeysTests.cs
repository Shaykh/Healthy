using System.Globalization;
using Healthy.Mobile.Core.Localization;
using Healthy.Mobile.Core.Patients;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Directory;

/// <summary>Les codes stables de l'annuaire, des favoris et du catalogue CMU ont un message traduit (fr et en), pas le message générique du statut.</summary>
public class DirectoryErrorKeysTests
{
    [Theory]
    [InlineData("directory.not_found", 404)]
    [InlineData("directory.invalid_search", 400)]
    [InlineData("patient.favorite_not_found", 404)]
    [InlineData("patient.favorite_limit_reached", 409)]
    [InlineData("patient.favorite_already_exists", 409)]
    [InlineData("compliance.coverage_catalog_missing", 404)]
    public void Given_ADirectoryCode_When_MappingTheKey_Then_ItHasItsOwnMessageInBothLanguages(string code, int status)
    {
        var problem = FakeDirectoryApi.Problem(code, status);

        ErrorKeys.For(problem).ShouldBe($"errors.{code}");
        var localizer = Localizer.CreateDefault();
        localizer.ErrorMessage(problem, new CultureInfo("fr")).ShouldNotBe(localizer.Get("errors.common.route_not_found", new CultureInfo("fr")));
        localizer.ErrorMessage(problem, new CultureInfo("en")).ShouldNotBeNullOrWhiteSpace();
    }
}
