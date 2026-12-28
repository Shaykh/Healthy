namespace Healthy.Appointment.Domain.Booking;

/// <summary>Diagramme des statuts (spécifications § 3, RG-041) et noms sur le fil.</summary>
public static class AppointmentStatusRules
{
    private static readonly IReadOnlyDictionary<AppointmentStatus, AppointmentStatus[]> Allowed = new Dictionary<AppointmentStatus, AppointmentStatus[]>
    {
        [AppointmentStatus.PendingPayment] = [AppointmentStatus.Confirmed, AppointmentStatus.Expired, AppointmentStatus.Cancelled],
        [AppointmentStatus.Confirmed] = [AppointmentStatus.Arrived, AppointmentStatus.Cancelled, AppointmentStatus.NoShow],
        // Paiement tardif (RG-063, D9) : le créneau encore libre est repris.
        [AppointmentStatus.Expired] = [AppointmentStatus.Confirmed],
        [AppointmentStatus.Arrived] = [AppointmentStatus.InConsultation, AppointmentStatus.Completed],
        [AppointmentStatus.InConsultation] = [AppointmentStatus.Completed]
    };

    /// <summary>Statuts d'un rendez-vous qui occupe encore le créneau et compte dans les limites du patient (RG-035).</summary>
    public static readonly IReadOnlyList<AppointmentStatus> Active =
        [AppointmentStatus.PendingPayment, AppointmentStatus.Pending, AppointmentStatus.Confirmed, AppointmentStatus.Arrived, AppointmentStatus.InConsultation];

    /// <summary>Noms des statuts actifs sur le fil, utilisés par la contrainte d'exclusion partielle <c>appointments_patient_no_overlap</c>.</summary>
    public static readonly IReadOnlyList<string> ActiveWire = Active.Select(ToWire).ToList();

    /// <summary>Indique si le diagramme permet la transition ; toute autre est refusée (RG-041).</summary>
    public static bool CanTransition(AppointmentStatus from, AppointmentStatus to) => Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    /// <summary>Le statut occupe encore le créneau.</summary>
    public static bool IsActive(AppointmentStatus status) => Active.Contains(status);

    /// <summary>Nom du statut dans le contrat (<c>snake_case</c>).</summary>
    public static string ToWire(this AppointmentStatus status) => status switch
    {
        AppointmentStatus.PendingPayment => "pending_payment",
        AppointmentStatus.Pending => "pending",
        AppointmentStatus.Confirmed => "confirmed",
        AppointmentStatus.Arrived => "arrived",
        AppointmentStatus.InConsultation => "in_consultation",
        AppointmentStatus.Completed => "completed",
        AppointmentStatus.Cancelled => "cancelled",
        AppointmentStatus.NoShow => "no_show",
        AppointmentStatus.Expired => "expired",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown appointment status.")
    };

    /// <summary>Lit le nom d'un statut du contrat.</summary>
    public static AppointmentStatus Parse(string wire)
    {
        foreach (var status in Enum.GetValues<AppointmentStatus>())
        {
            if (status.ToWire() == wire)
                return status;
        }

        throw new ArgumentException($"Unknown appointment status '{wire}'.", nameof(wire));
    }
}
