using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Moq;

namespace Healthy.Compliance.Application.Tests.Support;

/// <summary>Constructeurs de doubles : utilisateur et garde d'accès réglés pour un scénario de portée.</summary>
internal static class Fakes
{
    /// <summary>Utilisateur de test (sous-jeton, rôles de plateforme, rôles de l'établissement actif).</summary>
    public static Mock<ICurrentUser> User(string sub = "kc-user", string[]? platformRoles = null, string[]? establishmentRoles = null)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.IsAuthenticated).Returns(true);
        user.SetupGet(u => u.Subject).Returns(sub);
        user.SetupGet(u => u.PlatformRoles).Returns(new HashSet<string>(platformRoles ?? []));
        user.SetupGet(u => u.ActiveEstablishmentRoles).Returns(new HashSet<string>(establishmentRoles ?? []));
        return user;
    }

    /// <summary>Garde d'accès : professionnel connecté et établissement actif donnés (tout autre identifiant est hors portée).</summary>
    public static Mock<IAccessGuard> Guard(Guid? selfProfessional = null, Guid? activeEstablishment = null)
    {
        var guard = new Mock<IAccessGuard>();
        guard.Setup(g => g.IsSelfProfessional(It.IsAny<Guid>()))
            .Returns((Guid id) => selfProfessional == id ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope));
        guard.Setup(g => g.IsActiveEstablishment(It.IsAny<Guid>()))
            .Returns((Guid id) => activeEstablishment == id ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope));
        return guard;
    }
}
