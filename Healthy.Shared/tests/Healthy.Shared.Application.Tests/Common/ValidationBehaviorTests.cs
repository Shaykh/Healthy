using FluentValidation;
using Healthy.Shared.Application.Behaviors;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using MediatR;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Common;

public class ValidationBehaviorTests
{
    [Fact]
    public async Task GivenNoValidators_WhenHandling_ThenProceedsToNext()
    {
        // Arrange
        var validators = Enumerable.Empty<IValidator<TestRequest>>();
        var behavior = new ValidationBehavior<TestRequest, Result>(validators);
        var request = new TestRequest();
        var nextCalled = false;

        RequestHandlerDelegate<Result> next = async (ct) =>
        {
            nextCalled = true;
            return Result.Success();
        };

        // Act
        var result = await behavior.Handle(request, next, CancellationToken.None);

        // Assert
        nextCalled.ShouldBeTrue();
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenValidRequest_WhenValidating_ThenProceedsToNext()
    {
        // Arrange
        var validator = new TestRequestValidator();
        var validators = new[] { validator };
        var behavior = new ValidationBehavior<TestRequest, Result>(validators);
        var request = new TestRequest { Value = "Valid" };
        var nextCalled = false;

        RequestHandlerDelegate<Result> next = async (ct) =>
        {
            nextCalled = true;
            return Result.Success();
        };

        // Act
        var result = await behavior.Handle(request, next, CancellationToken.None);

        // Assert
        nextCalled.ShouldBeTrue();
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenInvalidRequest_WhenValidating_ThenReturnsValidationError()
    {
        // Arrange
        var validator = new TestRequestValidator();
        var validators = new[] { validator };
        var behavior = new ValidationBehavior<TestRequest, Result>(validators);
        var request = new TestRequest { Value = string.Empty }; // Invalid

        RequestHandlerDelegate<Result> next = async (ct) => Result.Success();

        // Act
        var result = await behavior.Handle(request, next, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Validation");
    }

    [Fact]
    public async Task GivenInvalidRequestWithGenericResult_WhenValidating_ThenReturnsValidationError()
    {
        // Arrange
        var validator = new TestRequestWithGenericResultValidator();
        var validators = new[] { validator };
        var behavior = new ValidationBehavior<TestRequestWithGenericResult, Result<string>>(validators);
        var request = new TestRequestWithGenericResult { Value = string.Empty }; // Invalid

        RequestHandlerDelegate<Result<string>> next = async (ct) => Result.Success("value");

        // Act
        var result = await behavior.Handle(request, next, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Validation");
    }

    // Test request and validator
    private sealed class TestRequest : IRequest<Result>
    {
        public string Value { get; set; } = string.Empty;
    }

    private sealed class TestRequestWithGenericResult : IRequest<Result<string>>
    {
        public string Value { get; set; } = string.Empty;
    }

    private sealed class TestRequestValidator : AbstractValidator<TestRequest>
    {
        public TestRequestValidator()
        {
            RuleFor(x => x.Value)
                .NotEmpty()
                .WithMessage("Value is required.");
        }
    }

    private sealed class TestRequestWithGenericResultValidator : AbstractValidator<TestRequestWithGenericResult>
    {
        public TestRequestWithGenericResultValidator()
        {
            RuleFor(x => x.Value)
                .NotEmpty()
                .WithMessage("Value is required.");
        }
    }
}
