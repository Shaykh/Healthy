using Healthy.Shared.Domain.Common;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace Healthy.Shared.Web.Tests;

public sealed class ErrorResultExtensionsTests
{
    [Theory]
    [InlineData("NotFound", 404)]
    [InlineData("Conflict", 409)]
    [InlineData("Validation", 400)]
    [InlineData("InvalidOperation", 400)]
    [InlineData("Internal", 500)]
    [InlineData("Unknown", 500)]
    [InlineData("AnyOtherCode", 500)]
    public void ToObjectResult_ReturnsCorrectStatusCode(string code, int expectedStatusCode)
    {
        var error = new Error(code, "Test message");

        var result = error.ToObjectResult();

        result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(expectedStatusCode);
        result.Value.ShouldNotBeNull();
    }

    [Fact]
    public void ToObjectResult_ResponseBodyContainsCodeAndMessage()
    {
        var error = new Error("Validation", "Title is required.");

        var result = error.ToObjectResult();

        result.StatusCode.ShouldBe(400);
        result.Value.ShouldNotBeNull();
        // Value is anonymous type { Code, Message }; verify via reflection
        var value = result.Value;
        var codeProp = value.GetType().GetProperty("Code");
        var messageProp = value.GetType().GetProperty("Message");
        codeProp.ShouldNotBeNull();
        messageProp.ShouldNotBeNull();
        codeProp.GetValue(value).ShouldBe("Validation");
        messageProp.GetValue(value).ShouldBe("Title is required.");
    }
}
