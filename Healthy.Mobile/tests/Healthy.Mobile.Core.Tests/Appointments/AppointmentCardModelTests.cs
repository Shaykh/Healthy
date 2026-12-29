using System.Globalization;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.ViewModels;
using Shouldly;
using static Healthy.Mobile.Core.Tests.Appointments.BookingData;

namespace Healthy.Mobile.Core.Tests.Appointments;

/// <summary>Carte d'un rendez-vous : jour, horaire d'Abidjan et présentation du statut, dont l'attente de paiement.</summary>
public class AppointmentCardModelTests
{
    [Fact]
    public void Given_AHeldAppointment_When_Displayed_Then_ItsDayTimeAndPaymentStatusAreGiven()
    {
        var card = new AppointmentCardModel(Appointment(status: AppointmentStatuses.PendingPayment), "Aya");

        card.TimeRange.ShouldBe("10:00 - 10:30");
        card.DateLabel.ShouldBe(card.Appointment.Start.ToString("dddd d MMMM yyyy", CultureInfo.CurrentUICulture));
        card.Style.LabelKey.ShouldBe("agenda.status.pending_payment");
    }
}
