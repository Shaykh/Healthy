using Healthy.Shared.Application.Identity;

namespace Healthy.Payment.Application;

/// <summary>Rôles de l'établissement qui lisent et remboursent les paiements (POL-161, POL-162).</summary>
public static class PaymentRoles
{
    public const string Billing = "establishment_billing";

    public const string Admin = "establishment_admin";

    public static bool CanManage(ICurrentUser user) =>
        user.ActiveEstablishmentRoles.Contains(Billing) || user.ActiveEstablishmentRoles.Contains(Admin);
}
