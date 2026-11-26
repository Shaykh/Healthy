using System.Text.Json;
using Healthy.Staff.Api.Json;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Staff.Api.Tests.Json;

/// <summary>AN-07 : <c>staffType</c> accepté en chaîne et en entier en entrée, sérialisé en entier en sortie (contrat existant).</summary>
public class StaffJsonOptionsTests
{
    private static JsonSerializerOptions Options()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddStaffJsonOptions();
        using var provider = services.BuildServiceProvider();
        var configured = provider.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        // MVC applique les valeurs par défaut web (camelCase, insensible à la casse) : on les reproduit.
        return new JsonSerializerOptions(configured) { PropertyNameCaseInsensitive = true };
    }

    [Theory]
    [InlineData("1", StaffType.NonMedical)]
    [InlineData("0", StaffType.Medical)]
    [InlineData("\"NonMedical\"", StaffType.NonMedical)]
    [InlineData("\"nonmedical\"", StaffType.NonMedical)]
    [InlineData("\"Medical\"", StaffType.Medical)]
    public void GivenIntegerOrString_WhenDeserializingRequest_ThenStaffTypeIsParsed(string json, StaffType expected)
    {
        var request = JsonSerializer.Deserialize<CreateStaffRequest>($$"""{"staffType":{{json}}}""", Options());

        request!.StaffType.ShouldBe(expected);
    }

    [Theory]
    [InlineData("\"Alien\"")]
    [InlineData("\"1\"")]
    [InlineData("\"\"")]
    [InlineData("true")]
    [InlineData("1.5")]
    public void GivenInvalidValue_WhenDeserializingRequest_ThenThrowsJsonException(string json)
    {
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize<CreateStaffRequest>($$"""{"staffType":{{json}}}""", Options()));
    }

    [Fact]
    public void GivenOutOfRangeInteger_WhenDeserializingRequest_ThenValueIsKeptForValidator()
    {
        var request = JsonSerializer.Deserialize<CreateStaffRequest>("""{"staffType":7}""", Options());

        ((int)request!.StaffType).ShouldBe(7);
    }

    [Fact]
    public void GivenStaffType_WhenSerializing_ThenOutputIsAnInteger()
    {
        var json = JsonSerializer.Serialize(new CreateStaffRequest { StaffType = StaffType.NonMedical }, Options());

        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("staffType").ValueKind.ShouldBe(JsonValueKind.Number);
        document.RootElement.GetProperty("staffType").GetInt32().ShouldBe(1);
    }
}
