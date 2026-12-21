using System.Runtime.CompilerServices;
using System.Security.Claims;
using Healthy.Patient.Api.Contracts;
using Healthy.Patient.Api.Controllers;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Commands.AddDependent;
using Healthy.Patient.Application.Commands.AddDependentGuardian;
using Healthy.Patient.Application.Commands.AddFavorite;
using Healthy.Patient.Application.Commands.RemoveDependent;
using Healthy.Patient.Application.Commands.RemoveFavorite;
using Healthy.Patient.Application.Commands.RequestAccountDeletion;
using Healthy.Patient.Application.Commands.SupportChangePatientPhone;
using Healthy.Patient.Application.Commands.UpdateDependent;
using Healthy.Patient.Application.Commands.UpdateMyPatientProfile;
using Healthy.Patient.Application.Favorites;
using Healthy.Patient.Application.Queries.GetMyPatientProfile;
using Healthy.Patient.Application.Queries.ListMyDependents;
using Healthy.Patient.Application.Queries.ListMyFavorites;
using Healthy.Patient.Application.Queries.SupportGetAccount;
using Healthy.Patient.Application.Queries.SupportSearchAccounts;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Patient.Api.Tests.Controllers;

/// <summary>Contrôleurs du compte patient (<c>patients/me</c>) et du support : chaque action délègue à son gestionnaire et traduit un échec en problem+json.</summary>
public sealed class MyPatientAccountControllerTests
{
    private static readonly Error Failure = Error.NotFound("patient.profile_not_found", "No profile.");

    private static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static MyPatientAccountController Controller(params Claim[] claims) => new()
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")), RequestServices = Mock.Of<IServiceProvider>() }
        }
    };

    private static Mock<IQueryHandler<TQuery, Result<TResult>>> Query<TQuery, TResult>(Result<TResult> result)
        where TQuery : IQuery<Result<TResult>>
    {
        var mock = new Mock<IQueryHandler<TQuery, Result<TResult>>>();
        mock.Setup(m => m.HandleAsync(It.IsAny<TQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return mock;
    }

    private static Mock<ICommandHandler<TCommand, Result<TResult>>> Command<TCommand, TResult>(Result<TResult> result)
        where TCommand : ICommand<Result<TResult>>
    {
        var mock = new Mock<ICommandHandler<TCommand, Result<TResult>>>();
        mock.Setup(m => m.HandleAsync(It.IsAny<TCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return mock;
    }

    [Fact]
    public async Task Given_Profile_When_GettingMine_Then_Ok()
    {
        var response = Blank<PatientProfileResponse>();
        var result = await Controller().GetMine(Query<GetMyPatientProfileQuery, PatientProfileResponse>(Result.Success(response)).Object, default);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(response);
    }

    [Fact]
    public async Task Given_NoProfile_When_GettingMine_Then_ProblemResult()
    {
        var result = await Controller().GetMine(Query<GetMyPatientProfileQuery, PatientProfileResponse>(Result.Failure<PatientProfileResponse>(Failure)).Object, default);

        result.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Theory]
    [InlineData("healthy-patient-mobile", "app")]
    [InlineData("healthy-patient-web", "web")]
    public async Task Given_AccountPhoneClaim_When_UpdatingMine_Then_PhoneComesFromTheTokenAndChannelFromTheClient(string azp, string channel)
    {
        UpdateMyPatientProfileCommand? sent = null;
        var handler = new Mock<ICommandHandler<UpdateMyPatientProfileCommand, Result<PatientProfileResponse>>>();
        handler.Setup(m => m.HandleAsync(It.IsAny<UpdateMyPatientProfileCommand>(), It.IsAny<CancellationToken>()))
            .Callback<UpdateMyPatientProfileCommand, CancellationToken>((c, _) => sent = c)
            .ReturnsAsync(Result.Success(Blank<PatientProfileResponse>()));
        var request = new PatientProfileRequest("Aya", "Kone", new DateOnly(1990, 1, 1), "female", "+2259999", null, null, null, null, null);

        var result = await Controller(new Claim("phone_number", "+2250700000001"), new Claim("azp", azp)).UpdateMine(handler.Object, request, default);

        result.ShouldBeOfType<OkObjectResult>();
        sent.ShouldNotBeNull();
        sent.AccountPhone.ShouldBe("+2250700000001");
        sent.Channel.ShouldBe(channel);
    }

    [Fact]
    public async Task Given_NoPhoneClaim_When_UpdatingMine_Then_UsernameIsUsedAndEmptyBodyFieldsAreDefaulted()
    {
        UpdateMyPatientProfileCommand? sent = null;
        var handler = new Mock<ICommandHandler<UpdateMyPatientProfileCommand, Result<PatientProfileResponse>>>();
        handler.Setup(m => m.HandleAsync(It.IsAny<UpdateMyPatientProfileCommand>(), It.IsAny<CancellationToken>()))
            .Callback<UpdateMyPatientProfileCommand, CancellationToken>((c, _) => sent = c)
            .ReturnsAsync(Result.Failure<PatientProfileResponse>(Failure));

        var result = await Controller(new Claim("preferred_username", "+2250700000002"))
            .UpdateMine(handler.Object, new PatientProfileRequest(null, null, null, null, null, null, null, null, null, null), default);

        result.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
        sent!.AccountPhone.ShouldBe("+2250700000002");
        sent.FirstName.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task Given_Dependents_When_Listing_Then_OkOrProblem()
    {
        var ok = await Controller().ListDependents(Query<ListMyDependentsQuery, IReadOnlyList<PatientProfileResponse>>(Result.Success<IReadOnlyList<PatientProfileResponse>>([])).Object, default);
        var ko = await Controller().ListDependents(Query<ListMyDependentsQuery, IReadOnlyList<PatientProfileResponse>>(Result.Failure<IReadOnlyList<PatientProfileResponse>>(Failure)).Object, default);

        ok.ShouldBeOfType<OkObjectResult>();
        ko.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    private static readonly DependentRequest Dependent = new("Moussa", "Kone", new DateOnly(2018, 5, 12), "male", "child", true);

    [Fact]
    public async Task Given_Dependent_When_Adding_Then_CreatedWithLocation()
    {
        var response = Blank<PatientProfileResponse>();
        var result = await Controller().AddDependent(Command<AddDependentCommand, PatientProfileResponse>(Result.Success(response)).Object, Dependent, default);

        result.ShouldBeOfType<CreatedResult>().Location.ShouldStartWith("/api/v1.0/patients/me/dependents/");
    }

    [Fact]
    public async Task Given_Refusal_When_Adding_Then_Problem()
    {
        var result = await Controller().AddDependent(Command<AddDependentCommand, PatientProfileResponse>(Result.Failure<PatientProfileResponse>(Failure)).Object, Dependent, default);

        result.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Dependent_When_Updating_Then_OkOrProblem()
    {
        var id = Guid.NewGuid();
        var ok = await Controller().UpdateDependent(Command<UpdateDependentCommand, PatientProfileResponse>(Result.Success(Blank<PatientProfileResponse>())).Object, id, Dependent, default);
        var ko = await Controller().UpdateDependent(Command<UpdateDependentCommand, PatientProfileResponse>(Result.Failure<PatientProfileResponse>(Failure)).Object, id, Dependent, default);

        ok.ShouldBeOfType<OkObjectResult>();
        ko.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Dependent_When_Removing_Then_NoContentOrProblem()
    {
        var removed = new Mock<ICommandHandler<RemoveDependentCommand, Result>>();
        removed.Setup(m => m.HandleAsync(It.IsAny<RemoveDependentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var refused = new Mock<ICommandHandler<RemoveDependentCommand, Result>>();
        refused.Setup(m => m.HandleAsync(It.IsAny<RemoveDependentCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(Failure));

        (await Controller().RemoveDependent(removed.Object, Guid.NewGuid(), default)).ShouldBeOfType<NoContentResult>();
        (await Controller().RemoveDependent(refused.Object, Guid.NewGuid(), default)).ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Guardian_When_Adding_Then_CreatedOrProblem()
    {
        var id = Guid.NewGuid();
        var request = new DependentGuardianRequest(null, true);
        var ok = await Controller().AddGuardian(Command<AddDependentGuardianCommand, PatientProfileResponse>(Result.Success(Blank<PatientProfileResponse>())).Object, id, request, default);
        var ko = await Controller().AddGuardian(Command<AddDependentGuardianCommand, PatientProfileResponse>(Result.Failure<PatientProfileResponse>(Failure)).Object, id, request, default);

        ok.ShouldBeOfType<CreatedResult>().Location.ShouldEndWith($"/dependents/{id}");
        ko.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Favorites_When_Listing_Then_OkOrProblem()
    {
        IReadOnlyList<FavoriteResponse> favorites = [];
        var ok = await Controller().ListFavorites(Query<ListMyFavoritesQuery, IReadOnlyList<FavoriteResponse>>(Result.Success(favorites)).Object, default);
        var ko = await Controller().ListFavorites(Query<ListMyFavoritesQuery, IReadOnlyList<FavoriteResponse>>(Result.Failure<IReadOnlyList<FavoriteResponse>>(Failure)).Object, default);

        ok.ShouldBeOfType<OkObjectResult>();
        ko.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Favorite_When_Adding_Then_CreatedWithLocationOrProblem()
    {
        var response = new FavoriteResponse(Guid.NewGuid(), Guid.NewGuid(), "professional", "Dr Kouassi", true);
        var request = new FavoriteRequest(response.TargetId, "professional");
        var ok = await Controller().AddFavorite(Command<AddFavoriteCommand, FavoriteResponse>(Result.Success(response)).Object, request, default);
        var ko = await Controller().AddFavorite(Command<AddFavoriteCommand, FavoriteResponse>(Result.Failure<FavoriteResponse>(Failure)).Object, request, default);

        ok.ShouldBeOfType<CreatedResult>().Location.ShouldBe($"/api/v1.0/patients/me/favorites/{response.Id}");
        ko.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Favorite_When_Removing_Then_NoContentOrProblem()
    {
        var removed = new Mock<ICommandHandler<RemoveFavoriteCommand, Result>>();
        removed.Setup(m => m.HandleAsync(It.IsAny<RemoveFavoriteCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());
        var refused = new Mock<ICommandHandler<RemoveFavoriteCommand, Result>>();
        refused.Setup(m => m.HandleAsync(It.IsAny<RemoveFavoriteCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(Result.Failure(Failure));

        (await Controller().RemoveFavorite(removed.Object, Guid.NewGuid(), default)).ShouldBeOfType<NoContentResult>();
        (await Controller().RemoveFavorite(refused.Object, Guid.NewGuid(), default)).ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_Deletion_When_Requesting_Then_AcceptedOrProblem()
    {
        var ok = await Controller().RequestDeletion(Command<RequestAccountDeletionCommand, DeletionRequestResponse>(Result.Success(Blank<DeletionRequestResponse>())).Object, default);
        var ko = await Controller().RequestDeletion(Command<RequestAccountDeletionCommand, DeletionRequestResponse>(Result.Failure<DeletionRequestResponse>(Failure)).Object, default);

        ok.ShouldBeOfType<AcceptedResult>();
        ko.ShouldBeAssignableTo<ObjectResult>()!.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Given_SupportRoutes_When_Calling_Then_EachDelegatesAndTranslatesFailures()
    {
        var controller = new SupportAccountsController();
        var id = Guid.NewGuid();

        var searchOk = await controller.Search(Query<SupportSearchAccountsQuery, PagedResult<PatientSummaryResponse>>(Result.Success(Blank<PagedResult<PatientSummaryResponse>>())).Object, null, 1, 20, default);
        var searchKo = await controller.Search(Query<SupportSearchAccountsQuery, PagedResult<PatientSummaryResponse>>(Result.Failure<PagedResult<PatientSummaryResponse>>(Failure)).Object, "+2250700000001", 1, 20, default);
        var getOk = await controller.Get(Query<SupportGetAccountQuery, SupportPatientAccountResponse>(Result.Success(Blank<SupportPatientAccountResponse>())).Object, id, default);
        var getKo = await controller.Get(Query<SupportGetAccountQuery, SupportPatientAccountResponse>(Result.Failure<SupportPatientAccountResponse>(Failure)).Object, id, default);
        var phoneOk = await controller.ChangePhone(Command<SupportChangePatientPhoneCommand, PatientProfileResponse>(Result.Success(Blank<PatientProfileResponse>())).Object, id, new PhoneChangeRequest(null, null), default);
        var phoneKo = await controller.ChangePhone(Command<SupportChangePatientPhoneCommand, PatientProfileResponse>(Result.Failure<PatientProfileResponse>(Failure)).Object, id, new PhoneChangeRequest("+2250700000001", "ok"), default);

        new[] { searchOk, getOk, phoneOk }.ShouldAllBe(r => r is OkObjectResult);
        new[] { searchKo, getKo, phoneKo }.ShouldAllBe(r => r is ObjectResult && ((ObjectResult)r).StatusCode == 404);
    }
}
