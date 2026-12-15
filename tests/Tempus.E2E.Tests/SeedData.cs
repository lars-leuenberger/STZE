using System.Net;
using System.Text.Json;
using Tempus.TestSupport;

namespace Tempus.E2E.Tests;

internal static class SeedData
{
    public const string Project = "Kundenportal";

    public static async Task<TempusApiClient> SignInAsync(string baseUrl, string login)
    {
        var api = new TempusApiClient(baseUrl);
        var response = await api.LoginAsync(login, TestConfig.DemoPassword);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return api;
    }

    public static async Task CreatePersonAsync(string baseUrl, string login, string name, string start)
    {
        using var admin = await SignInAsync(baseUrl, "admin");
        var response = await admin.PostAsync("/api/people", new
        {
            name,
            login,
            password = TestConfig.DemoPassword,
            role = "Mitarbeit",
            start,
            opening = 0,
            minutes = new[] { 480, 480, 480, 480, 480, 0, 0 },
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    public static async Task<int> PersonIdAsync(string baseUrl, string login)
    {
        using var admin = await SignInAsync(baseUrl, "admin");
        var state = await ReadStateAsync(admin);
        return state.GetProperty("people").EnumerateArray()
            .First(p => p.GetProperty("login").GetString() == login)
            .GetProperty("id").GetInt32();
    }

    public static async Task CreateEntryAsync(string baseUrl, string login, string day, string from, string to, int pause)
    {
        using var api = await SignInAsync(baseUrl, login);
        var state = await ReadStateAsync(api);
        var projectId = state.GetProperty("projects").EnumerateArray()
            .First(p => p.GetProperty("name").GetString() == Project)
            .GetProperty("id").GetInt32();
        var response = await api.PostAsync("/api/entries", new { day, from, to, pause, projectId, note = "" });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    public static async Task CloseMonthAsync(string baseUrl, string login, string month)
    {
        var personId = await PersonIdAsync(baseUrl, login);
        using var hr = await SignInAsync(baseUrl, "hr");
        var response = await hr.PostAsync($"/api/people/{personId}/close", new { month, closed = true });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<JsonElement> ReadStateAsync(TempusApiClient api)
    {
        var response = await api.GetAsync("/api/state");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }
}
