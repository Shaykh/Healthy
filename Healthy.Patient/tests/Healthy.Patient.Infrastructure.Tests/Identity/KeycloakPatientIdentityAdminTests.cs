using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Infrastructure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Patient.Infrastructure.Tests.Identity;

/// <summary>Adaptateur HTTP de l'API d'administration de Keycloak (D6), testé contre un faux serveur : protocole, jeton en cache, attributs préservés, secret jamais exposé.</summary>
public sealed class KeycloakPatientIdentityAdminTests
{
    private const string Secret = "super-secret-value-1234";
    private const string UserId = "11111111-2222-3333-4444-555555555555";

    private readonly FakeKeycloak _server = new();

    private KeycloakPatientIdentityAdmin Create(string secret = Secret, TimeProvider? time = null)
    {
        var options = Options.Create(new KeycloakAdminOptions { BaseUrl = "http://keycloak:8080/", Realm = "patients", ClientId = "healthy-patient-admin", ClientSecret = secret });
        return new KeycloakPatientIdentityAdmin(new HttpClient(_server), options, time ?? TimeProvider.System, LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace)).CreateLogger<KeycloakPatientIdentityAdmin>());
    }

    [Fact]
    public async Task Given_TwoCalls_When_Setting_Then_TokenIsRequestedOnceAndCached()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        var admin = Create();

        await admin.SetPatientIdAsync(UserId, Guid.NewGuid());
        await admin.ChangePhoneAsync(UserId, "+2250700000001");

        var tokens = _server.Requests.Where(r => r.Path.EndsWith("/token")).ToList();
        tokens.ShouldHaveSingleItem();
        tokens[0].Body.ShouldContain("grant_type=client_credentials");
        tokens[0].Body.ShouldContain("client_id=healthy-patient-admin");
        _server.Requests.Where(r => r.Path.StartsWith("/admin/")).ShouldAllBe(r => r.Authorization == "Bearer token-1");
    }

    [Fact]
    public async Task Given_ExpiredCachedToken_When_Calling_Then_TokenIsRenewed()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        var time = new MutableTime(DateTimeOffset.UtcNow);
        var admin = Create(time: time);

        await admin.SetPatientIdAsync(UserId, Guid.NewGuid());
        time.Now = time.Now.AddMinutes(10);
        await admin.SetPatientIdAsync(UserId, Guid.NewGuid());

        _server.Requests.Count(r => r.Path.EndsWith("/token")).ShouldBe(2);
    }

    [Fact]
    public async Task Given_UserWithOtherAttributes_When_PatientIdSet_Then_WholeUserIsWrittenBack()
    {
        var patientId = Guid.NewGuid();
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["firstName"] = "Aya", ["attributes"] = new JsonObject { ["locale"] = new JsonArray("fr") } });

        await Create().SetPatientIdAsync(UserId, patientId);

        var put = _server.Requests.Single(r => r.Method == "PUT");
        put.Path.ShouldBe($"/admin/realms/patients/users/{UserId}");
        var body = JsonNode.Parse(put.Body)!;
        body["firstName"]!.GetValue<string>().ShouldBe("Aya");
        body["attributes"]!["locale"]![0]!.GetValue<string>().ShouldBe("fr");
        body["attributes"]!["patient_id"]![0]!.GetValue<string>().ShouldBe(patientId.ToString());
    }

    [Fact]
    public async Task Given_AttributeAlreadyUpToDate_When_Set_Then_NothingIsWritten()
    {
        var patientId = Guid.NewGuid();
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["attributes"] = new JsonObject { ["patient_id"] = new JsonArray(patientId.ToString()) } });

        await Create().SetPatientIdAsync(UserId, patientId);

        _server.Requests.ShouldNotContain(r => r.Method == "PUT");
    }

    [Fact]
    public async Task Given_NewPhone_When_Changing_Then_UsernameAndAttributeAreUpdated()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["username"] = "+2250700000009", ["attributes"] = new JsonObject() });

        await Create().ChangePhoneAsync(UserId, "+2250700000001");

        var body = JsonNode.Parse(_server.Requests.Single(r => r.Method == "PUT").Body)!;
        body["username"]!.GetValue<string>().ShouldBe("+2250700000001");
        body["attributes"]!["phone_number"]![0]!.GetValue<string>().ShouldBe("+2250700000001");
    }

    [Fact]
    public async Task Given_PhoneAlreadyApplied_When_Changing_Then_NothingIsWritten()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["username"] = "+2250700000001", ["attributes"] = new JsonObject { ["phone_number"] = new JsonArray("+2250700000001") } });

        await Create().ChangePhoneAsync(UserId, "+2250700000001");

        _server.Requests.ShouldNotContain(r => r.Method == "PUT");
    }

    [Fact]
    public async Task Given_User_When_LoggingOut_Then_LogoutIsPosted()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });

        await Create().LogoutAllSessionsAsync(UserId);

        _server.Requests.ShouldContain(r => r.Method == "POST" && r.Path.EndsWith($"/users/{UserId}/logout"));
    }

    [Fact]
    public async Task Given_UnknownUser_When_LoggingOut_Then_IdentityAdminException()
    {
        await Should.ThrowAsync<IdentityAdminException>(() => Create().LogoutAllSessionsAsync("missing"));
    }

    [Fact]
    public async Task Given_User_When_Deleting_Then_DeleteIsSent()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });

        await Create().DeleteUserAsync(UserId);

        _server.Requests.ShouldContain(r => r.Method == "DELETE" && r.Path.EndsWith($"/users/{UserId}"));
    }

    [Fact]
    public async Task Given_AlreadyDeletedUser_When_Deleting_Then_ReplayIsSilent()
    {
        await Should.NotThrowAsync(() => Create().DeleteUserAsync("missing"));
    }

    [Fact]
    public async Task Given_UnknownUser_When_Setting_Then_FailureWithoutTheSecret()
    {
        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetPatientIdAsync("missing", Guid.NewGuid()));

        error.ToString().ShouldNotContain(Secret);
    }

    [Fact]
    public async Task Given_TokenEndpointRefuses_When_Setting_Then_FailureWithoutTheSecret()
    {
        _server.TokenStatus = HttpStatusCode.Unauthorized;

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetPatientIdAsync(UserId, Guid.NewGuid()));

        error.ToString().ShouldNotContain(Secret);
    }

    [Fact]
    public async Task Given_TokenEndpointReturnsNoToken_When_Setting_Then_IdentityAdminException()
    {
        _server.EmptyToken = true;

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetPatientIdAsync(UserId, Guid.NewGuid()));

        error.Message.ShouldContain("no access token");
    }

    [Fact]
    public async Task Given_KeycloakDown_When_Setting_Then_IdentityAdminException()
    {
        _server.Down = true;

        await Should.ThrowAsync<IdentityAdminException>(() => Create().SetPatientIdAsync(UserId, Guid.NewGuid()));
    }

    [Fact]
    public async Task Given_Timeout_When_Setting_Then_IdentityAdminException()
    {
        _server.Timeout = true;

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetPatientIdAsync(UserId, Guid.NewGuid()));

        error.Message.ShouldContain("timed out");
    }

    [Fact]
    public async Task Given_ExpiredTokenRefusedByTheApi_When_Setting_Then_TokenRenewedOnceAndCallRetried()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.RejectToken = "token-1";

        await Create().SetPatientIdAsync(UserId, Guid.NewGuid());

        _server.Requests.Count(r => r.Path.EndsWith("/token")).ShouldBe(2);
        _server.Requests.ShouldContain(r => r.Method == "PUT" && r.Authorization == "Bearer token-2");
    }

    [Fact]
    public async Task Given_ServerError_When_Setting_Then_ErrorMessageOfKeycloakIsReported()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.PutError = new JsonObject { ["errorMessage"] = "bad value", ["field"] = "username" };

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetPatientIdAsync(UserId, Guid.NewGuid()));

        error.Message.ShouldContain("bad value (field username)");
    }

    [Fact]
    public async Task Given_UnreadableErrorBody_When_Setting_Then_GenericMessage()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.PutRawError = "<html>nope</html>";

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetPatientIdAsync(UserId, Guid.NewGuid()));

        error.Message.ShouldContain("unreadable error body");
    }

    [Fact]
    public async Task Given_NoSecretConfigured_When_Setting_Then_ExplicitConfigurationFailure()
    {
        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create(secret: "").SetPatientIdAsync(UserId, Guid.NewGuid()));

        error.Message.ShouldContain("Keycloak:Admin:ClientSecret");
        _server.Requests.ShouldBeEmpty();
    }

    private sealed class MutableTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeKeycloak : HttpMessageHandler
    {
        private readonly Dictionary<string, JsonNode> _users = [];
        private int _tokens;

        public List<RecordedRequest> Requests { get; } = [];
        public HttpStatusCode TokenStatus { get; set; } = HttpStatusCode.OK;
        public bool EmptyToken { get; set; }
        public bool Down { get; set; }
        public bool Timeout { get; set; }
        public string? RejectToken { get; set; }
        public JsonObject? PutError { get; set; }
        public string? PutRawError { get; set; }

        public void User(string id, JsonObject user) => _users[id] = user;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(new RecordedRequest(request.Method.Method, path, body, request.Headers.Authorization?.ToString()));
            if (Down)
                throw new HttpRequestException("Connection refused.");
            if (Timeout)
                throw new TaskCanceledException("timeout");

            if (path.EndsWith("/protocol/openid-connect/token"))
            {
                if (TokenStatus != HttpStatusCode.OK)
                    return new HttpResponseMessage(TokenStatus);
                return EmptyToken
                    ? Json(new JsonObject { ["token_type"] = "Bearer" })
                    : Json(new JsonObject { ["access_token"] = $"token-{++_tokens}", ["expires_in"] = 300, ["token_type"] = "Bearer" });
            }

            if (RejectToken is not null && request.Headers.Authorization?.Parameter == RejectToken)
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);

            const string prefix = "/admin/realms/patients/users/";
            var rest = path[prefix.Length..];
            var userId = rest.Split('/')[0];
            if (!_users.TryGetValue(userId, out var user))
                return new HttpResponseMessage(HttpStatusCode.NotFound);

            if (request.Method == HttpMethod.Put)
            {
                if (PutError is not null)
                    return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent(PutError.ToJsonString(), Encoding.UTF8, "application/json") };
                if (PutRawError is not null)
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent(PutRawError, Encoding.UTF8, "text/html") };
                _users[userId] = JsonNode.Parse(body)!;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            if (request.Method == HttpMethod.Get && rest == userId)
                return Json(JsonNode.Parse(user.ToJsonString())!);

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private static HttpResponseMessage Json(JsonNode node) =>
            new(HttpStatusCode.OK) { Content = new StringContent(node.ToJsonString(), Encoding.UTF8, "application/json") };
    }

    private sealed record RecordedRequest(string Method, string Path, string Body, string? Authorization);
}
