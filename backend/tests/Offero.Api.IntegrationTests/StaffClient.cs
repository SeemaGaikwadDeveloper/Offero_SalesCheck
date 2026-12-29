using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Offero.Api.IntegrationTests;

/// <summary>HttpClient helpers for cookie login and the antiforgery header.</summary>
internal static class StaffClient
{
    public const string AdminEmail = "admin@offero.local";
    public const string AdminPassword = "Test-Only-Admin-Pw1";
    public const string EditorEmail = "editor@offero.local";
    public const string EditorPassword = "Test-Only-Editor-Pw1";

    public static async Task RefreshAntiforgeryAsync(this HttpClient client)
    {
        var token = (await client.GetFromJsonAsync<JsonNode>("/api/v1/auth/antiforgery"))!["token"]!.GetValue<string>();
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", token);
    }

    public static async Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password)
    {
        await client.RefreshAntiforgeryAsync();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        await client.RefreshAntiforgeryAsync(); // tokens are bound to the signed-in user
        return response;
    }

    public static async Task<HttpClient> SignedInAsync(this OfferoApiFactory factory, string email, string password)
    {
        var client = factory.CreateClient();
        var response = await client.LoginAsync(email, password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return client;
    }

    public static async Task<JsonNode> ReadJsonAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(expected, body);
        return JsonNode.Parse(body)!;
    }
}
