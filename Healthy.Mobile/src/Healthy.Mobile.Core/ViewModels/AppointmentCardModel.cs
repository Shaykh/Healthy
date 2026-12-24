using System.Globalization;
using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Appointments;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Un rendez-vous affiché : la personne concernée, le jour, l'horaire (heure d'Abidjan) et la présentation du statut (couleur, icône, mot).</summary>
public sealed record AppointmentCardModel(AppointmentModel Appointment, string PersonName)
{
    /// <summary>Jour lisible dans la langue de l'application.</summary>
    public string DateLabel => AbidjanTime.ToLocal(Appointment.Start).ToString("dddd d MMMM yyyy", CultureInfo.CurrentUICulture);

    /// <summary>Horaire du rendez-vous.</summary>
    public string TimeRange => $"{AbidjanTime.ToLocal(Appointment.Start):HH:mm} - {AbidjanTime.ToLocal(Appointment.End):HH:mm}";

    /// <summary>Présentation du statut.</summary>
    public AgendaItemStyle Style => AgendaItemStyles.For(
        new AgendaItem(AgendaItemKind.Appointment, Appointment.Start, Appointment.End, Appointment.SiteId, false, Appointment.Status, null));

    /// <summary>Rendez-vous reconstitué depuis le cache local : ni acte, ni motif, ni montant.</summary>
    public static AppointmentCardModel FromCache(CachedAppointment cached) => new(
        new AppointmentModel
        {
            Id = cached.Id,
            Code = cached.Code,
            PatientId = cached.PatientId,
            Start = cached.Start,
            End = cached.End,
            Status = cached.Status,
            ProfessionalName = cached.ProfessionalName,
            SiteName = cached.SiteName,
        },
        cached.PersonName);
}
