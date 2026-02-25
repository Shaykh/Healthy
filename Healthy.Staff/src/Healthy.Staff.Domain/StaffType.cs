namespace Healthy.Staff.Domain;

/// <summary>
/// Indicates whether a staff member is medical (e.g. doctor, nurse) or non-medical (e.g. receptionist, admin).
/// </summary>
public enum StaffType
{
    /// <summary>Medical staff: doctors, nurses, technicians, etc.</summary>
    Medical = 0,

    /// <summary>Non-medical staff: receptionists, administrators, maintenance, etc.</summary>
    NonMedical = 1
}
