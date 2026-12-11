using Healthy.Compliance.Domain;
using Shouldly;

namespace Healthy.Compliance.Domain.Tests;

public sealed class DocumentKindsTests
{
    [Fact]
    public void Given_EstablishmentAuthorisation_When_DerivingSubjectKind_Then_Establishment() =>
        DocumentKinds.SubjectKindOf(DocumentKinds.EstablishmentAuthorisation).ShouldBe(SubjectKinds.Establishment);

    [Theory]
    [InlineData("diploma")]
    [InlineData("order_registration")]
    [InlineData("practice_authorisation")]
    [InlineData("identity")]
    public void Given_OtherKinds_When_DerivingSubjectKind_Then_Professional(string kind) =>
        DocumentKinds.SubjectKindOf(kind).ShouldBe(SubjectKinds.Professional);

    [Theory]
    [InlineData("diploma", true)]
    [InlineData("passport", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("Diploma", false)]
    public void Given_Kind_When_CheckingIsKnown_Then_OnlyContractValuesAreKnown(string? kind, bool expected) =>
        DocumentKinds.IsKnown(kind).ShouldBe(expected);

    [Fact]
    public void Given_AllKinds_When_Counting_Then_FiveContractValues() => DocumentKinds.All.Count.ShouldBe(5);
}
