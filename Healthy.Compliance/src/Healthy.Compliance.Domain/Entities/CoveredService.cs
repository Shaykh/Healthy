namespace Healthy.Compliance.Domain.Entities;

/// <summary>Prestation couverte par la CMU, avec la part qui reste à la charge du patient (de 0 à 1).</summary>
/// <param name="Code">Code de la prestation, unique dans une version.</param>
/// <param name="Label">Libellé affiché au patient.</param>
/// <param name="PatientShareRate">Part restant à la charge du patient, de 0 à 1.</param>
public sealed record CoveredService(string Code, string Label, decimal PatientShareRate);
