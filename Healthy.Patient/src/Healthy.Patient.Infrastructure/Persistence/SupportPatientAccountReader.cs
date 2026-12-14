using Healthy.Patient.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Patient.Infrastructure.Persistence;

/// <summary>
/// Lit la vue <c>support_patient_accounts</c> (D9, RG-019) : seule porte du support vers les comptes patients. La vue ne contient ni couverture, ni adresse, ni proche nominatif ; son
/// propriétaire (rôle de migration) lit le nombre de proches hors RLS, et seul <c>healthy_app</c> a le droit de la lire.
/// </summary>
public sealed class SupportPatientAccountReader(PatientDbContext context) : ISupportPatientAccountReader
{
    /// <inheritdoc />
    public async Task<SupportAccountRow?> FindAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var rows = await context.Database
            .SqlQuery<ViewRow>($"""SELECT "PatientId", "FirstName", "LastName", "DateOfBirth", "PhoneNumber", "Status", CAST("DependentsCount" AS integer) AS "DependentsCount", "RegisteredAt" FROM support_patient_accounts WHERE "PatientId" = {patientId}""")
            .ToListAsync(cancellationToken);
        return rows.Select(Map).FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<SupportAccountRow> Items, int TotalCount)> SearchByPhoneAsync(string phone, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var offset = (page - 1) * pageSize;
        var rows = await context.Database
            .SqlQuery<ViewRow>($"""SELECT "PatientId", "FirstName", "LastName", "DateOfBirth", "PhoneNumber", "Status", CAST("DependentsCount" AS integer) AS "DependentsCount", "RegisteredAt" FROM support_patient_accounts WHERE "PhoneNumber" = {phone} ORDER BY "LastName", "FirstName" LIMIT {pageSize} OFFSET {offset}""")
            .ToListAsync(cancellationToken);
        var total = await context.Database
            .SqlQuery<int>($"""SELECT CAST(count(*) AS integer) AS "Value" FROM support_patient_accounts WHERE "PhoneNumber" = {phone}""")
            .SingleAsync(cancellationToken);
        return (rows.Select(Map).ToList(), total);
    }

    private static SupportAccountRow Map(ViewRow row) =>
        new(row.PatientId, row.FirstName, row.LastName, row.DateOfBirth, row.PhoneNumber, row.Status, row.DependentsCount, row.RegisteredAt);

    private sealed class ViewRow
    {
        public Guid PatientId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public DateOnly DateOfBirth { get; set; }
        public string? PhoneNumber { get; set; }
        public string Status { get; set; } = string.Empty;
        public int DependentsCount { get; set; }
        public DateTime RegisteredAt { get; set; }
    }
}
