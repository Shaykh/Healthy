using System.Text.RegularExpressions;
using Healthy.Shared.Testing.Contracts;
using Shouldly;
using Xunit;

namespace Healthy.Compliance.Api.Tests.Contract;

/// <summary>
/// REV-13-004 : tout code d'erreur stable <c>compliance.*</c> émis par le service (fabrique <c>Error.*</c> ou règle FluentValidation
/// <c>WithErrorCode</c>) figure dans <c>docs/api-reference/openapi.yaml</c>, dans la description d'une opération (contrat d'abord).
/// Les noms d'événements (<c>EnqueueAsync("compliance.…")</c>) ne sont pas des codes d'erreur et ne sont pas lus.
/// </summary>
public class ErrorCodeCoverageTests
{
    private static readonly Regex ErrorCode = new(@"(?:Error\.\w+|WithErrorCode)\(\s*""(compliance\.[a-z_]+)""", RegexOptions.Compiled);

    [Fact]
    public void Given_ErrorCodesEmittedByTheService_When_ComparedToTheContract_Then_EveryCodeIsDocumented()
    {
        var contract = File.ReadAllText(OpenApiContractCoverage.FindOpenApiPath());
        var emitted = EmittedCodes();

        emitted.ShouldNotBeEmpty();
        emitted.Where(code => !contract.Contains($"`{code}`", StringComparison.Ordinal)).ToList().ShouldBeEmpty();
    }

    [Fact]
    public void Given_ErrorCodeFactories_When_Scanned_Then_TheCodesOfThisIterationAreFound()
    {
        EmittedCodes().ShouldContain("compliance.unknown_consent_kind");
    }

    private static SortedSet<string> EmittedCodes()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "Healthy.Compliance", "src")))
            root = root.Parent;
        root.ShouldNotBeNull();

        var codes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root.FullName, "Healthy.Compliance", "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                continue;
            foreach (Match match in ErrorCode.Matches(File.ReadAllText(file)))
                codes.Add(match.Groups[1].Value);
        }
        return codes;
    }
}
