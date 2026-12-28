using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Ligne de la vue <c>professional_availability_windows</c> (D5) : plage d'un praticien dans un établissement quelconque ; aucune autre colonne.</summary>
public sealed class ProfessionalAvailabilityWindowRow
{
    public Guid ProfessionalId { get; init; }
    public Guid EstablishmentId { get; init; }
    public int Weekday { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
    public DateOnly? ValidFrom { get; init; }
    public DateOnly? ValidTo { get; init; }
}

/// <summary>Ligne de la vue <c>professional_occupied_periods</c> (RG-033) : période occupée d'un praticien dans un établissement quelconque ; début et fin seulement, aucun établissement.</summary>
public sealed class ProfessionalOccupiedPeriodRow
{
    public Guid ProfessionalId { get; init; }
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
}

/// <summary>Ligne de la vue <c>support_patient_appointments</c> (D16) : ni acte, ni type, ni motif, ni montant, ni établissement.</summary>
public sealed class SupportPatientAppointmentRow
{
    public Guid PatientId { get; init; }
    public string Code { get; init; } = string.Empty;
    public DateTime Start { get; init; }
    public string ProfessionalDisplayName { get; init; } = string.Empty;
    public string SiteName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}

/// <summary>
/// Contexte « système » d'Appointment (D5), sous le rôle <c>healthy_appointment_system</c> (chaîne <c>ConnectionStrings:AppointmentSystem</c>) : lecture seule des vues
/// <c>professional_availability_windows</c> et <c>professional_occupied_periods</c> (<c>security_invoker</c>) qui traverse la RLS d'établissement, pour refuser un chevauchement de plages entre établissements
/// (RG-033) et retrouver les établissements d'un praticien (créneaux publics) ; la vue <c>support_patient_appointments</c> (D16) sert l'assistance. Aucun intercepteur de RLS. Seul ce contexte utilise cette chaîne (test d'architecture).
/// </summary>
public sealed class AppointmentSystemDbContext(DbContextOptions<AppointmentSystemDbContext> options) : DbContext(options)
{
    public DbSet<ProfessionalAvailabilityWindowRow> ProfessionalAvailabilityWindows { get; set; } = null!;

    public DbSet<ProfessionalOccupiedPeriodRow> ProfessionalOccupiedPeriods { get; set; } = null!;

    public DbSet<SupportPatientAppointmentRow> SupportPatientAppointments { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SupportPatientAppointmentRow>(e =>
        {
            e.HasNoKey();
            e.ToView("support_patient_appointments");
            e.Property(x => x.PatientId).HasColumnName("PatientId");
            e.Property(x => x.Code).HasColumnName("Code");
            e.Property(x => x.Start).HasColumnName("Start").HasColumnType("timestamp with time zone");
            e.Property(x => x.ProfessionalDisplayName).HasColumnName("ProfessionalDisplayName");
            e.Property(x => x.SiteName).HasColumnName("SiteName");
            e.Property(x => x.Status).HasColumnName("Status");
        });

        modelBuilder.Entity<ProfessionalAvailabilityWindowRow>(e =>
        {
            e.HasNoKey();
            e.ToView("professional_availability_windows");
            e.Property(x => x.ProfessionalId).HasColumnName("ProfessionalId");
            e.Property(x => x.EstablishmentId).HasColumnName("EstablishmentId");
            e.Property(x => x.Weekday).HasColumnName("Weekday");
            e.Property(x => x.StartTime).HasColumnName("StartTime").HasColumnType("time");
            e.Property(x => x.EndTime).HasColumnName("EndTime").HasColumnType("time");
            e.Property(x => x.ValidFrom).HasColumnName("ValidFrom").HasColumnType("date");
            e.Property(x => x.ValidTo).HasColumnName("ValidTo").HasColumnType("date");
        });

        modelBuilder.Entity<ProfessionalOccupiedPeriodRow>(e =>
        {
            e.HasNoKey();
            e.ToView("professional_occupied_periods");
            e.Property(x => x.ProfessionalId).HasColumnName("ProfessionalId");
            e.Property(x => x.Start).HasColumnName("Start").HasColumnType("timestamp with time zone");
            e.Property(x => x.End).HasColumnName("End").HasColumnType("timestamp with time zone");
        });
    }
}
