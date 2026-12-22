using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Api.Generated.Models;
using Healthy.Mobile.Core.Patients;
using Microsoft.Kiota.Abstractions;

namespace Healthy.Mobile.Core.Appointments;

/// <summary>Créneau libre public (<c>Slot</c>, état <c>free</c>) ; l'identifiant est recalculé par le serveur à la réservation (itération 16).</summary>
public sealed record SlotModel(Guid Id, Guid ActId, Guid SiteId, DateTimeOffset Start, DateTimeOffset End)
{
    /// <summary>Heure de début affichée (<c>HH:mm</c>, heure d'Abidjan).</summary>
    public string TimeLabel => AbidjanTime.ToLocal(Start).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Créneaux libres d'un praticien (<c>listAvailableSlots</c>, anonyme) ; jamais mis en cache, un créneau périmé serait faux (D10).</summary>
public interface IAvailabilityApi
{
    /// <summary>Liste les créneaux libres d'un acte, sur la fenêtre <paramref name="from"/> à <paramref name="to"/>.</summary>
    Task<ApiResult<IReadOnlyList<SlotModel>>> ListSlotsAsync(Guid professionalId, Guid actId, Guid? siteId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);
}

/// <summary>Adaptateur de <see cref="IAvailabilityApi"/> sur le client d'API généré (Kiota) ; les erreurs sont rendues en <see cref="ApiResult"/>.</summary>
public sealed class AvailabilityApi : IAvailabilityApi
{
    private readonly HealthyApiClient _client;

    /// <summary>Crée l'adaptateur sur le client d'API.</summary>
    public AvailabilityApi(HealthyApiClient client)
    {
        _client = client;
    }

    /// <inheritdoc />
    public async Task<ApiResult<IReadOnlyList<SlotModel>>> ListSlotsAsync(Guid professionalId, Guid actId, Guid? siteId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        try
        {
            var slots = await _client.Api.V1.Slots.GetAsync(
                configuration =>
                {
                    configuration.QueryParameters.ProfessionalId = professionalId;
                    configuration.QueryParameters.ActId = actId;
                    configuration.QueryParameters.SiteId = siteId;
                    configuration.QueryParameters.From = from;
                    configuration.QueryParameters.To = to;
                },
                cancellationToken) ?? [];
            IReadOnlyList<SlotModel> free = slots
                .Where(s => (s.State is null or Slot_state.Free) && s.Id is not null && s.Start is not null && s.End is not null)
                .Select(s => new SlotModel(s.Id!.Value, s.ActId ?? actId, s.SiteId ?? Guid.Empty, s.Start!.Value, s.End!.Value))
                .ToList();
            return ApiResult<IReadOnlyList<SlotModel>>.Success(free);
        }
        catch (Problem problem)
        {
            return ApiResult<IReadOnlyList<SlotModel>>.Failure(ApiProblem.From(problem));
        }
        catch (ApiException exception)
        {
            return ApiResult<IReadOnlyList<SlotModel>>.Failure(new ApiProblem { Status = exception.ResponseStatusCode, Code = ApiProblemReader.GenericCodeFor(exception.ResponseStatusCode) });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return ApiResult<IReadOnlyList<SlotModel>>.Failure(new ApiProblem { Status = 502, Code = ApiProblemReader.GenericCodeFor(502) });
        }
    }
}
