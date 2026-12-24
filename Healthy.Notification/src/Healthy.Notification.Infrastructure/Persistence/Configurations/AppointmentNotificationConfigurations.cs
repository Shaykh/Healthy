using Healthy.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Notification.Infrastructure.Persistence.Configurations;

internal sealed class ScheduledNotificationConfiguration : IEntityTypeConfiguration<ScheduledNotification>
{
    public void Configure(EntityTypeBuilder<ScheduledNotification> builder)
    {
        builder.ToTable("ScheduledNotifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Kind).HasMaxLength(30).IsRequired();
        builder.Property(n => n.Status).HasMaxLength(20).IsRequired();
        builder.Property(n => n.Code).HasMaxLength(30).IsRequired();
        builder.HasIndex(n => new { n.AppointmentId, n.Kind, n.DueAt }).IsUnique();
        builder.HasIndex(n => n.WaitlistOfferId).IsUnique();
        builder.HasIndex(n => new { n.Status, n.NextAttemptAt });
    }
}

internal sealed class AppNotificationConfiguration : IEntityTypeConfiguration<AppNotification>
{
    public void Configure(EntityTypeBuilder<AppNotification> builder)
    {
        builder.ToTable("AppNotifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Kind).HasMaxLength(30).IsRequired();
        builder.Property(n => n.Title).HasMaxLength(100).IsRequired();
        builder.Property(n => n.Body).HasMaxLength(500).IsRequired();
        builder.HasIndex(n => n.ScheduledNotificationId).IsUnique();
        builder.HasIndex(n => new { n.PatientId, n.OccurredAt });
    }
}

internal sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("NotificationPreferences");
        builder.HasKey(p => p.Id);
    }
}

internal sealed class AppointmentScheduleConfiguration : IEntityTypeConfiguration<AppointmentSchedule>
{
    public void Configure(EntityTypeBuilder<AppointmentSchedule> builder)
    {
        builder.ToTable("AppointmentSchedules");
        builder.HasKey(s => s.Id);
    }
}

internal sealed class ReminderSettingsConfiguration : IEntityTypeConfiguration<ReminderSettings>
{
    public void Configure(EntityTypeBuilder<ReminderSettings> builder)
    {
        builder.ToTable("ReminderSettings");
        builder.HasKey(s => s.Id);
        builder.HasIndex(s => new { s.EstablishmentId, s.Version }).IsUnique();
    }
}

internal sealed class DisplayNameProjectionConfiguration : IEntityTypeConfiguration<DisplayNameProjection>
{
    public void Configure(EntityTypeBuilder<DisplayNameProjection> builder)
    {
        builder.ToTable("DisplayNames");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Kind).HasMaxLength(20).IsRequired();
        builder.Property(n => n.Name).HasMaxLength(200).IsRequired();
    }
}
