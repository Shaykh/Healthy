using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Infrastructure.Storage;
using Healthy.Compliance.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using static Healthy.Compliance.IntegrationTests.Infrastructure.ComplianceTestSupport;

namespace Healthy.Compliance.IntegrationTests.Api;

/// <summary>
/// Scénarios des routes <c>uploadVerificationDocument</c>, <c>listVerificationDocuments</c> et <c>getVerificationDocument</c> sur PostgreSQL
/// (itération 12, tâche 5 ; D4, D5). Le magasin d'objets est le simulateur ; l'API est démarrée sans courtier.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class DocumentsApiTests(PostgreSqlFixture postgres)
{
    private async Task<(ComplianceApiFactory Factory, string Connection)> StartAsync()
    {
        var connection = await postgres.CreateDatabaseAsync("compliance_api_it");
        return (new ComplianceApiFactory(connection), connection);
    }

    /// <summary>Dépôt par un professionnel : 201, objet rangé sous une clé aléatoire sans le nom du fichier, nom assaini, événement en outbox sans nom de fichier.</summary>
    [Fact]
    public async Task Given_ProfessionalUploadsPdf_When_Posted_Then_CreatedWithRandomObjectKeyAndOutboxEvent()
    {
        var (factory, connection) = await StartAsync();
        await using var _ = factory;
        var professionalId = Guid.NewGuid();
        var client = factory.CreateClient().AsProfessional(professionalId);

        var response = await client.SendAsync(UploadRequest(UploadForm(Pdf, "../../Mon diplôme.pdf", "application/pdf", "diploma", professionalId)));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("kind").GetString().ShouldBe("diploma");
        body.GetProperty("subjectKind").GetString().ShouldBe("professional");
        body.GetProperty("subjectId").GetGuid().ShouldBe(professionalId);
        body.GetProperty("fileName").GetString()!.ShouldNotContain("/");
        body.GetProperty("fileName").GetString()!.ShouldNotContain("..");

        var store = (SimulatorDocumentStore)factory.Services.GetRequiredService<IDocumentStore>();
        store.Count.ShouldBe(1);
        store.Keys.Single().ShouldNotContain("diplome", Case.Insensitive);

        var payload = await ScalarAsync<string>(connection, "SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.verification-document-added'");
        payload.ShouldNotContain(".pdf", Case.Insensitive);
        payload.ShouldContain(professionalId.ToString());
    }

    /// <summary>Types refusés (signature, pas l'extension) et fichier trop gros : erreurs stables.</summary>
    [Theory]
    [InlineData("text", "compliance.unsupported_file_type")]
    [InlineData("large", "compliance.file_too_large")]
    public async Task Given_InvalidFile_When_Posted_Then_ProblemWithStableCode(string scenario, string code)
    {
        var (factory, _) = await StartAsync();
        await using var _ = factory;
        var professionalId = Guid.NewGuid();
        var client = factory.CreateClient().AsProfessional(professionalId);
        var content = scenario == "large" ? [.. Pdf, .. new byte[(10 * 1024 * 1024) + 1]] : "just text, not a PDF"u8.ToArray();
        var name = scenario == "large" ? "big.pdf" : "fake.pdf";

        var response = await client.SendAsync(UploadRequest(UploadForm(content, name, "application/pdf", "diploma", professionalId)));

        response.IsSuccessStatusCode.ShouldBeFalse();
        (await response.Content.ReadAsStringAsync()).ShouldContain(code);
        ((SimulatorDocumentStore)factory.Services.GetRequiredService<IDocumentStore>()).Count.ShouldBe(0);
    }

    /// <summary>
    /// Limite de corps du dépôt (D5, décision du point d'arrêt 3) : 12 Mio portés par les métadonnées de la route (le serveur de test en mémoire n'applique pas la limite, Kestrel
    /// la refuse par 413 en exploitation) ; un corps de 12 Mio + 1 n'écrit rien.
    /// </summary>
    [Fact]
    public async Task Given_RequestBodyOverTwelveMebibytes_When_Posted_Then_TheRouteLimitIsTwelveMebibytesAndNothingIsWritten()
    {
        var (factory, _) = await StartAsync();
        await using var _ = factory;
        var uploads = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { ActionName: "Upload" })
            .ToList();
        uploads.ShouldNotBeEmpty();
        uploads.ShouldAllBe(endpoint => endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize == 12L * 1024 * 1024);
        var professionalId = Guid.NewGuid();
        var client = factory.CreateClient().AsProfessional(professionalId);

        var response = await client.SendAsync(UploadRequest(UploadForm(new byte[(12 * 1024 * 1024) + 1], "huge.pdf", "application/pdf", "diploma", professionalId)));

        response.IsSuccessStatusCode.ShouldBeFalse();
        ((SimulatorDocumentStore)factory.Services.GetRequiredService<IDocumentStore>()).Count.ShouldBe(0);
    }

    /// <summary>Déposer pour un autre professionnel : 404 (hors portée), rien d'écrit.</summary>
    [Fact]
    public async Task Given_OtherProfessionalSubject_When_Posted_Then_NotFound()
    {
        var (factory, _) = await StartAsync();
        await using var _ = factory;
        var client = factory.CreateClient().AsProfessional(Guid.NewGuid());

        var response = await client.SendAsync(UploadRequest(UploadForm(Pdf, "a.pdf", "application/pdf", "diploma", Guid.NewGuid())));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ((SimulatorDocumentStore)factory.Services.GetRequiredService<IDocumentStore>()).Count.ShouldBe(0);
    }

    /// <summary>Sans <c>Idempotency-Key</c> : refus ; rejeu avec la même clé : même réponse, un seul document.</summary>
    [Fact]
    public async Task Given_IdempotencyKey_When_ReplayedOrMissing_Then_SingleDocumentAndRejectionWithoutKey()
    {
        var (factory, connection) = await StartAsync();
        await using var _ = factory;
        var professionalId = Guid.NewGuid();
        var client = factory.CreateClient().AsProfessional(professionalId);

        var withoutKey = await client.PostAsync("/api/v1/documents", UploadForm(Pdf, "a.pdf", "application/pdf", "diploma", professionalId));
        withoutKey.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var key = Guid.NewGuid();
        // Un rejeu renvoie les mêmes octets (même frontière multipart) : une nouvelle frontière changerait l'empreinte du corps (422 idempotency.key_reused).
        var form = UploadForm(Pdf, "a.pdf", "application/pdf", "diploma", professionalId);
        var bytes = await form.ReadAsByteArrayAsync();
        HttpContent SameBody()
        {
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = form.Headers.ContentType;
            return content;
        }

        var first = await client.SendAsync(UploadRequest(SameBody(), key));
        var second = await client.SendAsync(UploadRequest(SameBody(), key));

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ScalarAsync<long>(connection, "SELECT count(*) FROM verification_documents")).ShouldBe(1);
    }

    /// <summary>
    /// Liste et lien : le propriétaire lit sans journalisation ; un vérificateur lit avec une entrée <c>read-document(s)</c> dans le journal (D4) ;
    /// un autre professionnel reçoit 404 identique à un document inconnu.
    /// </summary>
    [Fact]
    public async Task Given_UploadedDocument_When_ReadByOwnerVerifierAndStranger_Then_AccessRulesAndAuditApply()
    {
        var (factory, connection) = await StartAsync();
        await using var _ = factory;
        var professionalId = Guid.NewGuid();
        var owner = factory.CreateClient().AsProfessional(professionalId);
        var created = await owner.SendAsync(UploadRequest(UploadForm(Png, "id.png", "image/png", "identity", professionalId)));
        var documentId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var ownList = await owner.GetAsync($"/api/v1/documents?subjectId={professionalId}");
        ownList.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.GetAsync($"/api/v1/documents/{documentId}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ScalarAsync<long>(connection, "SELECT count(*) FROM admin_audit_log")).ShouldBe(0);

        var verifier = factory.CreateClient().AsPlatform("verifier");
        var verifierList = await verifier.GetAsync($"/api/v1/documents?subjectId={professionalId}");
        verifierList.StatusCode.ShouldBe(HttpStatusCode.OK);
        var link = await verifier.GetAsync($"/api/v1/documents/{documentId}");
        link.StatusCode.ShouldBe(HttpStatusCode.OK);
        var linkBody = await link.Content.ReadFromJsonAsync<JsonElement>();
        linkBody.GetProperty("url").GetString().ShouldNotBeNullOrEmpty();
        (await ScalarAsync<long>(connection, "SELECT count(*) FROM admin_audit_log WHERE action = 'read-document' AND subject_id = @id AND actor_id = 'kc-verifier'", ("id", documentId.ToString()))).ShouldBe(1);
        (await ScalarAsync<long>(connection, "SELECT count(*) FROM admin_audit_log WHERE action = 'read-documents'")).ShouldBe(1);

        var stranger = factory.CreateClient().AsProfessional(Guid.NewGuid());
        var foreign = await stranger.GetAsync($"/api/v1/documents/{documentId}");
        var unknown = await stranger.GetAsync($"/api/v1/documents/{Guid.NewGuid()}");
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>Administrateur de l'établissement actif : dépose pour l'établissement ; un simple membre ou un autre établissement : 404.</summary>
    [Fact]
    public async Task Given_EstablishmentSubject_When_PostedByAdminOrMember_Then_OnlyAdminOfActiveEstablishmentSucceeds()
    {
        var (factory, _) = await StartAsync();
        await using var _ = factory;
        var establishmentId = Guid.NewGuid();

        var admin = factory.CreateClient().AsEstablishmentAdmin(establishmentId);
        var ok = await admin.SendAsync(UploadRequest(UploadForm(Pdf, "auth.pdf", "application/pdf", "establishment_authorisation", establishmentId)));
        ok.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("subjectKind").GetString().ShouldBe("establishment");

        var member = factory.CreateClient().AsEstablishmentAdmin(establishmentId, "secretary");
        var denied = await member.SendAsync(UploadRequest(UploadForm(Pdf, "auth.pdf", "application/pdf", "establishment_authorisation", establishmentId)));
        denied.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var otherEstablishment = await admin.SendAsync(UploadRequest(UploadForm(Pdf, "auth.pdf", "application/pdf", "establishment_authorisation", Guid.NewGuid())));
        otherEstablishment.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
