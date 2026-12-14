using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.Sms;

public sealed class SmsDispatcherTests
{
    private const string Phone = "+2250700000089";
    private static readonly Guid EventId = Guid.NewGuid();
    private static readonly Guid PatientId = Guid.NewGuid();

    private readonly Mock<ISmsSender> _sender = new();
    private readonly Mock<IPatientContactRepository> _repository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly List<string> _logs = [];

    private SmsDispatcher CreateDispatcher()
    {
        var logger = new Mock<ILogger<SmsDispatcher>>();
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        logger.Setup(l => l.Log(
                It.IsAny<LogLevel>(), It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
            .Callback(new InvocationAction(i => _logs.Add(i.Arguments[2].ToString() ?? string.Empty)));
        return new SmsDispatcher(_sender.Object, _repository.Object, _unitOfWork.Object, logger.Object);
    }

    [Fact]
    public async Task Given_NewSms_When_Sending_Then_SendsOnceAndLogsWithMaskedPhoneAndNoContent()
    {
        SmsLog? recorded = null;
        _repository.Setup(r => r.AddSmsAsync(It.IsAny<SmsLog>(), It.IsAny<CancellationToken>()))
            .Callback<SmsLog, CancellationToken>((l, _) => recorded = l).Returns(Task.CompletedTask);

        var sent = await CreateDispatcher().SendOnceAsync(EventId, SmsTemplateCodes.AccountDeleted, "p-1", PatientId, Phone, "Texte du SMS");

        sent.ShouldBeTrue();
        _sender.Verify(s => s.SendAsync(It.Is<SmsMessage>(m => m.To == Phone && m.Text == "Texte du SMS"), It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        recorded.ShouldNotBeNull();
        recorded.MaskedPhone.ShouldBe("+***89");
        recorded.Status.ShouldBe(SmsLog.StatusSent);
        recorded.Template.ShouldBe(SmsTemplateCodes.AccountDeleted);
        recorded.PatientId.ShouldBe(PatientId);
        typeof(SmsLog).GetProperties().Select(p => p.Name).ShouldNotContain("Text");
    }

    [Fact]
    public async Task Given_SmsAlreadySent_When_Replayed_Then_NothingIsSent()
    {
        _repository.Setup(r => r.SmsExistsAsync(EventId, SmsTemplateCodes.AccountDeleted, "p-1", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var sent = await CreateDispatcher().SendOnceAsync(EventId, SmsTemplateCodes.AccountDeleted, "p-1", PatientId, Phone, "Texte");

        sent.ShouldBeFalse();
        _sender.Verify(s => s.SendAsync(It.IsAny<SmsMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(r => r.AddSmsAsync(It.IsAny<SmsLog>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_SenderFailure_When_Sending_Then_ExceptionPropagatesAndNothingIsLogged()
    {
        _sender.Setup(s => s.SendAsync(It.IsAny<SmsMessage>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("smtp down"));

        await Should.ThrowAsync<InvalidOperationException>(() => CreateDispatcher().SendOnceAsync(EventId, SmsTemplateCodes.AccountDeleted, "p-1", PatientId, Phone, "Texte"));

        _repository.Verify(r => r.AddSmsAsync(It.IsAny<SmsLog>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_SuccessAndFailure_When_Logging_Then_PhoneIsMaskedAndTextIsNeverLogged()
    {
        var dispatcher = CreateDispatcher();
        await dispatcher.SendOnceAsync(EventId, SmsTemplateCodes.AccountDeleted, "p-1", PatientId, Phone, "SECRETTEXT");
        _sender.Setup(s => s.SendAsync(It.IsAny<SmsMessage>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException($"fail for {Phone} SECRETTEXT"));
        await Should.ThrowAsync<InvalidOperationException>(() => dispatcher.SendOnceAsync(Guid.NewGuid(), SmsTemplateCodes.AccountDeleted, "p-2", PatientId, Phone, "SECRETTEXT"));

        _logs.Count.ShouldBeGreaterThanOrEqualTo(2);
        _logs.ShouldAllBe(l => !l.Contains("2250700000089") && !l.Contains("0700000089") && !l.Contains("SECRETTEXT"));
        _logs.ShouldContain(l => l.Contains("+***89"));
    }
}
