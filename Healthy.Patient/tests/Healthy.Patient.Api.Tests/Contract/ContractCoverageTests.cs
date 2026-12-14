using Healthy.Shared.Testing.Contracts;
using Shouldly;
using Xunit;
using Xunit.Sdk;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace Healthy.Patient.Api.Tests.Contract;

/// <summary>
/// D9 (CT-09-010) : toute route exposée par l'API Patient figure dans <c>docs/api-reference/openapi.yaml</c> (<c>x-service: Patient</c>) ou dans
/// <c>legacy-endpoints.txt</c> (routes d'avant le contrat, liste qui ne peut que décroître). L'hôte est celui de <c>Program</c>
/// (<c>WebApplicationFactory&lt;Program&gt;</c>, sans service d'arrière-plan ni Docker) : une route ajoutée dans <c>Program.cs</c> est donc vue (REV-09-002).
/// </summary>
public class ContractCoverageTests
{
    private const string Service = "Patient";

    /// <summary>Plafond de la liste figée : ne jamais le relever (D9, REV-09-003) ; le baisser à chaque ligne retirée.</summary>
    private const int LegacyEndpointCeiling = 6;

    /// <summary>Plafond de <c>legacy-policies.txt</c> (routes au contrat servies par l'implémentation héritée, D10) : ne jamais le relever ; le baisser à chaque route migrée.</summary>
    private const int LegacyPoliciesCeiling = 3;

    [Fact]
    public void Given_ExposedRoutes_When_ComparedToContractAndLegacyList_Then_EveryRouteIsCoveredAndTheListStaysCurrent()
    {
        using var host = new ContractCoverageHost<Program>();

        host.Verify(Service, LegacyEndpointCeiling, LegacyPoliciesCeiling).ThrowIfFailed();
    }

    /// <summary>
    /// Itération 13 (Task 3) : <c>openapi.yaml</c> est lu de façon stricte, sans clé en double dans un même objet (une clé répétée, par exemple deux
    /// réponses <c>'403'</c> d'une même opération, serait silencieusement écrasée par certains lecteurs).
    /// </summary>
    [Fact]
    public void Given_OpenApiContract_When_ReadStrictly_Then_NoObjectHasADuplicateKey()
    {
        var yaml = File.ReadAllText(OpenApiContractCoverage.FindOpenApiPath());

        DuplicateKeys(yaml).ShouldBeEmpty();
    }

    [Fact]
    public void Given_YamlWithDuplicateResponseKey_When_ReadStrictly_Then_TheDuplicateIsReported()
    {
        const string yaml = "paths:\n  /a:\n    get:\n      responses:\n        '403':\n          description: a\n        '404':\n          description: b\n        '403':\n          description: c\n";

        DuplicateKeys(yaml).ShouldBe(["403 (line 9)"]);
    }

    /// <summary>Clés répétées dans un même objet YAML, sous la forme <c>clé (line N)</c> ; la clé est lue sans guillemets.</summary>
    private static List<string> DuplicateKeys(string yaml)
    {
        var duplicates = new List<string>();
        var frames = new Stack<Frame>();
        var parser = new Parser(new StringReader(yaml));

        while (parser.MoveNext())
        {
            switch (parser.Current)
            {
                case MappingStart:
                    OpenNode();
                    frames.Push(new Frame(isMapping: true));
                    break;
                case SequenceStart:
                    OpenNode();
                    frames.Push(new Frame(isMapping: false));
                    break;
                case MappingEnd or SequenceEnd:
                    frames.Pop();
                    CloseNode();
                    break;
                case Scalar scalar:
                    if (frames.Count > 0 && frames.Peek() is { IsMapping: true, ExpectKey: true } frame)
                    {
                        if (!frame.Keys.Add(scalar.Value))
                            duplicates.Add($"{scalar.Value} (line {scalar.Start.Line})");
                        frame.ExpectKey = false;
                    }
                    else
                        CloseNode();
                    break;
                case AnchorAlias:
                    CloseNode();
                    break;
            }
        }

        return duplicates;

        // Un nœud qui s'ouvre en position de clé consomme la clé ; sa valeur ne sera suivie que d'une nouvelle clé.
        void OpenNode()
        {
            if (frames.Count > 0 && frames.Peek() is { IsMapping: true, ExpectKey: true } frame)
                frame.ExpectKey = false;
        }

        // Une valeur terminée rend la main à la clé suivante de l'objet parent.
        void CloseNode()
        {
            if (frames.Count > 0 && frames.Peek() is { IsMapping: true } frame)
                frame.ExpectKey = true;
        }
    }

    private sealed class Frame(bool isMapping)
    {
        public bool IsMapping { get; } = isMapping;

        public bool ExpectKey { get; set; } = true;

        public HashSet<string> Keys { get; } = new(StringComparer.Ordinal);
    }

    [Fact]
    public void Given_RouteAddedToTheRealHostOutsideContractAndLegacyList_When_Verified_Then_CoverageFails()
    {
        using var host = new ContractCoverageHost<Program>(withProbeRoute: true);

        var result = host.Verify(Service, LegacyEndpointCeiling, LegacyPoliciesCeiling);

        result.Failures.ShouldContain(failure => failure.Contains("GET /api/__contract-probe"));
        Should.Throw<XunitException>(result.ThrowIfFailed);
    }
}
