using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Api.Generated.Api.V1.Agenda;
using Healthy.Mobile.Core.Api.Generated.Models;
using Healthy.Mobile.Core.Patients;
using Microsoft.Kiota.Abstractions;

namespace Healthy.Mobile.Core.Agenda;

/// <summary>Lecture de l'agenda (<c>getAgenda</c>, POL-153) ; Seneya Pro n'écrit ni plage ni blocage (D12).</summary>
public interface IAgendaApi
{
    /// <summary>Lit l'agenda de l'établissement actif (en-tête posé par la Gateway cliente) sur la fenêtre donnée, d'au plus 42 jours.</summary>
    Task<ApiResult<IReadOnlyList<AgendaItem>>> GetAgendaAsync(Guid? professionalId, DateTimeOffset from, DateTimeOffset to, Guid? siteId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Praticiens actifs de l'établissement actif (<c>getAgendaResources</c>, POL-153), avec leur nom affiché ; <paramref name="professionalId"/> restreint à un praticien
    /// (le praticien lit ainsi son propre nom).
    /// </summary>
    Task<ApiResult<IReadOnlyList<AgendaPractitionerModel>>> ListPractitionersAsync(Guid? professionalId = null, CancellationToken cancellationToken = default);
}

/// <summary>Praticien actif de l'établissement actif, tel que rendu par <c>getAgendaResources</c> (nom affiché, jamais de donnée de santé).</summary>
public sealed record AgendaPractitionerModel(Guid Id, string DisplayName);

/// <summary>Adaptateur de <see cref="IAgendaApi"/> sur le client d'API généré (Kiota).</summary>
public sealed class AgendaApi : IAgendaApi
{
    private readonly HealthyApiClient _client;

    /// <summary>Crée l'adaptateur sur le client d'API.</summary>
    public AgendaApi(HealthyApiClient client)
    {
        _client = client;
    }

    /// <inheritdoc />
    public async Task<ApiResult<IReadOnlyList<AgendaItem>>> GetAgendaAsync(Guid? professionalId, DateTimeOffset from, DateTimeOffset to, Guid? siteId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var agenda = await _client.Api.V1.Agenda.GetAsync(
                configuration =>
                {
                    configuration.QueryParameters.From = from;
                    configuration.QueryParameters.To = to;
                    configuration.QueryParameters.ProfessionalIds = professionalId is { } id ? [id] : null;
                    configuration.QueryParameters.SiteId = siteId;
                    configuration.QueryParameters.View = (to - from).TotalDays <= 1 ? GetViewQueryParameterType.Day : GetViewQueryParameterType.Week;
                },
                cancellationToken);

            var items = new List<AgendaItem>();
            foreach (var availability in agenda?.Availability ?? [])
            {
                if (availability.Start is { } start && availability.End is { } end)
                {
                    items.Add(new AgendaItem(AgendaItemKind.Availability, start, end, availability.SiteId, availability.OnlineBooking ?? false, null, null));
                }
            }

            foreach (var block in agenda?.Blocks ?? [])
            {
                if (block.From is { } start && block.To is { } end)
                {
                    items.Add(new AgendaItem(AgendaItemKind.Block, start, end, null, false, null, block.Reason));
                }
            }

            foreach (var appointment in agenda?.Appointments ?? [])
            {
                if (appointment.Start is { } start && appointment.End is { } end)
                {
                    items.Add(new AgendaItem(AgendaItemKind.Appointment, start, end, appointment.SiteId, false, StatusName(appointment.Status), appointment.ActLabel, appointment.Code));
                }
            }

            return ApiResult<IReadOnlyList<AgendaItem>>.Success(items);
        }
        catch (Problem problem)
        {
            return ApiResult<IReadOnlyList<AgendaItem>>.Failure(ApiProblem.From(problem));
        }
        catch (ApiException exception)
        {
            return ApiResult<IReadOnlyList<AgendaItem>>.Failure(new ApiProblem { Status = exception.ResponseStatusCode, Code = ApiProblemReader.GenericCodeFor(exception.ResponseStatusCode) });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return ApiResult<IReadOnlyList<AgendaItem>>.Failure(new ApiProblem { Status = 502, Code = ApiProblemReader.GenericCodeFor(502) });
        }
    }

    /// <inheritdoc />
    public async Task<ApiResult<IReadOnlyList<AgendaPractitionerModel>>> ListPractitionersAsync(Guid? professionalId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var resources = await _client.Api.V1.Agenda.Resources.GetAsync(configuration => configuration.QueryParameters.ProfessionalId = professionalId, cancellationToken);
            IReadOnlyList<AgendaPractitionerModel> practitioners = (resources?.Practitioners ?? [])
                .Where(p => p.ProfessionalId is not null)
                .Select(p => new AgendaPractitionerModel(p.ProfessionalId!.Value, p.DisplayName ?? string.Empty))
                .ToList();
            return ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Success(practitioners);
        }
        catch (Problem problem)
        {
            return ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Failure(ApiProblem.From(problem));
        }
        catch (ApiException exception)
        {
            return ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Failure(new ApiProblem { Status = exception.ResponseStatusCode, Code = ApiProblemReader.GenericCodeFor(exception.ResponseStatusCode) });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return ApiResult<IReadOnlyList<AgendaPractitionerModel>>.Failure(new ApiProblem { Status = 502, Code = ApiProblemReader.GenericCodeFor(502) });
        }
    }

    /// <summary>Statut du contrat (<c>confirmed</c>, <c>no_show</c>…), valeur de l'énumération générée.</summary>
    private static string? StatusName(Appointment_status? status) => status switch
    {
        null => null,
        Appointment_status.Pending_payment => "pending_payment",
        Appointment_status.Pending => "pending",
        Appointment_status.Confirmed => "confirmed",
        Appointment_status.Arrived => "arrived",
        Appointment_status.In_consultation => "in_consultation",
        Appointment_status.Completed => "completed",
        Appointment_status.Cancelled => "cancelled",
        Appointment_status.No_show => "no_show",
        Appointment_status.Expired => "expired",
        _ => status.ToString()!.ToLowerInvariant(),
    };
}
