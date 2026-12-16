using System.Net;
using Healthy.Mobile.Core.Api;
using Shouldly;

namespace Healthy.Mobile.Core.Tests;

public class ApiProblemReaderTests
{
    private const string ValidationProblem = """
        {
          "type": "https://healthy.ci/problems/validation",
          "title": "Validation failed",
          "status": 400,
          "detail": "One or more validation errors occurred.",
          "code": "common.validation",
          "category": "Validation",
          "correlationId": "corr-123",
          "errors": { "lastName": ["Required", "Too short"], "email": ["Invalid"] }
        }
        """;

    private static HttpResponseMessage Response(HttpStatusCode status, string body, string mediaType)
        => new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, mediaType) };

    [Fact]
    public async Task Given_ProblemJsonResponse_When_Read_Then_CodeCategoryCorrelationIdAndErrorsAreMapped()
    {
        using var response = Response(HttpStatusCode.BadRequest, ValidationProblem, "application/problem+json");

        var problem = await ApiProblemReader.ReadAsync(response);

        problem.Status.ShouldBe(400);
        problem.Code.ShouldBe("common.validation");
        problem.Category.ShouldBe("Validation");
        problem.Detail.ShouldBe("One or more validation errors occurred.");
        problem.CorrelationId.ShouldBe("corr-123");
        problem.Errors["lastName"].ShouldBe(["Required", "Too short"]);
        problem.Errors["email"].ShouldBe(["Invalid"]);
    }

    [Fact]
    public async Task Given_ProblemWithoutErrors_When_Read_Then_ErrorsIsEmpty()
    {
        using var response = Response(HttpStatusCode.Conflict, """{"title":"Conflict","status":409,"code":"common.conflict"}""", "application/problem+json");

        var problem = await ApiProblemReader.ReadAsync(response);

        problem.Code.ShouldBe("common.conflict");
        problem.Errors.ShouldBeEmpty();
        problem.CorrelationId.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "common.validation")]
    [InlineData(HttpStatusCode.Unauthorized, "auth.unauthenticated")]
    [InlineData(HttpStatusCode.Forbidden, "auth.forbidden")]
    [InlineData(HttpStatusCode.NotFound, "common.route_not_found")]
    [InlineData(HttpStatusCode.MethodNotAllowed, "common.method_not_allowed")]
    [InlineData(HttpStatusCode.Conflict, "common.conflict")]
    [InlineData(HttpStatusCode.InternalServerError, "common.internal")]
    [InlineData(HttpStatusCode.BadGateway, "gateway.upstream_unavailable")]
    [InlineData(HttpStatusCode.GatewayTimeout, "gateway.upstream_timeout")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "common.internal")]
    [InlineData(HttpStatusCode.TooManyRequests, "common.unknown")]
    public async Task Given_NonProblemResponse_When_Read_Then_GenericProblemByStatus(HttpStatusCode status, string expectedCode)
    {
        using var response = Response(status, "<html>nope</html>", "text/html");

        var problem = await ApiProblemReader.ReadAsync(response);

        problem.Status.ShouldBe((int)status);
        problem.Code.ShouldBe(expectedCode);
        problem.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_JsonBodyWithoutCode_When_Read_Then_GenericProblemByStatusKeepsDetail()
    {
        using var response = Response(HttpStatusCode.NotFound, """{"title":"Not Found","status":404,"detail":"No such patient"}""", "application/problem+json");

        var problem = await ApiProblemReader.ReadAsync(response);

        problem.Code.ShouldBe("common.route_not_found");
        problem.Detail.ShouldBe("No such patient");
    }

    [Fact]
    public async Task Given_MalformedProblemJson_When_Read_Then_GenericProblemByStatus()
    {
        using var response = Response(HttpStatusCode.InternalServerError, "{not json", "application/problem+json");

        var problem = await ApiProblemReader.ReadAsync(response);

        problem.Code.ShouldBe("common.internal");
    }

    [Fact]
    public async Task Given_ProblemJsonWithoutStatusField_When_Read_Then_StatusComesFromTheResponse()
    {
        using var response = Response(HttpStatusCode.Forbidden, """{"code":"auth.forbidden"}""", "application/problem+json");

        var problem = await ApiProblemReader.ReadAsync(response);

        problem.Status.ShouldBe(403);
        problem.Code.ShouldBe("auth.forbidden");
    }

    [Fact]
    public void Given_GeneratedProblem_When_Mapped_Then_FieldsAreCopied()
    {
        var generated = new Healthy.Mobile.Core.Api.Generated.Models.Problem
        {
            Title = "Slot unavailable",
            Status = 409,
            Detail = "Taken",
            Code = "appointment.slot_unavailable",
            Category = "Conflict",
            CorrelationId = "c-1",
            Errors = new Healthy.Mobile.Core.Api.Generated.Models.Problem_errors(),
        };
        generated.Errors.AdditionalData["slot"] = new List<object?> { "Taken" };

        var problem = ApiProblem.From(generated);

        problem.Code.ShouldBe("appointment.slot_unavailable");
        problem.Status.ShouldBe(409);
        problem.CorrelationId.ShouldBe("c-1");
        problem.Errors["slot"].ShouldBe(["Taken"]);
    }

    [Fact]
    public void Given_GeneratedProblemWithVariousErrorShapes_When_Mapped_Then_EachShapeBecomesMessages()
    {
        var generated = new Healthy.Mobile.Core.Api.Generated.Models.Problem { Status = 400, Errors = new Healthy.Mobile.Core.Api.Generated.Models.Problem_errors() };
        generated.Errors.AdditionalData["plain"] = "Required";
        generated.Errors.AdditionalData["untypedText"] = new Microsoft.Kiota.Abstractions.Serialization.UntypedString("Too short");
        generated.Errors.AdditionalData["untypedList"] = new Microsoft.Kiota.Abstractions.Serialization.UntypedArray(
            [new Microsoft.Kiota.Abstractions.Serialization.UntypedString("A"), new Microsoft.Kiota.Abstractions.Serialization.UntypedString("B")]);
        generated.Errors.AdditionalData["empty"] = null;
        generated.Errors.AdditionalData["number"] = 42;

        var problem = ApiProblem.From(generated);

        problem.Code.ShouldBe("common.validation");
        problem.Errors["plain"].ShouldBe(["Required"]);
        problem.Errors["untypedText"].ShouldBe(["Too short"]);
        problem.Errors["untypedList"].ShouldBe(["A", "B"]);
        problem.Errors["empty"].ShouldBeEmpty();
        problem.Errors["number"].ShouldBe(["42"]);
    }

    [Theory]
    [InlineData("[1, 2]")]
    [InlineData("\"text\"")]
    public void Given_BodyThatIsNotAJsonObject_When_Parsed_Then_GenericProblemOfTheStatusIsReturned(string body)
    {
        var problem = ApiProblemReader.Parse(body, 503);

        problem.Status.ShouldBe(503);
        problem.Code.ShouldBe("common.internal");
        problem.Errors.ShouldBeEmpty();
    }
}
