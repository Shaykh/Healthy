using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Healthy.Shared.Web.Tests;

public sealed class ErrorResultExtensionsTests
{
    [Theory]
    [InlineData(ErrorCategory.NotFound, 404)]
    [InlineData(ErrorCategory.Conflict, 409)]
    [InlineData(ErrorCategory.Duplicate, 409)]
    [InlineData(ErrorCategory.Validation, 400)]
    [InlineData(ErrorCategory.InvalidOperation, 400)]
    [InlineData(ErrorCategory.Forbidden, 403)]
    [InlineData(ErrorCategory.Unauthenticated, 401)]
    [InlineData(ErrorCategory.Internal, 500)]
    public void ToObjectResult_ReturnsStatusCodeOfTheCategory(ErrorCategory category, int expectedStatusCode)
    {
        var error = new Error("any.code", "Test message", category);

        var result = error.ToObjectResult();

        result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(expectedStatusCode);
        result.Value.ShouldNotBeNull();
    }

    [Fact]
    public void ToObjectResult_DecidesByCategoryAndNeverByCode()
    {
        // Un code qui ressemble à une autre catégorie ne change pas le statut.
        var error = new Error("NotFound", "x", ErrorCategory.Conflict);

        error.ToObjectResult().StatusCode.ShouldBe(409);
    }

    [Fact]
    public void ToObjectResult_ReturnsProblemDetailsWithCodeCategoryTypeAndDetail()
    {
        var error = Error.Validation("Title is required.");

        var result = error.ToObjectResult();

        result.StatusCode.ShouldBe(400);
        result.ContentTypes.ShouldContain("application/problem+json");
        var problem = result.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(400);
        problem.Title.ShouldBe("Bad Request");
        problem.Detail.ShouldBe("Title is required.");
        problem.Type.ShouldBe("https://healthy.ci/problems/common.validation");
        problem.Extensions["code"].ShouldBe("common.validation");
        problem.Extensions["category"].ShouldBe("Validation");
    }

    [Fact]
    public void ToObjectResult_WithSpecificCode_UsesItInTypeAndExtension()
    {
        var error = Error.Conflict("appointment.slot_unavailable", "The selected slot is no longer available.");

        var problem = error.ToObjectResult().Value.ShouldBeOfType<ProblemDetails>();

        problem.Type.ShouldBe("https://healthy.ci/problems/appointment.slot_unavailable");
        problem.Extensions["code"].ShouldBe("appointment.slot_unavailable");
        problem.Extensions["category"].ShouldBe("Conflict");
        problem.Detail.ShouldBe("The selected slot is no longer available.");
    }

    [Fact]
    public void Given_AnErrorWithAnExtension_When_ConvertedToObjectResult_Then_TheProblemCarriesIt()
    {
        var error = Error.Validation("staff.missing_document", "Missing document(s): diploma.")
            .WithExtension("missingDocuments", new[] { "diploma" });

        var problem = error.ToObjectResult().Value.ShouldBeOfType<ProblemDetails>();

        problem.Extensions["missingDocuments"].ShouldBe(new[] { "diploma" });
        problem.Extensions["code"].ShouldBe("staff.missing_document");
    }

    [Fact]
    public void Given_AnExtensionNamedLikeAReservedMember_When_ConvertedToObjectResult_Then_TheReservedMemberIsKept()
    {
        var error = Error.Validation("staff.missing_document", "x").WithExtension("code", "forged");

        var problem = error.ToObjectResult().Value.ShouldBeOfType<ProblemDetails>();

        problem.Extensions["code"].ShouldBe("staff.missing_document");
    }

    [Fact]
    public void Given_AnInternalErrorWithAnExtension_When_ConvertedToObjectResult_Then_TheExtensionIsNotExposed()
    {
        var error = Error.Internal("boom").WithExtension("secret", "value");

        var problem = error.ToObjectResult().Value.ShouldBeOfType<ProblemDetails>();

        problem.Extensions.ContainsKey("secret").ShouldBeFalse();
    }

    [Fact]
    public void ToObjectResult_ForNotFound_ExposesStableEntityCode()
    {
        var problem = Error.NotFound("Patient", Guid.NewGuid()).ToObjectResult().Value.ShouldBeOfType<ProblemDetails>();

        problem.Extensions["code"].ShouldBe("patient.not_found");
        problem.Extensions["category"].ShouldBe("NotFound");
    }

    [Fact]
    public void ToObjectResult_ForInternal_ReturnsGenericDetailWithoutOriginalMessage()
    {
        var error = Error.Internal("Npgsql: password authentication failed for user healthy_app");

        var result = error.ToObjectResult();

        result.StatusCode.ShouldBe(500);
        var problem = result.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("An unexpected error occurred. Please try again later.");
        problem.Detail!.ShouldNotContain("Npgsql");
        problem.Extensions["code"].ShouldBe("common.internal");
        problem.Extensions["category"].ShouldBe("Internal");
        problem.Type.ShouldBe("https://healthy.ci/problems/common.internal");
    }

    [Fact]
    public void Filter_ForInternal_LogsOriginalMessageAndAddsCorrelationId()
    {
        var logger = new CapturingLoggerProvider();
        var context = CreateResultContext(Error.Internal("db password wrong").ToObjectResult(), logger, "corr-1");

        new ProblemDetailsEnrichmentFilter().OnResultExecuting(context);

        var problem = ((ObjectResult)context.Result).Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["correlationId"].ShouldBe("corr-1");
        problem.Detail!.ShouldNotContain("db password");
        logger.Messages.ShouldContain(m => m.Contains("db password wrong") && m.Contains("corr-1"));
    }

    [Fact]
    public void Filter_ForBusinessError_AddsCorrelationIdAndLogsNothing()
    {
        var logger = new CapturingLoggerProvider();
        var context = CreateResultContext(Error.Conflict("x").ToObjectResult(), logger, "corr-2");

        new ProblemDetailsEnrichmentFilter().OnResultExecuting(context);

        var problem = ((ObjectResult)context.Result).Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["correlationId"].ShouldBe("corr-2");
        logger.Messages.ShouldBeEmpty();
    }

    [Fact]
    public void Filter_ForModelValidationProblem_KeepsErrorsAndAddsCodeAndCategory()
    {
        var validation = new ValidationProblemDetails(new Dictionary<string, string[]> { ["name"] = ["Name is required."] }) { Status = 400 };
        var context = CreateResultContext(new ObjectResult(validation) { StatusCode = 400 }, new CapturingLoggerProvider(), "corr-3");

        new ProblemDetailsEnrichmentFilter().OnResultExecuting(context);

        validation.Errors["name"].ShouldBe(["Name is required."]);
        validation.Extensions["code"].ShouldBe("common.validation");
        validation.Extensions["category"].ShouldBe("Validation");
        validation.Type.ShouldBe("https://healthy.ci/problems/common.validation");
        validation.Extensions["correlationId"].ShouldBe("corr-3");
    }

    [Fact]
    public void Filter_ForNonProblemResult_DoesNothing()
    {
        var result = new ObjectResult("plain");
        var context = CreateResultContext(result, new CapturingLoggerProvider(), "corr-4");

        Should.NotThrow(() => new ProblemDetailsEnrichmentFilter().OnResultExecuting(context));
        result.Value.ShouldBe("plain");
    }

    private static ResultExecutingContext CreateResultContext(IActionResult result, CapturingLoggerProvider logger, string correlationId)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(logger));
        services.AddSingleton<ICorrelationIdAccessor>(new FixedCorrelationId(correlationId));
        var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        return new ResultExecutingContext(actionContext, [], result, controller: new object());
    }

    private sealed class FixedCorrelationId(string value) : ICorrelationIdAccessor
    {
        public string? GetCorrelationId() => value;
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(List<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                messages.Add(formatter(state, exception));
        }
    }
}
