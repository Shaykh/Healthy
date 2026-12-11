using Healthy.Shared.Application.Establishments;
using Healthy.Staff.Domain;
using Healthy.Staff.Infrastructure.Persistence;
using Healthy.Staff.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Shouldly;

namespace Healthy.Staff.Infrastructure.Tests.Persistence.Repositories;

/// <summary>Dépôts de la plateforme sur base en mémoire (le filtre d'établissement est exercé ; la RLS l'est par les tests d'intégration).</summary>
public sealed class PlatformRepositoryTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
    private readonly Guid _establishmentA = Guid.NewGuid();
    private readonly Mock<IEstablishmentContext> _context = new();
    private readonly string _database = Guid.NewGuid().ToString();

    private StaffDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<StaffDbContext>()
            .UseInMemoryDatabase(_database)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new StaffDbContext(options, _context.Object);
    }

    [Fact]
    public async Task Given_MembershipWritten_When_Synced_Then_TheLinkFollowsTheMembershipWithoutAnEmail()
    {
        _context.SetupGet(c => c.EstablishmentId).Returns(_establishmentA);
        var professionalId = Guid.NewGuid();
        var membership = Membership.CreateActive(_establishmentA, professionalId, "a@b.ci", ["establishment_admin"], true, Now);

        await using (var write = NewContext())
        {
            var repository = new MembershipRepository(write);
            await repository.AddAsync(membership);
            await repository.SyncLinkAsync(membership);
            await write.SaveChangesAsync();
        }

        await using var read = NewContext();
        var links = await new MembershipRepository(read).GetLinksAsync(professionalId);
        links.Single().LinkedEstablishmentId.ShouldBe(_establishmentA);
        (await new MembershipRepository(read).GetPendingPractitionerLinksAsync(professionalId)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_MembershipOfAnotherEstablishment_When_Listing_Then_TheFilterHidesIt()
    {
        var other = Guid.NewGuid();
        await using (var write = NewContext())
        {
            await new MembershipRepository(write).AddAsync(Membership.CreateActive(other, Guid.NewGuid(), "x@y.ci", ["secretary"], false, Now));
            await new MembershipRepository(write).AddAsync(Membership.CreateActive(_establishmentA, Guid.NewGuid(), "z@y.ci", ["secretary"], false, Now));
            await write.SaveChangesAsync();
        }

        _context.SetupGet(c => c.EstablishmentId).Returns(_establishmentA);
        await using var read = NewContext();
        (await new MembershipRepository(read).ListAsync()).Select(m => m.EstablishmentId).ShouldBe([_establishmentA]);
    }

    [Fact]
    public async Task Given_TwoActiveAdmins_When_Counting_Then_OnlyAdminsOfTheActiveEstablishmentCount()
    {
        _context.SetupGet(c => c.EstablishmentId).Returns(_establishmentA);
        await using (var write = NewContext())
        {
            var repository = new MembershipRepository(write);
            await repository.AddAsync(Membership.CreateActive(_establishmentA, Guid.NewGuid(), "a@b.ci", ["establishment_admin"], false, Now));
            await repository.AddAsync(Membership.CreateActive(_establishmentA, Guid.NewGuid(), "c@b.ci", ["establishment_admin", "practitioner"], false, Now));
            await repository.AddAsync(Membership.CreateActive(_establishmentA, Guid.NewGuid(), "d@b.ci", ["secretary"], false, Now));
            await write.SaveChangesAsync();
        }

        await using var read = NewContext();
        (await new MembershipRepository(read).CountActiveAdminsAsync()).ShouldBe(2);
    }

    [Fact]
    public async Task Given_ExistingDocument_When_AddedAgain_Then_ItIsRefused()
    {
        var document = ProfessionalDocument.Create(Guid.NewGuid(), Guid.NewGuid(), "diploma");
        await using var context = NewContext();
        var repository = new ProfessionalRepository(context);

        (await repository.AddDocumentIfAbsentAsync(document)).ShouldBeTrue();
        await context.SaveChangesAsync();
        (await repository.AddDocumentIfAbsentAsync(ProfessionalDocument.Create(document.Id, document.ProfessionalId, "diploma"))).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_ActsOfTwoEstablishments_When_Listing_Then_OnlyTheActiveOneIsReturned()
    {
        var other = Guid.NewGuid();
        await using (var write = NewContext())
        {
            await new ActRepository(write).AddAsync(Act.Create(other, Guid.NewGuid(), "Consultation", 30, 5000, 0, false, true).Value);
            await new ActRepository(write).AddAsync(Act.Create(_establishmentA, Guid.NewGuid(), "Suivi", 20, 3000, 0, true, true).Value);
            await write.SaveChangesAsync();
        }

        _context.SetupGet(c => c.EstablishmentId).Returns(_establishmentA);
        await using var read = NewContext();
        (await new ActRepository(read).ListAsync()).Select(a => a.Label).ShouldBe(["Suivi"]);
    }
}
