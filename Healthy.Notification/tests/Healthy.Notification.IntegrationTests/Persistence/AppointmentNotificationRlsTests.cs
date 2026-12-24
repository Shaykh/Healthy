using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Healthy.Notification.IntegrationTests.Persistence;

/// <summary>
/// Tests croisés des tables de l'itération 16 sous <c>healthy_app</c> (deux patients pour <c>AppNotifications</c> et <c>NotificationPreferences</c>, deux établissements
/// pour <c>ReminderSettings</c>) et prise concurrente des envois (<c>SKIP LOCKED</c>).
/// </summary>
[Trait("Category", "Integration")]
[Collection(Infrastructure.IntegrationCollection.Name)]
public sealed class AppointmentNotificationRlsTests(PostgreSqlFixture postgres)
{
    private static NotificationDbContext Context(string connectionString) =>
        new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(connectionString).Options);

    private async Task<string> CreateAsync()
    {
        var admin = await postgres.CreateDatabaseAsync("notification_patient_rls_it");
        await PostgreSqlFixture.MigrateAsync<NotificationDbContext>(PostgreSqlFixture.ToMigratorConnectionString(admin), options => new NotificationDbContext(options));
        return admin;
    }

    private static async Task<NpgsqlConnection> OpenAsync(string admin, string setting, Guid? value)
    {
        var connection = new NpgsqlConnection(PostgreSqlFixture.ToAppConnectionString(admin));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config(@setting, @value, false)";
        command.Parameters.AddWithValue("setting", setting);
        command.Parameters.AddWithValue("value", value?.ToString() ?? string.Empty);
        await command.ExecuteNonQueryAsync();
        return connection;
    }

    private static async Task<int> ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return sql.StartsWith("SELECT", StringComparison.Ordinal)
            ? Convert.ToInt32(await command.ExecuteScalarAsync())
            : await command.ExecuteNonQueryAsync();
    }

    [Theory]
    [InlineData("AppNotifications", "app.patient_id")]
    [InlineData("NotificationPreferences", "app.patient_id")]
    [InlineData("ReminderSettings", "app.establishment_id")]
    public async Task Given_TwoOwners_When_BReadsOrWrites_Then_OnlyItsRowsAreReached(string table, string setting)
    {
        var admin = await CreateAsync();
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        await using (var context = Context(admin))
        {
            foreach (var owner in new[] { a, b })
            {
                context.AppNotifications.Add(AppNotification.Create(owner, Guid.NewGuid(), "appointment_confirmed", "T", "B", DateTime.UtcNow, Guid.NewGuid(), null));
                context.NotificationPreferences.Add(NotificationPreference.Create(owner));
                context.ReminderSettings.Add(ReminderSettings.Create(owner, 1, ["PT2H"], DateTime.UtcNow));
            }

            await context.SaveChangesAsync();
        }

        await using var asB = await OpenAsync(admin, setting, b);
        await using var nobody = await OpenAsync(admin, setting, null);

        (await ExecuteAsync(asB, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
        (await ExecuteAsync(nobody, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(0);
        (await ExecuteAsync(asB, $"DELETE FROM \"{table}\"")).ShouldBe(1);
        await using var asA = await OpenAsync(admin, setting, a);
        (await ExecuteAsync(asA, $"SELECT count(*) FROM \"{table}\"")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_DueNotifications_When_TwoWorkersClaimAtOnce_Then_NoneIsTakenTwice()
    {
        var admin = await CreateAsync();
        var now = DateTime.UtcNow;
        await using (var context = Context(admin))
        {
            for (var i = 0; i < 20; i++)
                context.ScheduledNotifications.Add(ScheduledNotification.Create(NotificationKinds.Reminder, Guid.NewGuid(), now.AddMinutes(-1), Guid.NewGuid(), Guid.NewGuid(), now.AddDays(1), Guid.NewGuid(), "C"));
            await context.SaveChangesAsync();
        }

        await using var first = Context(PostgreSqlFixture.ToAppConnectionString(admin));
        await using var second = Context(PostgreSqlFixture.ToAppConnectionString(admin));
        var claims = await Task.WhenAll(
            new ScheduledNotificationRepository(first).ClaimDueAsync(now, now.AddMinutes(2), 15, null),
            new ScheduledNotificationRepository(second).ClaimDueAsync(now, now.AddMinutes(2), 15, null));

        var ids = claims.SelectMany(c => c).Select(n => n.Id).ToList();
        ids.Count.ShouldBeGreaterThanOrEqualTo(15);
        ids.Distinct().Count().ShouldBe(ids.Count);
    }
}
