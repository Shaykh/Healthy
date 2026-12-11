using System.Reflection;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web.Idempotency;
using Healthy.Staff.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using Xunit;

namespace Healthy.Staff.Api.Tests.Controllers;

/// <summary>Contrat des contrôleurs de la plateforme (itération 12) : politique de chaque action (<c>x-policy</c>) et <c>[Idempotent]</c> sur les créations.</summary>
public sealed class PlatformControllersTests
{
    private static MethodInfo Action(Type controller, string name) => controller.GetMethod(name) ?? throw new InvalidOperationException($"{controller.Name}.{name} not found");

    private static string? PolicyOf(MethodInfo action) => action.GetCustomAttribute<AuthorizeAttribute>()?.Policy;

    [Theory]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.GetMine), Policies.ProfessionalSelf)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.UpdateMine), Policies.ProfessionalSelf)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.Submit), Policies.ProfessionalSelf)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.Verify), Policies.VerifyAccounts)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.Reject), Policies.VerifyAccounts)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.Suspend), Policies.AdministerPlatform)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.ListPending), Policies.VerifyAccounts)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.GetForVerification), Policies.VerifyAccounts)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.SupportSearch), Policies.SupportAccounts)]
    [InlineData(typeof(ProfessionalsController), nameof(ProfessionalsController.AdminSearch), Policies.AdministerPlatform)]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.List), Policies.ManageEstablishment)]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.Invite), Policies.ManageEstablishment)]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.UpdateRoles), Policies.ManageEstablishment)]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.Revoke), Policies.ManageEstablishment)]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.GetInvitation), Policies.ProfessionalSelf)]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.AcceptInvitation), Policies.ProfessionalSelf)]
    [InlineData(typeof(ActsController), nameof(ActsController.List), Policies.ManageActs)]
    [InlineData(typeof(ActsController), nameof(ActsController.Create), Policies.ManageActs)]
    [InlineData(typeof(ActsController), nameof(ActsController.Update), Policies.ManageActs)]
    public void Given_PlatformAction_When_ReadingItsAttributes_Then_ItCarriesTheContractPolicy(Type controller, string action, string expectedPolicy)
    {
        PolicyOf(Action(controller, action)).ShouldBe(expectedPolicy);
    }

    [Theory]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.Invite))]
    [InlineData(typeof(MembershipsController), nameof(MembershipsController.AcceptInvitation))]
    [InlineData(typeof(ActsController), nameof(ActsController.Create))]
    public void Given_CreationAction_When_ReadingItsAttributes_Then_ItIsIdempotent(Type controller, string action)
    {
        Action(controller, action).GetCustomAttribute<IdempotentAttribute>().ShouldNotBeNull();
    }

    [Fact]
    public void Given_ReadAndUpdateActions_When_ReadingTheirAttributes_Then_NoneIsIdempotent()
    {
        foreach (var (controller, action) in new[] { (typeof(ActsController), "List"), (typeof(ActsController), "Update"), (typeof(MembershipsController), "UpdateRoles"), (typeof(MembershipsController), "Revoke") })
            Action(controller, action).GetCustomAttribute<IdempotentAttribute>().ShouldBeNull($"{controller.Name}.{action}");
    }

    [Fact]
    public void Given_PlatformControllers_When_ReadingTheirRoutes_Then_TheyAreVersioned()
    {
        foreach (var controller in new[] { typeof(ProfessionalsController), typeof(MembershipsController), typeof(ActsController) })
            controller.GetCustomAttribute<RouteAttribute>()!.Template.ShouldStartWith("api/v{version:apiVersion}");
    }
}
