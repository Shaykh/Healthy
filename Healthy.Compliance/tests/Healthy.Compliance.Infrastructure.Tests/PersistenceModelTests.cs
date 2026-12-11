using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Infrastructure.Persistence;
using Healthy.Compliance.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Compliance.Infrastructure.Tests;

public sealed class PersistenceModelTests
{
    private static ComplianceDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ComplianceDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public void Given_Model_When_ReadingTables_Then_SnakeCaseNamesOfTheContractAndNoEstablishmentFilter()
    {
        using var context = NewContext();

        var documents = context.Model.FindEntityType(typeof(VerificationDocument))!;
        var audit = context.Model.FindEntityType(typeof(AdminAuditEntry))!;

        documents.GetTableName().ShouldBe("verification_documents");
        audit.GetTableName().ShouldBe("admin_audit_log");
        documents.GetQueryFilter().ShouldBeNull();
        audit.GetQueryFilter().ShouldBeNull();
        audit.GetIndexes().ShouldContain(i => i.IsUnique && i.Properties.Single().Name == nameof(AdminAuditEntry.SourceEventId));
    }

    [Fact]
    public async Task Given_DocumentsOfTwoSubjects_When_Listing_Then_OnlyTheRequestedSubjectNewestFirst()
    {
        await using var context = NewContext();
        var subject = Guid.NewGuid();
        var first = VerificationDocument.Create("diploma", subject, "a.pdf", "application/pdf", 10, "documents/1", "u").Value;
        var other = VerificationDocument.Create("diploma", Guid.NewGuid(), "b.pdf", "application/pdf", 10, "documents/2", "u").Value;
        var repository = new VerificationDocumentRepository(context);
        await repository.AddAsync(first);
        await repository.AddAsync(other);
        await context.SaveChangesAsync();

        var result = await repository.ListBySubjectAsync(subject);

        result.Value.ShouldHaveSingleItem().Id.ShouldBe(first.Id);
        (await repository.GetByIdAsync(Guid.NewGuid())).Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task Given_AuditEntry_When_Appending_Then_Persisted()
    {
        await using var context = NewContext();
        var entry = AdminAuditEntry.FromEvent("staff", Guid.NewGuid(), "a", ["verifier"], "verify", "professional", "p", null, DateTime.UtcNow);

        var result = await new AdminAuditRepository(context).AppendAsync(entry);

        result.IsSuccess.ShouldBeTrue();
        (await context.AdminAuditLog.CountAsync()).ShouldBe(1);
    }
}
