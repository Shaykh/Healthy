using Healthy.Compliance.Domain.Entities;
using Shouldly;

namespace Healthy.Compliance.Domain.Tests;

public sealed class AdminAuditEntryTests
{
    [Fact]
    public void Given_Event_When_CreatingEntry_Then_KeepsTheSourceEventForIdempotency()
    {
        var eventId = Guid.NewGuid();

        var entry = AdminAuditEntry.FromEvent(AdminAuditEntry.SourceStaff, eventId, "actor", ["verifier"], "verify", "professional", "p-1", null, new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc));

        entry.SourceEventId.ShouldBe(eventId);
        entry.Source.ShouldBe("staff");
        entry.ActorRoles.ShouldBe(["verifier"]);
        entry.Action.ShouldBe("verify");
    }

    [Fact]
    public void Given_DocumentRead_When_CreatingEntry_Then_NoSourceEventAndComplianceSource()
    {
        var entry = AdminAuditEntry.ForDocumentRead("actor", ["platform_admin"], "read-document", "document", "d-1", DateTime.UtcNow);

        entry.SourceEventId.ShouldBeNull();
        entry.Source.ShouldBe("compliance");
        entry.SubjectKind.ShouldBe("document");
    }
}
