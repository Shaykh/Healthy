namespace Healthy.Mobile.Core.Directory;

/// <summary>Marqueur de la carte des résultats ; <see cref="IsUser"/> pour la position de la patiente.</summary>
public sealed record MapMarker(Guid? Id, string? Kind, string Title, GeoPosition Position, bool IsUser = false);

/// <summary>Marqueurs d'une page de résultats (D12).</summary>
public static class MapMarkers
{
    /// <summary>Un marqueur par résultat ayant une position, plus celui de la patiente si elle est localisée.</summary>
    public static IReadOnlyList<MapMarker> From(IEnumerable<DirectoryEntryModel> entries, GeoPosition? user)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var markers = entries
            .Where(e => e.Position is not null)
            .Select(e => new MapMarker(e.Id, e.Kind, e.DisplayName, e.Position!))
            .ToList();
        if (user is not null)
        {
            markers.Add(new MapMarker(null, null, string.Empty, user, IsUser: true));
        }

        return markers;
    }
}
