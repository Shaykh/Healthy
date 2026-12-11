using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Infrastructure.Tests;

public sealed class EmailProjectionRepositoryTests
{
    private static NotificationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<NotificationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Given_Contact_When_AddedThenRead_Then_ItIsReturned()
    {
        await using var context = CreateContext();
        var repository = new EmailProjectionRepository(context);
        var contact = ProfessionalContact.Create(Guid.NewGuid(), "a@b.ci", "Awa", "Kouassi", DateTime.UtcNow);

        await repository.AddContactAsync(contact);
        await context.SaveChangesAsync();

        (await repository.GetContactAsync(contact.Id))!.Email.ShouldBe("a@b.ci");
    }

    [Fact]
    public async Task Given_Admins_When_Listing_Then_OnlyActiveAdminsOfTheEstablishmentAreReturned()
    {
        var accessor = new EstablishmentContext();
        await using var context = new NotificationDbContext(
            new DbContextOptionsBuilder<NotificationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, accessor);
        var repository = new EmailProjectionRepository(context);
        var establishmentId = Guid.NewGuid();
        using var scope = accessor.Use(establishmentId);
        var admin = Guid.NewGuid();
        await repository.AddAdminAsync(EstablishmentAdmin.Create(Guid.NewGuid(), establishmentId, admin, ["establishment_admin"], "active", DateTime.UtcNow));
        await repository.AddAdminAsync(EstablishmentAdmin.Create(Guid.NewGuid(), establishmentId, Guid.NewGuid(), ["establishment_admin"], "revoked", DateTime.UtcNow));
        await repository.AddAdminAsync(EstablishmentAdmin.Create(Guid.NewGuid(), establishmentId, Guid.NewGuid(), ["secretary"], "active", DateTime.UtcNow));
        await repository.AddAdminAsync(EstablishmentAdmin.Create(Guid.NewGuid(), establishmentId, null, ["establishment_admin"], "invited", DateTime.UtcNow));
        await context.SaveChangesAsync();

        (await repository.GetActiveAdminProfessionalIdsAsync(establishmentId)).ShouldBe([admin]);
    }

    [Fact]
    public async Task Given_Delivery_When_Recorded_Then_ExistsOnlyForTheSameEventTemplateAndRecipient()
    {
        await using var context = CreateContext();
        var repository = new EmailDeliveryRepository(context);
        var eventId = Guid.NewGuid();
        await repository.AddAsync(EmailDelivery.Create(eventId, "t", "r", DateTime.UtcNow));
        await context.SaveChangesAsync();

        (await repository.ExistsAsync(eventId, "t", "r")).ShouldBeTrue();
        (await repository.ExistsAsync(eventId, "t", "other")).ShouldBeFalse();
        (await repository.ExistsAsync(Guid.NewGuid(), "t", "r")).ShouldBeFalse();
    }
}
