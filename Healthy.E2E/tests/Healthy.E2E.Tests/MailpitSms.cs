using System.Net;
using System.Text.Json;
using Healthy.E2E.Tests.Seed;
using Shouldly;

namespace Healthy.E2E.Tests;

/// <summary>SMS simulés déposés par Notification dans Mailpit (destinataire <c>&lt;numéro sans +&gt;@sms.seneya.local</c>).</summary>
public static class MailpitSms
{
    private static string Base => (Environment.GetEnvironmentVariable("E2E__MailpitBaseUrl") ?? "http://localhost:8025").TrimEnd('/');

    /// <summary>Attend au moins <paramref name="count"/> SMS pour ce numéro et renvoie leurs textes, du plus récent au plus ancien.</summary>
    public static async Task<IReadOnlyList<string>> WaitForAsync(string phone, int count)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        return await SeedWait.UntilAsync(
            $"{count} SMS in Mailpit",
            () => ReadAsync(client, phone),
            texts => texts.Count >= count,
            texts => $"{texts.Count} SMS");
    }

    private static async Task<IReadOnlyList<string>> ReadAsync(HttpClient client, string phone)
    {
        using var search = await client.GetAsync($"{Base}/api/v1/search?query={Uri.EscapeDataString($"to:{phone.TrimStart('+')}@sms.seneya.local")}");
        search.StatusCode.ShouldBe(HttpStatusCode.OK);
        var texts = new List<string>();
        foreach (var message in (await ProfessionalPublisher.ReadAsync(search)).GetProperty("messages").EnumerateArray())
        {
            using var detail = await client.GetAsync($"{Base}/api/v1/message/{message.GetProperty("ID").GetString()}");
            detail.StatusCode.ShouldBe(HttpStatusCode.OK);
            texts.Add((await ProfessionalPublisher.ReadAsync(detail)).GetProperty("Text").GetString()?.Trim() ?? string.Empty);
        }

        return texts;
    }
}
