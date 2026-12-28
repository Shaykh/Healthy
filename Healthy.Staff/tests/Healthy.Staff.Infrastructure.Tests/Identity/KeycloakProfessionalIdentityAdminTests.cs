using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Infrastructure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Staff.Infrastructure.Tests.Identity;

/// <summary>Adaptateur HTTP de l'API d'administration de Keycloak (D7), testé contre un faux serveur : protocole, cache du jeton, attributs préservés, secret jamais exposé.</summary>
public sealed class KeycloakProfessionalIdentityAdminTests
{
    private const string Secret = "super-secret-value-1234";
    private const string UserId = "11111111-2222-3333-4444-555555555555";

    private readonly FakeKeycloak _server = new();
    private readonly CapturingLoggerProvider _logs = new();

    private KeycloakProfessionalIdentityAdmin Create(string secret = Secret)
    {
        var options = Options.Create(new KeycloakAdminOptions { BaseUrl = "http://keycloak:8080", Realm = "professionals", ClientId = "healthy-staff-admin", ClientSecret = secret });
        var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(_logs).SetMinimumLevel(LogLevel.Trace));
        return new KeycloakProfessionalIdentityAdmin(new HttpClient(_server), options, TimeProvider.System, loggerFactory.CreateLogger<KeycloakProfessionalIdentityAdmin>());
    }

    [Fact]
    public async Task Given_TwoCalls_When_Setting_Then_ClientCredentialsTokenIsRequestedOnceAndCached()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["attributes"] = new JsonObject() });
        var admin = Create();

        await admin.SetProfessionalIdAsync(UserId, Guid.NewGuid());
        await admin.SetEstablishmentsAsync(UserId, []);

        var tokenRequests = _server.Requests.Where(r => r.Path == "/realms/professionals/protocol/openid-connect/token").ToList();
        tokenRequests.ShouldHaveSingleItem();
        tokenRequests[0].Body.ShouldContain("grant_type=client_credentials");
        tokenRequests[0].Body.ShouldContain("client_id=healthy-staff-admin");
        _server.Requests.Where(r => r.Path.StartsWith("/admin/")).ShouldAllBe(r => r.Authorization == "Bearer token-1");
    }

    [Fact]
    public async Task Given_UserWithOtherAttributes_When_ProfessionalIdSet_Then_TheWholeUserIsWrittenBackWithoutLosingAnything()
    {
        var professionalId = Guid.NewGuid();
        _server.User(UserId, new JsonObject
        {
            ["id"] = UserId,
            ["email"] = "dr@example.org",
            ["firstName"] = "Aya",
            ["attributes"] = new JsonObject { ["locale"] = new JsonArray("fr"), ["establishments"] = new JsonArray("[]") }
        });

        await Create().SetProfessionalIdAsync(UserId, professionalId);

        var put = _server.Requests.Single(r => r.Method == "PUT");
        put.Path.ShouldBe($"/admin/realms/professionals/users/{UserId}");
        var body = JsonNode.Parse(put.Body)!;
        body["email"]!.GetValue<string>().ShouldBe("dr@example.org");
        body["firstName"]!.GetValue<string>().ShouldBe("Aya");
        body["attributes"]!["locale"]![0]!.GetValue<string>().ShouldBe("fr");
        body["attributes"]!["establishments"]![0]!.GetValue<string>().ShouldBe("[]");
        body["attributes"]!["professional_id"]![0]!.GetValue<string>().ShouldBe(professionalId.ToString());
    }

    [Fact]
    public async Task Given_AttributeAlreadyUpToDate_When_Set_Then_NothingIsWritten()
    {
        var professionalId = Guid.NewGuid();
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["attributes"] = new JsonObject { ["professional_id"] = new JsonArray(professionalId.ToString()) } });

        await Create().SetProfessionalIdAsync(UserId, professionalId);

        _server.Requests.ShouldNotContain(r => r.Method == "PUT");
    }

    [Fact]
    public async Task Given_Establishments_When_Set_Then_AttributeIsTheClaimJson()
    {
        var id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["attributes"] = new JsonObject() });

        await Create().SetEstablishmentsAsync(UserId, [new IdentityEstablishment(id, ["establishment_admin", "secretary"])]);

        var body = JsonNode.Parse(_server.Requests.Single(r => r.Method == "PUT").Body)!;
        body["attributes"]!["establishments"]![0]!.GetValue<string>().ShouldBe($"[{{\"id\":\"{id}\",\"roles\":[\"establishment_admin\",\"secretary\"]}}]");
    }

    [Fact]
    public async Task Given_NoEstablishment_When_Set_Then_AttributeIsAnEmptyJsonArray()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["attributes"] = new JsonObject { ["establishments"] = new JsonArray("[{\"id\":\"x\"}]") } });

        await Create().SetEstablishmentsAsync(UserId, []);

        JsonNode.Parse(_server.Requests.Single(r => r.Method == "PUT").Body)!["attributes"]!["establishments"]![0]!.GetValue<string>().ShouldBe("[]");
    }

    [Fact]
    public async Task Given_RoleNotYetAssigned_When_MfaRequired_Then_TheRoleIsAddedFromTheAvailableList()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.AvailableRoles = [new JsonObject { ["id"] = "role-1", ["name"] = "mfa_required" }, new JsonObject { ["id"] = "role-2", ["name"] = "verifier" }];

        await Create().SetMfaRequiredAsync(UserId, true);

        var post = _server.Requests.Single(r => r.Method == "POST" && r.Path.EndsWith("/role-mappings/realm"));
        var roles = JsonNode.Parse(post.Body)!.AsArray();
        roles.Count.ShouldBe(1);
        roles[0]!["name"]!.GetValue<string>().ShouldBe("mfa_required");
        _server.Requests.ShouldNotContain(r => r.Path.Contains("/roles/"));
    }

    [Fact]
    public async Task Given_RoleNotYetAssigned_When_MfaRequired_Then_TheRoleIsAddedThenTheSessionsAreClosed()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["attributes"] = new JsonObject { ["locale"] = new JsonArray("fr") } });
        _server.AvailableRoles = [new JsonObject { ["id"] = "role-1", ["name"] = "mfa_required" }];

        await Create().SetMfaRequiredAsync(UserId, true);

        // Ordre : marqueur posé, rôle attribué, sessions fermées, marqueur retiré.
        var user = $"/admin/realms/professionals/users/{UserId}";
        var writes = _server.Requests.Where(r => r.Method is "POST" or "PUT" && r.Path.StartsWith("/admin/")).ToList();
        writes.Select(r => $"{r.Method} {r.Path}").ShouldBe([$"PUT {user}", $"POST {user}/role-mappings/realm", $"POST {user}/logout", $"PUT {user}"]);
        writes[0].Body.ShouldContain("mfa_logout_pending");
        writes[3].Body.ShouldNotContain("mfa_logout_pending");
        var attributes = _server.Read(UserId)["attributes"]!.AsObject();
        attributes.ContainsKey("mfa_logout_pending").ShouldBeFalse("the marker is cleared once the sessions are closed");
        attributes["locale"]![0]!.GetValue<string>().ShouldBe("fr");
    }

    [Fact]
    public async Task Given_LogoutFailedAfterTheRoleWasAssigned_When_Replayed_Then_TheSessionsAreClosed()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.AvailableRoles = [new JsonObject { ["id"] = "role-1", ["name"] = "mfa_required" }];
        _server.LogoutStatus = HttpStatusCode.ServiceUnavailable;
        var admin = Create();
        await Should.ThrowAsync<IdentityAdminException>(() => admin.SetMfaRequiredAsync(UserId, true));
        _server.Read(UserId)["attributes"]!["mfa_logout_pending"]![0]!.GetValue<string>().ShouldBe("true", "kept until the sessions are closed");

        _server.LogoutStatus = HttpStatusCode.NoContent;
        _server.Requests.Clear();
        await admin.SetMfaRequiredAsync(UserId, true);

        _server.Requests.ShouldContain(r => r.Method == "POST" && r.Path.EndsWith("/logout"));
        _server.Requests.ShouldNotContain(r => r.Method == "POST" && r.Path.EndsWith("/role-mappings/realm"));
        _server.Read(UserId)["attributes"]!.AsObject().ContainsKey("mfa_logout_pending").ShouldBeFalse();
    }

    [Fact]
    public async Task Given_RoleAlreadyAssigned_When_MfaRequired_Then_NoSessionIsClosed()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.AssignedRoles = [new JsonObject { ["id"] = "role-1", ["name"] = "mfa_required" }];

        await Create().SetMfaRequiredAsync(UserId, true);

        _server.Requests.ShouldNotContain(r => r.Path.EndsWith("/logout"));
    }

    [Fact]
    public async Task Given_RoleAssigned_When_MfaNoLongerRequired_Then_NoSessionIsClosed()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.AssignedRoles = [new JsonObject { ["id"] = "role-1", ["name"] = "mfa_required" }];

        await Create().SetMfaRequiredAsync(UserId, false);

        _server.Requests.ShouldNotContain(r => r.Path.EndsWith("/logout"));
    }

    [Fact]
    public async Task Given_RoleAlreadyAssigned_When_MfaRequired_Then_NothingIsWritten()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.AssignedRoles = [new JsonObject { ["id"] = "role-1", ["name"] = "mfa_required" }];

        await Create().SetMfaRequiredAsync(UserId, true);

        _server.Requests.ShouldNotContain(r => (r.Method == "POST" || r.Method == "DELETE") && r.Path.Contains("role-mappings"));
    }

    [Fact]
    public async Task Given_RoleAssigned_When_MfaNoLongerRequired_Then_TheRoleIsRemoved()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });
        _server.AssignedRoles = [new JsonObject { ["id"] = "role-1", ["name"] = "mfa_required" }, new JsonObject { ["id"] = "role-3", ["name"] = "default-roles-professionals" }];

        await Create().SetMfaRequiredAsync(UserId, false);

        var delete = _server.Requests.Single(r => r.Method == "DELETE");
        JsonNode.Parse(delete.Body)!.AsArray().Select(role => role!["name"]!.GetValue<string>()).ShouldBe(["mfa_required"]);
    }

    [Fact]
    public async Task Given_RoleNotAssigned_When_MfaNoLongerRequired_Then_NothingIsWritten()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });

        await Create().SetMfaRequiredAsync(UserId, false);

        _server.Requests.ShouldNotContain(r => (r.Method == "POST" || r.Method == "DELETE") && r.Path.Contains("role-mappings"));
    }

    [Fact]
    public async Task Given_RoleMissingFromTheRealm_When_MfaRequired_Then_ExplicitFailure()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId });

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetMfaRequiredAsync(UserId, true));

        error.Message.ShouldContain("mfa_required");
    }

    [Fact]
    public async Task Given_UnknownUser_When_Setting_Then_FailureWithoutTheSecret()
    {
        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetProfessionalIdAsync("missing", Guid.NewGuid()));

        error.Message.ShouldNotContain(Secret);
        error.ToString().ShouldNotContain(Secret);
    }

    [Fact]
    public async Task Given_TokenEndpointRefuses_When_Setting_Then_FailureWithoutTheSecretAnywhere()
    {
        _server.TokenStatus = HttpStatusCode.Unauthorized;

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetProfessionalIdAsync(UserId, Guid.NewGuid()));

        error.ToString().ShouldNotContain(Secret);
        _logs.Text.ShouldNotContain(Secret);
    }

    [Fact]
    public async Task Given_KeycloakDown_When_Setting_Then_IdentityAdminException()
    {
        _server.Down = true;

        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create().SetEstablishmentsAsync(UserId, []));

        error.ToString().ShouldNotContain(Secret);
    }

    [Fact]
    public async Task Given_ExpiredTokenRefusedByTheApi_When_Setting_Then_TokenIsRenewedOnceAndTheCallRetried()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["attributes"] = new JsonObject() });
        _server.RejectToken = "token-1";

        await Create().SetProfessionalIdAsync(UserId, Guid.NewGuid());

        _server.Requests.Count(r => r.Path.EndsWith("/token")).ShouldBe(2);
        _server.Requests.ShouldContain(r => r.Method == "PUT" && r.Authorization == "Bearer token-2");
    }

    [Fact]
    public async Task Given_NoSecretConfigured_When_Setting_Then_ExplicitConfigurationFailure()
    {
        var error = await Should.ThrowAsync<IdentityAdminException>(() => Create(secret: "").SetProfessionalIdAsync(UserId, Guid.NewGuid()));

        error.Message.ShouldContain("Keycloak:Admin:ClientSecret");
        _server.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_SuccessfulCalls_When_Setting_Then_NothingSensitiveIsLogged()
    {
        _server.User(UserId, new JsonObject { ["id"] = UserId, ["email"] = "dr@example.org", ["attributes"] = new JsonObject() });
        var admin = Create();

        await admin.SetProfessionalIdAsync(UserId, Guid.NewGuid());

        _logs.Text.ShouldNotContain(Secret);
        _logs.Text.ShouldNotContain("token-1");
        _logs.Text.ShouldNotContain("dr@example.org");
    }

    /// <summary>Faux serveur Keycloak : jeton, lecture et écriture d'utilisateurs, rôles de realm.</summary>
    private sealed class FakeKeycloak : HttpMessageHandler
    {
        private readonly Dictionary<string, JsonNode> _users = [];
        private int _tokens;

        public List<RecordedRequest> Requests { get; } = [];
        public JsonObject[] AvailableRoles { get; set; } = [];
        public JsonObject[] AssignedRoles { get; set; } = [];
        public HttpStatusCode TokenStatus { get; set; } = HttpStatusCode.OK;
        public bool Down { get; set; }
        public string? RejectToken { get; set; }

        public HttpStatusCode LogoutStatus { get; set; } = HttpStatusCode.NoContent;

        public void User(string id, JsonObject user) => _users[id] = user;

        public JsonNode Read(string id) => _users[id];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(new RecordedRequest(request.Method.Method, path, body, request.Headers.Authorization?.ToString()));
            if (Down)
                throw new HttpRequestException("Connection refused.");

            if (path.EndsWith("/protocol/openid-connect/token"))
            {
                return TokenStatus != HttpStatusCode.OK
                    ? new HttpResponseMessage(TokenStatus)
                    : Json(new JsonObject { ["access_token"] = $"token-{++_tokens}", ["expires_in"] = 300, ["token_type"] = "Bearer" });
            }

            if (RejectToken is not null && request.Headers.Authorization?.Parameter == RejectToken)
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);

            const string prefix = "/admin/realms/professionals/users/";
            var rest = path[prefix.Length..];
            var userId = rest.Split('/')[0];
            if (!_users.TryGetValue(userId, out var user))
                return new HttpResponseMessage(HttpStatusCode.NotFound);

            if (rest == userId)
            {
                if (request.Method == HttpMethod.Put)
                {
                    _users[userId] = JsonNode.Parse(body)!;
                    return new HttpResponseMessage(HttpStatusCode.NoContent);
                }

                return Json(JsonNode.Parse(user.ToJsonString())!);
            }

            if (rest.EndsWith("/logout"))
                return new HttpResponseMessage(LogoutStatus);

            if (rest.EndsWith("/role-mappings/realm/available"))
                return Json(new JsonArray(AvailableRoles.Select(role => (JsonNode)JsonNode.Parse(role.ToJsonString())!).ToArray()));
            if (rest.EndsWith("/role-mappings/realm"))
            {
                if (request.Method == HttpMethod.Get)
                    return Json(new JsonArray(AssignedRoles.Select(role => (JsonNode)JsonNode.Parse(role.ToJsonString())!).ToArray()));

                // Comme Keycloak : un rôle attribué quitte la liste des rôles disponibles.
                if (request.Method == HttpMethod.Post)
                {
                    var added = JsonNode.Parse(body)!.AsArray().Select(role => (JsonObject)JsonNode.Parse(role!.ToJsonString())!).ToArray();
                    AssignedRoles = [.. AssignedRoles, .. added];
                    AvailableRoles = AvailableRoles.Where(role => added.All(a => a["name"]!.GetValue<string>() != role["name"]!.GetValue<string>())).ToArray();
                }

                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json(JsonNode node) =>
            new(HttpStatusCode.OK) { Content = new StringContent(node.ToJsonString(), Encoding.UTF8, "application/json") };
    }

    private sealed record RecordedRequest(string Method, string Path, string Body, string? Authorization);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly List<string> _lines = [];

        public string Text => string.Join('\n', _lines);

        public ILogger CreateLogger(string categoryName) => new Capturing(_lines);

        public void Dispose()
        {
        }

        private sealed class Capturing(List<string> lines) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                lines.Add(formatter(state, exception) + exception);
        }
    }
}
