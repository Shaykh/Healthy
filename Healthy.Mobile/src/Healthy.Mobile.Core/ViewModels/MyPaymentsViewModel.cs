using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Payments;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Un paiement affiché : date (heure d'Abidjan), clés du canal et du statut.</summary>
public sealed record PaymentCardModel(PaymentModel Payment)
{
    /// <summary>Date et heure lisibles.</summary>
    public string DateLabel => AbidjanTime.ToLocal(Payment.CreatedAt).ToString("g", CultureInfo.CurrentUICulture);

    /// <summary>Clé du nom du canal.</summary>
    public string ChannelKey => $"payment.channel.{Payment.Channel}";

    /// <summary>Clé du statut.</summary>
    public string StatusKey => $"payment.status.{Payment.Status}";

    /// <summary>Vrai si le numéro masqué est connu (absent pour la carte).</summary>
    public bool HasPhone => !string.IsNullOrEmpty(Payment.PayerPhoneMasked);

    /// <summary>Vrai si une somme a été remboursée.</summary>
    public bool HasRefund => Payment.RefundedAmountXof > 0;
}

/// <summary>Mes paiements (US-063) : lus auprès du serveur à chaque ouverture, jamais mémorisés sur l'appareil.</summary>
public sealed partial class MyPaymentsViewModel : PatientScreenViewModel
{
    private readonly IPaymentApi _api;
    private readonly IAccessTokenSource _tokens;
    private int _generation;

    [ObservableProperty] private bool _isSignedOut;
    [ObservableProperty] private bool _isEmpty;

    /// <summary>Crée l'écran.</summary>
    public MyPaymentsViewModel(IPaymentApi api, IAccessTokenSource tokens)
    {
        _api = api;
        _tokens = tokens;
    }

    /// <summary>Paiements, du plus récent au plus ancien.</summary>
    public ObservableCollection<PaymentCardModel> Items { get; } = [];

    /// <summary>(Re)charge la liste.</summary>
    public async Task LoadAsync()
    {
        var generation = ++_generation;
        ClearMessages();
        Items.Clear();
        IsEmpty = false;
        IsSignedOut = _tokens.AccessToken is null;
        if (IsSignedOut)
        {
            return;
        }

        IsBusy = true;
        var result = await _api.ListMineAsync();
        if (generation != _generation)
        {
            return;
        }

        IsBusy = false;
        if (!result.IsSuccess)
        {
            if (result.Problem!.IsConnectivity())
            {
                FailWith("payment.offline");
            }
            else
            {
                Fail(result.Problem!);
            }

            return;
        }

        foreach (var payment in result.Value!.Items.OrderByDescending(p => p.CreatedAt))
        {
            Items.Add(new PaymentCardModel(payment));
        }

        IsEmpty = Items.Count == 0;
    }
}
