using System.Net;
using System.Text.Json.Nodes;

namespace Offero.Api.IntegrationTests;

internal static class JsonHelpers
{
    public static async Task<JsonNode> GetJsonAsync(this HttpClient client, string url, string? language = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonNode.Parse(body)!;
    }

    public static Guid[] Ids(this JsonNode result) =>
        result["items"]!.AsArray().Select(i => Guid.Parse(i!["id"]!.GetValue<string>())).ToArray();
}
