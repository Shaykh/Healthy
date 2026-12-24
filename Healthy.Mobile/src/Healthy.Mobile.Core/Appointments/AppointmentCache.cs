using System.Text.Json;
using Healthy.Mobile.Core.Authentication;

namespace Healthy.Mobile.Core.Appointments;

/// <summary>
/// Prochain rendez-vous gardé sur l'appareil (US-034 c2) : horaire, praticien, lieu, statut, code et prénom de la personne. <b>Ni acte, ni motif
/// d'annulation, ni montant</b> (REV-15-007).
/// </summary>
public sealed record CachedAppointment(
    Guid Id,
    string Code,
    string ProfessionalName,
    string SiteName,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Status,
    Guid? PatientId,
    string PersonName);

/// <summary>Prochains rendez-vous mémorisés et date de leur lecture, propres à un compte (<paramref name="Owner"/> : sujet du jeton).</summary>
public sealed record CachedAppointments(string? Owner, DateTimeOffset SavedAt, IReadOnlyList<CachedAppointment> Items);

/// <summary>
/// Valeur gardée chiffrée par l'appareil (Keystore Android, Keychain iOS), réservée aux rendez-vous : jamais le stockage en clair.
/// </summary>
public interface ISecureValueStore
{
    /// <summary>Valeur enregistrée, ou <see langword="null"/> ; lève si elle est illisible (clé perdue, réinstallation).</summary>
    Task<string?> GetAsync();

    /// <summary>Remplace la valeur.</summary>
    Task SetAsync(string value);

    /// <summary>Efface la valeur, immédiatement.</summary>
    void Remove();
}

/// <summary>Cache des prochains rendez-vous du compte connecté.</summary>
public interface IAppointmentCache
{
    /// <summary>Rendez-vous mémorisés, ou <see langword="null"/> (rien, illisible, ou mémorisés pour un autre compte que <paramref name="owner"/>).</summary>
    Task<CachedAppointments?> LoadAsync(string? owner);

    /// <summary>Remplace les rendez-vous mémorisés.</summary>
    Task SaveAsync(CachedAppointments appointments);

    /// <summary>Modifie les rendez-vous mémorisés d'un compte ; <paramref name="change"/> rend <see langword="null"/> pour ne rien écrire.</summary>
    Task UpdateAsync(string owner, Func<CachedAppointments?, CachedAppointments?> change);

    /// <summary>Efface le cache (déconnexion, suppression de compte, nouvelle connexion).</summary>
    void Clear();
}

/// <summary>Report dans le cache de ce que le serveur vient de confirmer (réservation, déplacement, annulation) depuis l'application.</summary>
public static class AppointmentCacheUpdates
{
    /// <summary>Compte du jeton d'accès (claim <c>sub</c>), ou <see langword="null"/> s'il est inconnu.</summary>
    public static string? CacheOwner(this IAccessTokenSource tokens) => JwtClaims.Claim(tokens.AccessToken, "sub")?.GetString();

    /// <summary>
    /// Remplace l'entrée d'un rendez-vous par la réponse du serveur ; un rendez-vous qui n'est plus confirmé ni à venir est retiré. La date de la
    /// dernière lecture est conservée : les autres entrées n'ont pas été relues.
    /// </summary>
    /// <param name="cache">Cache du compte.</param>
    /// <param name="owner">Compte relevé <b>avant</b> la demande ; rien n'est écrit si la session a changé depuis.</param>
    /// <param name="tokens">Session courante.</param>
    /// <param name="appointmentId">Rendez-vous concerné par la demande.</param>
    /// <param name="appointment">Réponse du serveur.</param>
    /// <param name="personName">Prénom de la personne, si l'entrée n'existait pas encore.</param>
    /// <param name="now">Instant courant.</param>
    public static Task ApplyAsync(this IAppointmentCache cache, string? owner, IAccessTokenSource tokens, Guid appointmentId, AppointmentModel appointment, string personName, DateTimeOffset now)
    {
        if (owner is null || owner != tokens.CacheOwner())
        {
            return Task.CompletedTask;
        }

        return cache.UpdateAsync(owner, cached =>
        {
            var previous = cached?.Items.FirstOrDefault(i => i.Id == appointmentId);
            var items = (cached?.Items ?? []).Where(i => i.Id != appointmentId && i.Id != appointment.Id).ToList();
            if (appointment.Status == AppointmentStatuses.Confirmed && appointment.End > now)
            {
                items.Add(new CachedAppointment(appointment.Id, appointment.Code, appointment.ProfessionalName, appointment.SiteName,
                    appointment.Start, appointment.End, appointment.Status, appointment.PatientId, previous?.PersonName ?? personName));
            }
            else if (cached is null)
            {
                return null;
            }

            return new CachedAppointments(owner, cached?.SavedAt ?? now, items.OrderBy(i => i.Start).ToList());
        });
    }
}

/// <summary>
/// Cache des rendez-vous en JSON dans un <see cref="ISecureValueStore"/>. Les écritures passent une à une ; l'effacement est immédiat et l'emporte
/// sur toute écriture demandée avant lui. Une valeur illisible est effacée et traitée comme absente ; une écriture en échec ne laisse pas l'ancienne
/// copie, qui pourrait porter un horaire périmé.
/// </summary>
public sealed class StoredAppointmentCache : IAppointmentCache
{
    private readonly ISecureValueStore _store;
    private readonly SemaphoreSlim _writes = new(1, 1);
    private int _generation;

    /// <summary>Crée le cache sur le stockage chiffré.</summary>
    public StoredAppointmentCache(ISecureValueStore store) => _store = store;

    private int Generation => Volatile.Read(ref _generation);

    /// <inheritdoc />
    public async Task<CachedAppointments?> LoadAsync(string? owner)
    {
        var generation = Generation;
        CachedAppointments? cached;
        try
        {
            var json = await _store.GetAsync();
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            cached = JsonSerializer.Deserialize<CachedAppointments>(json);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Clé de l'appareil perdue, réinstallation, contenu altéré : la copie est perdue, la prochaine lecture du serveur la refait.
            cached = null;
        }

        if (cached?.Items is null)
        {
            _store.Remove();
            return null;
        }

        return generation != Generation || (owner is not null && cached.Owner != owner) ? null : cached;
    }

    /// <inheritdoc />
    public async Task SaveAsync(CachedAppointments appointments)
    {
        var generation = Generation;
        await _writes.WaitAsync();
        try
        {
            await WriteAsync(appointments, generation);
        }
        finally
        {
            _writes.Release();
        }
    }

    /// <inheritdoc />
    public async Task UpdateAsync(string owner, Func<CachedAppointments?, CachedAppointments?> change)
    {
        var generation = Generation;
        await _writes.WaitAsync();
        try
        {
            if (generation == Generation && change(await LoadAsync(owner)) is { } updated)
            {
                await WriteAsync(updated, generation);
            }
        }
        finally
        {
            _writes.Release();
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        Interlocked.Increment(ref _generation);
        _store.Remove();
    }

    private async Task WriteAsync(CachedAppointments appointments, int generation)
    {
        if (generation != Generation)
        {
            return;
        }

        try
        {
            await _store.SetAsync(JsonSerializer.Serialize(appointments));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _store.Remove();
        }

        // Session effacée pendant l'écriture : ce qui vient d'être écrit est retiré.
        if (generation != Generation)
        {
            _store.Remove();
        }
    }
}

/// <summary>Effacement des données locales des rendez-vous avec la session : déconnexion, expiration, suppression du compte ou nouvelle connexion.</summary>
public static class AppointmentSessionCleanup
{
    /// <summary>Branche l'effacement du cache (et, le cas échéant, du fichier de calendrier) sur la session.</summary>
    public static void Attach(SessionService session, Func<IAppointmentCache> cache, Action? alsoClear = null)
    {
        void Clear(object? sender, EventArgs e)
        {
            cache().Clear();
            alsoClear?.Invoke();
        }

        session.SessionCleared += Clear;
        session.SessionStarted += Clear;
    }
}
