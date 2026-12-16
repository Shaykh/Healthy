using System.Text.Json;
using Npgsql;

namespace Healthy.Compliance.IntegrationTests.Infrastructure;

/// <summary>Aides communes aux tests d'intégration de Compliance : en-têtes d'identité et requêtes SQL de vérification.</summary>
public static class ComplianceTestSupport
{
    /// <summary>Signature d'un fichier PDF minimal.</summary>
    public static readonly byte[] Pdf = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();

    /// <summary>Signature PNG suivie de quelques octets.</summary>
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    /// <summary>Client HTTP identifié comme professionnel (rôle <c>professional</c>, claim <c>professional_id</c>).</summary>
    public static HttpClient AsProfessional(this HttpClient client, Guid professionalId)
    {
        client.DefaultRequestHeaders.Remove(ClaimsTestAuthenticationHandler.RolesHeader);
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.RolesHeader, "professional");
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.SubjectHeader, $"kc-{professionalId:N}");
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.ProfessionalHeader, professionalId.ToString());
        return client;
    }

    /// <summary>Client HTTP identifié comme patient (rôle <c>patient</c>, claim <c>patient_id</c>).</summary>
    public static HttpClient AsPatient(this HttpClient client, Guid patientId)
    {
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.RolesHeader, "patient");
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.SubjectHeader, $"kc-patient-{patientId:N}");
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.PatientHeader, patientId.ToString());
        return client;
    }

    /// <summary>Client HTTP identifié comme administrateur d'un établissement (établissement actif dans l'en-tête).</summary>
    public static HttpClient AsEstablishmentAdmin(this HttpClient client, Guid establishmentId, params string[] establishmentRoles)
    {
        var roles = establishmentRoles.Length == 0 ? ["establishment_admin"] : establishmentRoles;
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.RolesHeader, "professional");
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.SubjectHeader, $"kc-admin-{establishmentId:N}");
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.ProfessionalHeader, Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add(
            ClaimsTestAuthenticationHandler.EstablishmentsHeader,
            JsonSerializer.Serialize(new[] { new { id = establishmentId, roles } }));
        client.DefaultRequestHeaders.Add("X-Establishment-Id", establishmentId.ToString());
        return client;
    }

    /// <summary>Client HTTP identifié comme agent de plateforme (<paramref name="platformRole"/> : <c>verifier</c> ou <c>platform_admin</c>).</summary>
    public static HttpClient AsPlatform(this HttpClient client, string platformRole, string subject = "kc-verifier")
    {
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.RolesHeader, platformRole);
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.PlatformRolesHeader, platformRole);
        client.DefaultRequestHeaders.Add(ClaimsTestAuthenticationHandler.SubjectHeader, subject);
        return client;
    }

    /// <summary>Formulaire multipart de dépôt.</summary>
    public static MultipartFormDataContent UploadForm(byte[] content, string fileName, string contentType, string kind, Guid subjectId)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent
        {
            { file, "file", fileName },
            { new StringContent(kind), "kind" },
            { new StringContent(subjectId.ToString()), "subjectId" }
        };
    }

    /// <summary>Requête de dépôt avec une <c>Idempotency-Key</c>.</summary>
    public static HttpRequestMessage UploadRequest(HttpContent form, Guid? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/documents") { Content = form };
        request.Headers.Add("Idempotency-Key", (idempotencyKey ?? Guid.NewGuid()).ToString());
        return request;
    }

    /// <summary>Exécute un scalaire SQL sur la base (connexion fournie).</summary>
    public static async Task<T> ScalarAsync<T>(string connectionString, string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
