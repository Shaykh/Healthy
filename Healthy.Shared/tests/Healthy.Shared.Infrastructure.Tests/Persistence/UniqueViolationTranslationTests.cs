using Healthy.Shared.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Persistence;

public sealed class UniqueViolationTranslationTests
{
    private static PostgresException Postgres(string sqlState, string? constraintName = null) =>
        new("error", "ERROR", "ERROR", sqlState, constraintName: constraintName);

    [Fact]
    public void Given_PostgresUniqueViolation_When_Translating_Then_ReturnsExceptionWithConstraintName()
    {
        var dbUpdate = new DbUpdateException("save failed", Postgres("23505", "IX_Invoices_AppointmentId_Unique"));

        var translated = UniqueViolationTranslation.TryTranslate(dbUpdate);

        translated.ShouldNotBeNull();
        translated.ConstraintName.ShouldBe("IX_Invoices_AppointmentId_Unique");
        translated.InnerException.ShouldBeSameAs(dbUpdate);
    }

    [Theory]
    [InlineData("23503")] // foreign_key_violation
    [InlineData("40001")] // serialization_failure
    public void Given_OtherPostgresError_When_Translating_Then_ReturnsNull(string sqlState)
    {
        UniqueViolationTranslation.TryTranslate(new DbUpdateException("save failed", Postgres(sqlState))).ShouldBeNull();
    }

    [Fact]
    public void Given_NonPostgresInnerException_When_Translating_Then_ReturnsNull()
    {
        UniqueViolationTranslation.TryTranslate(new DbUpdateException("save failed", new InvalidOperationException("x"))).ShouldBeNull();
    }
}
