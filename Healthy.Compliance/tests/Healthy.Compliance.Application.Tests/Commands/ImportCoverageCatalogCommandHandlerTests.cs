using Healthy.Compliance.Application.Commands.ImportCoverageCatalog;
using Healthy.Compliance.Application.Tests.Support;
using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Events;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Events;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Compliance.Application.Tests.Commands;

public sealed class ImportCoverageCatalogCommandHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);

    private readonly Mock<ICoverageCatalogRepository> _repository = new();
    private readonly Mock<IAdminAuditRepository> _audit = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcher = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly List<string> _order = [];
    private readonly List<IDomainEvent> _dispatched = [];

    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private ImportCoverageCatalogCommandHandler Handler() =>
        new(Fakes.User("kc-admin", ["platform_admin"]).Object, _repository.Object, _audit.Object, new FixedTime(Now), _dispatcher.Object, _unitOfWork.Object,
            NullLogger<ImportCoverageCatalogCommandHandler>.Instance);

    private static ImportCoverageCatalogCommand Valid() =>
        new("recette, fictif", new DateOnly(2026, 12, 1), [new CoveredServiceInput("CONSULT-GEN", "Consultation", 0.1m)], [Guid.NewGuid()]);

    [Fact]
    public async Task Given_ValidCatalog_When_Importing_Then_VersionAuditAndEventAreWrittenInOneSave()
    {
        _repository.Setup(r => r.AddAsync(It.IsAny<CoverageCatalogVersion>(), It.IsAny<CancellationToken>())).Callback(() => _order.Add("add")).Returns(Task.CompletedTask);
        _audit.Setup(a => a.Stage(It.IsAny<AdminAuditEntry>())).Callback(() => _order.Add("audit"));
        _dispatcher.Setup(d => d.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>())).Callback((IEnumerable<IDomainEvent> events, CancellationToken _) => { _order.Add("dispatch"); _dispatched.AddRange(events); }).Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Callback(() => _order.Add("save")).Returns(Task.CompletedTask);

        var result = await Handler().HandleAsync(Valid(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Source.ShouldBe("recette, fictif");
        result.Value.UpdatedAt.ShouldBe(Now);
        result.Value.CoveredServices.Count.ShouldBe(1);
        _order.ShouldBe(["add", "audit", "dispatch", "save"]);
        _audit.Verify(a => a.Stage(It.Is<AdminAuditEntry>(e =>
            e.Action == "import-coverage-catalog" && e.SubjectKind == "coverage-catalog" && e.ActorId == "kc-admin"
            && e.ActorRoles.Contains("platform_admin"))), Times.Once);
        _dispatched.OfType<CoverageCatalogImportedEvent>().Count().ShouldBe(1);
    }

    [Fact]
    public async Task Given_InvalidCatalog_When_Importing_Then_NothingIsWritten()
    {
        var result = await Handler().HandleAsync(Valid() with { Source = " " }, CancellationToken.None);

        result.Error.Code.ShouldBe("compliance.invalid_coverage_catalog");
        _repository.Verify(r => r.AddAsync(It.IsAny<CoverageCatalogVersion>(), It.IsAny<CancellationToken>()), Times.Never);
        _audit.Verify(a => a.Stage(It.IsAny<AdminAuditEntry>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_ServiceWithoutPatientShare_When_Importing_Then_400InvalidCoverageCatalogAndNothingIsWritten()
    {
        var command = Valid() with { CoveredServices = [new CoveredServiceInput("CONSULT-GEN", "Consultation", null)] };

        var result = await Handler().HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("compliance.invalid_coverage_catalog");
        result.Error.Message.ShouldContain("patient share");
        _repository.Verify(r => r.AddAsync(It.IsAny<CoverageCatalogVersion>(), It.IsAny<CancellationToken>()), Times.Never);
        _audit.Verify(a => a.Stage(It.IsAny<AdminAuditEntry>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_SaveFails_When_Importing_Then_ExceptionPropagatesSoNothingIsCommitted()
    {
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db down"));

        await Should.ThrowAsync<InvalidOperationException>(() => Handler().HandleAsync(Valid(), CancellationToken.None));
    }
}
