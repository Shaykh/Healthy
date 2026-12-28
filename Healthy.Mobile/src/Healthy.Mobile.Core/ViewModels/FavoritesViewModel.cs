using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Favori affiché, avec les clés de ressource de son état (RG-028 : une fiche dépubliée est grisée « Indisponible »).</summary>
public sealed record FavoriteItem(FavoriteModel Favorite)
{
    /// <summary>Clé de l'indication d'indisponibilité, vide si la fiche est publiée.</summary>
    public string StatusKey => Favorite.Available ? string.Empty : "favorites.unavailable";

    /// <summary>Vrai si la fiche est publiée (le favori ouvre la fiche).</summary>
    public bool IsAvailable => Favorite.Available;

    /// <summary>Clé de ressource de la nature de la cible.</summary>
    public string KindKey => $"favorites.kind.{Favorite.TargetKind}";
}

/// <summary>Écran Mes favoris (US-027) : liste, retrait, indisponibles grisés ; hors connexion, derniers favoris en cache (lecture seule).</summary>
public sealed partial class FavoritesViewModel : PatientScreenViewModel
{
    private readonly IDirectoryApi _api;
    private readonly IDirectoryCache _cache;
    private readonly IAccessTokenSource _tokens;
    private readonly TimeProvider _clock;
    private bool _loaded;

    [ObservableProperty] private bool _isOffline;
    [ObservableProperty] private bool _isSignedOut;
    [ObservableProperty] private DateTimeOffset? _cachedAt;
    [ObservableProperty] private bool _isLoading;

    /// <summary>Crée l'écran.</summary>
    public FavoritesViewModel(IDirectoryApi api, IDirectoryCache cache, IAccessTokenSource tokens, TimeProvider? clock = null)
    {
        _api = api;
        _cache = cache;
        _tokens = tokens;
        _clock = clock ?? TimeProvider.System;
        RemoveCommand = new AsyncRelayCommand<FavoriteItem>(item => item is null ? Task.CompletedTask : RemoveAsync(item));
    }

    /// <summary>Favoris affichés.</summary>
    public ObservableCollection<FavoriteItem> Items { get; } = [];

    /// <summary>Retire un favori.</summary>
    public IAsyncRelayCommand<FavoriteItem> RemoveCommand { get; }

    /// <summary>Vrai si la liste est chargée, sans erreur, et vide.</summary>
    public bool IsEmpty => _loaded && !IsLoading && !IsSignedOut && !HasError && Items.Count == 0;

    /// <summary>Charge les favoris ; sans session, la connexion est demandée sans aucun appel.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        IsSignedOut = _tokens.AccessToken is null;
        if (IsSignedOut)
        {
            _cache.ClearFavorites();
            Items.Clear();
            Notify();
            return;
        }

        IsLoading = true;
        try
        {
            var generation = _cache.Generation;
            var result = await _api.ListFavoritesAsync(cancellationToken);
            if (result.IsSuccess)
            {
                IsOffline = false;
                CachedAt = null;
                Fill(result.Value ?? []);
                _cache.SaveFavorites(new CachedFavorites(result.Value ?? [], _clock.GetUtcNow()), generation);
            }
            else if (result.Problem!.IsConnectivity() && _cache.LoadFavorites() is { } cached)
            {
                IsOffline = true;
                CachedAt = cached.SavedAt;
                Fill(cached.Items);
            }
            else
            {
                Items.Clear();
                Fail(result.Problem!);
            }

            _loaded = true;
        }
        finally
        {
            IsLoading = false;
            Notify();
        }
    }

    /// <summary>Retire un favori (refusé hors connexion).</summary>
    public async Task RemoveAsync(FavoriteItem item)
    {
        ClearMessages();
        if (IsOffline)
        {
            FailWith("favorites.offline_readonly");
            return;
        }

        IsBusy = true;
        try
        {
            var generation = _cache.Generation;
            var result = await _api.RemoveFavoriteAsync(item.Favorite.Id);
            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return;
            }

            Items.Remove(item);
            _cache.SaveFavorites(new CachedFavorites(Items.Select(i => i.Favorite).ToList(), _clock.GetUtcNow()), generation);
            Succeed("favorites.removed");
        }
        finally
        {
            IsBusy = false;
            Notify();
        }
    }

    private void Fill(IReadOnlyList<FavoriteModel> favorites)
    {
        Items.Clear();
        foreach (var favorite in favorites)
        {
            Items.Add(new FavoriteItem(favorite));
        }
    }

    private void Notify() => OnPropertyChanged(nameof(IsEmpty));
}
