using System.Text;
using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

public class JwtClaimsTests
{
    internal static string Token(string payloadJson)
    {
        static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{B64("{\"alg\":\"none\"}")}.{B64(payloadJson)}.sig";
    }

    [Fact]
    public void Given_TokenWithExp_When_ReadingExpiry_Then_DateReturned()
    {
        JwtClaims.ExpiresAt(Token("{\"exp\":1800000000}")).ShouldBe(DateTimeOffset.FromUnixTimeSeconds(1800000000));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-jwt")]
    [InlineData("a.!!!.c")]
    public void Given_UnreadableToken_When_ReadingClaims_Then_NullAndFalse(string? token)
    {
        JwtClaims.ExpiresAt(token).ShouldBeNull();
        JwtClaims.HasClaim(token, "patient_id").ShouldBeFalse();
    }

    [Fact]
    public void Given_TokenWithoutExp_When_ReadingExpiry_Then_Null()
    {
        JwtClaims.ExpiresAt(Token("{\"sub\":\"x\"}")).ShouldBeNull();
    }

    [Theory]
    [InlineData("{\"patient_id\":\"p1\"}", true)]
    [InlineData("{\"patient_id\":\"\"}", false)]
    [InlineData("{\"patient_id\":null}", false)]
    [InlineData("{\"other\":1}", false)]
    [InlineData("{\"patient_id\":7}", true)]
    [InlineData("[1]", false)]
    public void Given_Payload_When_CheckingClaim_Then_PresenceReflectsValue(string payload, bool expected)
    {
        JwtClaims.HasClaim(Token(payload), "patient_id").ShouldBe(expected);
    }
}
