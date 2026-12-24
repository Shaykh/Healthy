using System.Data.Common;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Infrastructure.Persistence;
using Moq;
using Moq.Protected;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence;

/// <summary>Portée système nommée <c>app.appointment_system</c> (itération 16, D12) : ouverture, imbrication, restauration et pose du réglage à l'ouverture de la connexion.</summary>
public sealed class AppointmentSystemAccessTests
{
    [Fact]
    public void Given_NoScope_When_Reading_Then_NotActive()
    {
        var access = new AppointmentSystemAccess();

        access.IsActive.ShouldBeFalse();
        access.Reason.ShouldBeNull();
    }

    [Fact]
    public void Given_NestedScopes_When_Disposing_Then_EachRestoresItsPredecessorAndDoubleDisposeIsHarmless()
    {
        var access = new AppointmentSystemAccess();

        var outer = access.Begin(AppointmentSystemReason.WaitlistSlotRelease);
        var inner = access.Begin(AppointmentSystemReason.WaitlistOfferTask);
        access.Reason.ShouldBe(AppointmentSystemReason.WaitlistOfferTask);

        inner.Dispose();
        inner.Dispose();
        access.Reason.ShouldBe(AppointmentSystemReason.WaitlistSlotRelease);

        outer.Dispose();
        access.IsActive.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, "on")]
    [InlineData(false, "")]
    public async Task Given_AConnectionOpening_When_TheInterceptorRuns_Then_TheSettingFollowsTheScope(bool active, string expected)
    {
        var access = new AppointmentSystemAccess();
        using var scope = active ? access.Begin(AppointmentSystemReason.WaitlistSlotRelease) : null;
        var parameters = new Mock<DbParameterCollection>();
        var parameter = new Mock<DbParameter>();
        object? value = null;
        parameter.SetupSet(p => p.Value = It.IsAny<object?>()).Callback<object?>(v => value = v);
        parameter.SetupAllProperties();
        var command = new Mock<DbCommand> { CallBase = false };
        command.Protected().Setup<DbParameter>("CreateDbParameter").Returns(parameter.Object);
        command.Protected().SetupGet<DbParameterCollection>("DbParameterCollection").Returns(parameters.Object);
        command.Setup(c => c.ExecuteNonQueryAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        command.Setup(c => c.ExecuteNonQuery()).Returns(1);
        var connection = new Mock<DbConnection>();
        connection.Protected().Setup<DbCommand>("CreateDbCommand").Returns(command.Object);
        var interceptor = new AppointmentSystemRlsInterceptor(access);

        await interceptor.ConnectionOpenedAsync(connection.Object, null!);
        interceptor.ConnectionOpened(connection.Object, null!);

        parameter.Object.Value.ShouldBe(expected);
        command.Verify(c => c.ExecuteNonQueryAsync(It.IsAny<CancellationToken>()), Times.Once);
        command.Verify(c => c.ExecuteNonQuery(), Times.Once);
    }
}
