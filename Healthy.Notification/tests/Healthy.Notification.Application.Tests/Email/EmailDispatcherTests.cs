using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests.Email;

public sealed class EmailDispatcherTests
{
    private const string Address = "kouassi.awa@example.ci";
    private static readonly Guid EventId = Guid.NewGuid();
    private static readonly RenderedEmail Rendered = new("Sujet", "Corps");

    private readonly Mock<IEmailSender> _sender = new();
    private readonly Mock<IEmailDeliveryRepository> _deliveries = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly List<string> _logs = [];

    private EmailDispatcher CreateDispatcher()
    {
        var logger = new Mock<ILogger<EmailDispatcher>>();
        logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        logger.Setup(l => l.Log(
                It.IsAny<LogLevel>(), It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
            .Callback(new InvocationAction(i => _logs.Add(i.Arguments[2].ToString() ?? string.Empty)));
        return new EmailDispatcher(_sender.Object, _deliveries.Object, _unitOfWork.Object, logger.Object);
    }

    [Fact]
    public async Task Given_NewEmail_When_Sending_Then_SendsOnceAndRecordsDeliveryWithoutAddress()
    {
        EmailDelivery? recorded = null;
        _deliveries.Setup(d => d.AddAsync(It.IsAny<EmailDelivery>(), It.IsAny<CancellationToken>()))
            .Callback<EmailDelivery, CancellationToken>((d, _) => recorded = d).Returns(Task.CompletedTask);

        var sent = await CreateDispatcher().SendOnceAsync(EventId, EmailTemplateCodes.ProfessionalVerified, "pro-1", Address, Rendered);

        sent.ShouldBeTrue();
        _sender.Verify(s => s.SendAsync(It.Is<EmailMessage>(m => m.To == Address && m.Subject == "Sujet" && m.Body == "Corps"), It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        recorded.ShouldNotBeNull();
        recorded.SourceEventId.ShouldBe(EventId);
        recorded.Recipient.ShouldBe("pro-1");
        recorded.Template.ShouldBe(EmailTemplateCodes.ProfessionalVerified);
    }

    [Fact]
    public async Task Given_EmailAlreadySent_When_Replayed_Then_NothingIsSent()
    {
        _deliveries.Setup(d => d.ExistsAsync(EventId, EmailTemplateCodes.ProfessionalVerified, "pro-1", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var sent = await CreateDispatcher().SendOnceAsync(EventId, EmailTemplateCodes.ProfessionalVerified, "pro-1", Address, Rendered);

        sent.ShouldBeFalse();
        _sender.Verify(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        _deliveries.Verify(d => d.AddAsync(It.IsAny<EmailDelivery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_SmtpFailure_When_Sending_Then_ExceptionPropagatesAndNothingIsRecorded()
    {
        _sender.Setup(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("smtp down"));

        await Should.ThrowAsync<InvalidOperationException>(() => CreateDispatcher().SendOnceAsync(EventId, EmailTemplateCodes.ProfessionalVerified, "pro-1", Address, Rendered));

        _deliveries.Verify(d => d.AddAsync(It.IsAny<EmailDelivery>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_Sending_When_Logging_Then_AddressIsMaskedAndBodyIsNeverLogged()
    {
        await CreateDispatcher().SendOnceAsync(EventId, EmailTemplateCodes.MemberInvitation, "m-1", Address, new RenderedEmail("Sujet", "https://secret/invitations/TOKEN"));

        _logs.ShouldNotBeEmpty();
        _logs.ShouldAllBe(l => !l.Contains(Address) && !l.Contains("TOKEN") && !l.Contains("kouassi"));
    }

    [Theory]
    [InlineData("kouassi.awa@example.ci", "k***@example.ci")]
    [InlineData("a@b.ci", "a***@b.ci")]
    [InlineData("invalid", "***")]
    public void Given_Address_When_Masking_Then_OnlyFirstLetterAndDomainRemain(string address, string expected) =>
        MaskedEmail.Mask(address).ShouldBe(expected);
}
