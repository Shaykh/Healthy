namespace Healthy.Staff.Domain;

/// <summary>
/// Indique si un membre du personnel est médical (par exemple médecin, infirmier) ou non médical (par exemple réceptionniste, administratif).
/// </summary>
public enum StaffType
{
    /// <summary>Personnel médical : médecins, infirmiers, techniciens, etc.</summary>
    Medical = 0,

    /// <summary>Personnel non médical : réceptionnistes, administratifs, maintenance, etc.</summary>
    NonMedical = 1
}
