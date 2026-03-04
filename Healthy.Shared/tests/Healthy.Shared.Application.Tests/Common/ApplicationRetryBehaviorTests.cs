using Healthy.Shared.Application.Behaviors;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Resilience;
using Healthy.Shared.Domain.Common;
using MediatR;
using Moq;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Common;

public class ApplicationRetryBehaviorTests
{
    [Fact]
    public async Task GivenQueryRequest_WhenHandling_ThenCallsNextWithoutPipeline()
    {
        var pipelineMock = new Mock<IApplicationRetryPipeline>();
        var behavior = new ApplicationRetryBehavior<TestQuery, Result<string>>(pipelineMock.Object);
        var request = new TestQuery();
        var expected = Result.Success("ok");
        var nextCalled = false;

        RequestHandlerDelegate<Result<string>> next = async ct =>
        {
            nextCalled = true;
            return expected;
        };

        var result = await behavior.Handle(request, next, CancellationToken.None);

        nextCalled.ShouldBeTrue();
        result.ShouldBe(expected);
        pipelineMock.Verify(
            x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, ValueTask<Result<string>>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GivenCommandRequest_WhenHandling_ThenExecutesNextViaPipeline()
    {
        var pipelineMock = new Mock<IApplicationRetryPipeline>();
        var behavior = new ApplicationRetryBehavior<TestCommand, Result>(pipelineMock.Object);
        var request = new TestCommand();
        var expected = Result.Success();
        var nextCalled = false;

        RequestHandlerDelegate<Result> next = async ct =>
        {
            nextCalled = true;
            return expected;
        };

        pipelineMock
            .Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, ValueTask<Result>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, ValueTask<Result>>, CancellationToken>(async (action, ct) => await action(ct));

        var result = await behavior.Handle(request, next, CancellationToken.None);

        nextCalled.ShouldBeTrue();
        result.ShouldBe(expected);
        pipelineMock.Verify(
            x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, ValueTask<Result>>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenCommandWithGenericResponse_WhenHandling_ThenExecutesNextViaPipeline()
    {
        var pipelineMock = new Mock<IApplicationRetryPipeline>();
        var behavior = new ApplicationRetryBehavior<TestCommandWithResponse, Result<Guid>>(pipelineMock.Object);
        var request = new TestCommandWithResponse();
        var id = Guid.NewGuid();
        var expected = Result.Success(id);

        pipelineMock
            .Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, ValueTask<Result<Guid>>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, ValueTask<Result<Guid>>>, CancellationToken>(async (action, ct) => await action(ct));

        RequestHandlerDelegate<Result<Guid>> next = async _ => expected;

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.ShouldBe(expected);
        result.Value.ShouldBe(id);
        pipelineMock.Verify(
            x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, ValueTask<Result<Guid>>>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenCommand_WhenPipelineThrows_ThenExceptionPropagates()
    {
        var pipelineMock = new Mock<IApplicationRetryPipeline>();
        var behavior = new ApplicationRetryBehavior<TestCommand, Result>(pipelineMock.Object);
        var request = new TestCommand();
        var expectedException = new InvalidOperationException("Pipeline failed");

        pipelineMock
            .Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, ValueTask<Result>>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(expectedException);

        RequestHandlerDelegate<Result> next = async _ => Result.Success();

        var ex = await Should.ThrowAsync<InvalidOperationException>(async () =>
            await behavior.Handle(request, next, CancellationToken.None));

        ex.Message.ShouldBe("Pipeline failed");
    }

    // Query: IRequest but not ICommand
    private sealed class TestQuery : IRequest<Result<string>>
    {
    }

    // Command (non-generic)
    private sealed class TestCommand : ICommand
    {
    }

    // Command with response
    private sealed class TestCommandWithResponse : ICommand<Result<Guid>>
    {
    }
}
