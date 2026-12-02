using System.Globalization;
using Healthy.Appointment.Domain.Events;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Aggregates;

/// <summary>
/// Racine d'agrégat représentant un rendez-vous.
/// </summary>
public sealed class Appointment : AggregateRoot
{
    public PatientId PatientId { get; private set; }
    public StaffId StaffId { get; private set; }
    public AppointmentTime AppointmentTime { get; private set; }
    public AppointmentStatus Status { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string? Notes { get; private set; }
    public string? CancellationReason { get; private set; }

    // EF Core requires a parameterless constructor
    private Appointment()
    {
        // Initialize with default values for EF Core
        // Note: These are temporary values for EF Core materialization
        PatientId = PatientId.CreateNew();
        StaffId = StaffId.CreateNew();
        AppointmentTime = AppointmentTime.FromDatabase(DateTime.UtcNow, DateTime.UtcNow.AddHours(1));
        Status = AppointmentStatus.Scheduled;
    }

    private Appointment(
        Guid id,
        PatientId patientId,
        StaffId staffId,
        AppointmentTime appointmentTime,
        string code,
        string? notes = null)
    {
        Id = id;
        PatientId = patientId;
        StaffId = staffId;
        AppointmentTime = appointmentTime;
        Status = AppointmentStatus.Scheduled;
        Code = code;
        Notes = notes;
    }

    /// <summary>
    /// Génère un code de rendez-vous selon le motif <c>{YY}{StaffCode}{NumberInYear}</c> : année sur deux chiffres, code du membre du personnel,
    /// numéro d'ordre dans l'année complété par des zéros sur quatre chiffres.
    /// </summary>
    /// <param name="staffCode">Code du membre du personnel.</param>
    /// <param name="numberInYear">Numéro d'ordre du rendez-vous de ce membre du personnel dans l'année.</param>
    /// <param name="dateReference">Date de référence qui détermine l'année (en général le début du rendez-vous).</param>
    public static string GenerateCode(string staffCode, int numberInYear, DateTime dateReference)
    {
        var yearPart = dateReference.ToString("yy", CultureInfo.InvariantCulture);
        var numberPart = numberInYear.ToString("D4"); // 4-digit number with leading zeros

        return $"{yearPart}{staffCode}{numberPart}";
    }

    /// <summary>
    /// Crée un rendez-vous.
    /// </summary>
    /// <param name="patientId">Identifiant du patient.</param>
    /// <param name="staffId">Identifiant du membre du personnel.</param>
    /// <param name="appointmentTime">Date et heure du rendez-vous.</param>
    /// <param name="code">Code du rendez-vous. Peut rester vide si le code est généré ensuite par le repository.</param>
    /// <param name="conflictChecker">Fonction facultative de détection de conflit : elle reçoit le membre du personnel et l'horaire, et renvoie <c>true</c> en cas de chevauchement ; absente, aucune vérification n'est faite.</param>
    /// <param name="notes">Notes facultatives.</param>
    public static async Task<Result<Appointment>> CreateAsync(
        PatientId patientId,
        StaffId staffId,
        AppointmentTime appointmentTime,
        string code = "",
        Func<StaffId, AppointmentTime, Task<Result<bool>>>? conflictChecker = null,
        string? notes = null)
    {
        // Check for conflicts if conflict checker is provided
        if (conflictChecker != null)
        {
            var conflictResult = await conflictChecker(staffId, appointmentTime);
            if (conflictResult.IsFailure)
                return Result.Failure<Appointment>(conflictResult.Error);

            if (conflictResult.Value)
                return Result.Failure<Appointment>(Error.Conflict($"Appointment time conflicts with existing appointment for staff member {staffId}."));
        }

        var appointment = new Appointment(
            Guid.NewGuid(),
            patientId,
            staffId,
            appointmentTime,
            code,
            notes);

        appointment.RaiseDomainEvent(new AppointmentCreatedEvent(
            appointment.Id,
            patientId,
            staffId,
            appointmentTime));

        return Result.Success(appointment);
    }

    /// <summary>
    /// Confirme le rendez-vous.
    /// </summary>
    public Result Confirm()
    {
        if (!Status.CanTransitionTo(AppointmentStatus.Confirmed))
            return Result.Failure(Error.InvalidOperation($"Cannot confirm appointment with status {Status}."));

        Status = AppointmentStatus.Confirmed;
        RaiseDomainEvent(new AppointmentConfirmedEvent(Id, PatientId.Value));
        return Result.Success();
    }

    /// <summary>
    /// Annule le rendez-vous.
    /// </summary>
    public Result Cancel(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure(Error.Validation("Cancellation reason is required."));

        if (!Status.CanTransitionTo(AppointmentStatus.Cancelled))
            return Result.Failure(Error.InvalidOperation($"Cannot cancel appointment with status {Status}."));

        Status = AppointmentStatus.Cancelled;
        CancellationReason = reason;

        RaiseDomainEvent(new AppointmentCancelledEvent(Id, PatientId.Value, reason));
        return Result.Success();
    }

    /// <summary>
    /// Reporte le rendez-vous à un nouvel horaire.
    /// </summary>
    public Result Reschedule(AppointmentTime newAppointmentTime)
    {
        if (Status == AppointmentStatus.Cancelled)
            return Result.Failure(Error.InvalidOperation("Cannot reschedule a cancelled appointment."));

        if (Status == AppointmentStatus.Completed)
            return Result.Failure(Error.InvalidOperation("Cannot reschedule a completed appointment."));

        var oldAppointmentTime = AppointmentTime;
        AppointmentTime = newAppointmentTime;

        RaiseDomainEvent(new AppointmentRescheduledEvent(Id, PatientId.Value, oldAppointmentTime, newAppointmentTime));
        return Result.Success();
    }

    /// <summary>
    /// Marque le rendez-vous comme terminé.
    /// </summary>
    public Result Complete()
    {
        if (!Status.CanTransitionTo(AppointmentStatus.Completed))
            return Result.Failure(Error.InvalidOperation($"Cannot complete appointment with status {Status}."));

        Status = AppointmentStatus.Completed;
        RaiseDomainEvent(new AppointmentCompletedEvent(Id, PatientId.Value));
        return Result.Success();
    }

    /// <summary>
    /// Marque le rendez-vous comme absence du patient (no-show).
    /// </summary>
    public Result MarkAsNoShow()
    {
        if (!Status.CanTransitionTo(AppointmentStatus.NoShow))
            return Result.Failure(Error.InvalidOperation($"Cannot mark appointment with status {Status} as no-show."));

        Status = AppointmentStatus.NoShow;
        RaiseDomainEvent(new AppointmentNoShowEvent(Id, PatientId.Value));
        return Result.Success();
    }

    /// <summary>
    /// Met à jour les notes du rendez-vous.
    /// </summary>
    public void UpdateNotes(string? notes)
    {
        Notes = notes;
    }

    /// <summary>
    /// Définit le code du rendez-vous.
    /// Cette méthode est destinée à la couche Infrastructure, lors de la génération du code.
    /// </summary>
    /// <param name="code">Code à définir.</param>
    public Result SetCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result.Failure(Error.Validation("Code cannot be null or empty."));

        Code = code;
        return Result.Success();
    }

    /// <summary>
    /// Indique si ce rendez-vous chevauche l'horaire d'un autre rendez-vous.
    /// </summary>
    public bool OverlapsWith(AppointmentTime otherTime)
    {
        return AppointmentTime.OverlapsWith(otherTime);
    }
}
