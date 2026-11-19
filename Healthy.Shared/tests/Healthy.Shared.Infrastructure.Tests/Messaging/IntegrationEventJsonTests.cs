using Healthy.Shared.IntegrationEvents;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>Options JSON communes de la messagerie (REV-01-014).</summary>
public sealed class IntegrationEventJsonTests
{
    [Fact]
    public void Given_SharedJsonOptions_When_Read_Then_AreReadOnly()
    {
        IntegrationEventJson.Options.IsReadOnly.ShouldBeTrue();
    }
}
