using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Directory;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Prestation affichée avec la part restant à la charge du patient (vide si inconnue).</summary>
public sealed record CoveredServiceItem(string Label, string PatientShareText);

/// <summary>Écran Couverture CMU (US-028, RG-029) : prestations, part restante, établissements conventionnés et date ; informatif (aucune convention CNAM).</summary>
public sealed partial class CoverageViewModel : PatientScreenViewModel
{
    private readonly IDirectoryApi _api;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isMissing;
    [ObservableProperty] private DateTimeOffset? _updatedAt;
    [ObservableProperty] private DateOnly? _referenceDate;
    [ObservableProperty] private string? _source;
    [ObservableProperty] private int _conventionedCount;

    /// <summary>Crée l'écran.</summary>
    public CoverageViewModel(IDirectoryApi api)
    {
        _api = api;
    }

    /// <summary>Prestations couvertes.</summary>
    public ObservableCollection<CoveredServiceItem> Services { get; } = [];

    /// <summary>Charge le catalogue ; <c>compliance.coverage_catalog_missing</c> donne le message « référentiel absent », pas une erreur.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        IsMissing = false;
        IsLoading = true;
        try
        {
            var result = await _api.GetCoverageCatalogAsync(cancellationToken);
            Services.Clear();
            if (!result.IsSuccess)
            {
                if (result.Problem!.Code == "compliance.coverage_catalog_missing")
                {
                    IsMissing = true;
                }
                else
                {
                    Fail(result.Problem);
                }

                return;
            }

            var catalog = result.Value!;
            foreach (var service in catalog.Services)
            {
                Services.Add(new CoveredServiceItem(service.Label, ShareText(service.PatientShareRate)));
            }

            ConventionedCount = catalog.ConventionedEstablishmentIds.Count;
            UpdatedAt = catalog.UpdatedAt;
            ReferenceDate = catalog.ReferenceDate;
            Source = catalog.Source;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static string ShareText(double? rate) =>
        rate is { } value ? ((int)Math.Round(value * 100)).ToString(CultureInfo.InvariantCulture) + " %" : string.Empty;
}
