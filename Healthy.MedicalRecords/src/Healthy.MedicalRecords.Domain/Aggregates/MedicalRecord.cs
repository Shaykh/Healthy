using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.MedicalRecords.Domain.Aggregates;

/// <summary>
/// Racine d'agrégat représentant le dossier médical d'un patient (diagnostic, traitement, note, etc.).
/// </summary>
public sealed class MedicalRecord : AggregateRoot
{
    public Guid PatientId { get; private set; }
    public string RecordType { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public DateTime RecordDate { get; private set; }

    private MedicalRecord()
    {
    }

    private MedicalRecord(Guid id, Guid patientId, string recordType, string title, string content, DateTime recordDate)
    {
        Id = id;
        PatientId = patientId;
        RecordType = recordType;
        Title = title;
        Content = content;
        RecordDate = recordDate;
    }

    /// <summary>
    /// Crée un dossier médical.
    /// </summary>
    public static Result<MedicalRecord> Create(Guid patientId, string recordType, string title, string content, DateTime recordDate)
    {
        if (patientId == Guid.Empty)
            return Result.Failure<MedicalRecord>(Error.Validation("Patient ID is required."));

        if (string.IsNullOrWhiteSpace(recordType))
            return Result.Failure<MedicalRecord>(Error.Validation("Record type is required."));

        if (string.IsNullOrWhiteSpace(title))
            return Result.Failure<MedicalRecord>(Error.Validation("Title is required."));

        if (recordDate.Date > DateTime.UtcNow.Date)
            return Result.Failure<MedicalRecord>(Error.Validation("Record date cannot be in the future."));

        var record = new MedicalRecord(
            Guid.NewGuid(),
            patientId,
            recordType.Trim(),
            title.Trim(),
            content?.Trim() ?? string.Empty,
            recordDate.Date);

        record.RaiseDomainEvent(new MedicalRecordCreatedEvent(
            record.Id,
            record.PatientId,
            record.RecordType,
            record.Title,
            record.RecordDate));

        return Result.Success(record);
    }

    /// <summary>
    /// Met à jour le dossier médical.
    /// </summary>
    public Result Update(string title, string content, DateTime recordDate)
    {
        if (string.IsNullOrWhiteSpace(title))
            return Result.Failure(Error.Validation("Title is required."));

        if (recordDate.Date > DateTime.UtcNow.Date)
            return Result.Failure(Error.Validation("Record date cannot be in the future."));

        Title = title.Trim();
        Content = content?.Trim() ?? string.Empty;
        RecordDate = recordDate.Date;

        RaiseDomainEvent(new MedicalRecordUpdatedEvent(Id, PatientId, RecordType, Title, RecordDate));

        return Result.Success();
    }
}
