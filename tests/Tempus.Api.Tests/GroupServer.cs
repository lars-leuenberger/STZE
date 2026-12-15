using System.Text.Json;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

internal static class GroupServer
{
    public const string Month = "2026-11";

    public static TempusApiClient NewClient() => new(
        TestConfig.Require("TEMPUS_BASE_URL"),
        TestConfig.Require("TEMPUS_ENTRANCE_USER"),
        TestConfig.Require("TEMPUS_ENTRANCE_PASSWORD"));

    public static async Task<TempusApiClient> LoginAsync(string login)
    {
        var client = NewClient();
        var response = await client.LoginAsync(login, TestConfig.Require("TEMPUS_GROUP_PASSWORD"));
        Assert.True(response.IsSuccessStatusCode, $"Login of {login} failed: {(int)response.StatusCode}");
        return client;
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    public static async Task<JsonElement> ReadStateAsync(TempusApiClient client, int? person = null)
    {
        var query = person is null ? $"month={Month}" : $"person={person}&month={Month}";
        var response = await client.GetAsync($"/api/state?{query}");
        AssertAllowed(response, "Read state");
        return await ReadJsonAsync(response);
    }

    public static async Task<int> PersonIdAsync(TempusApiClient hr, string login)
    {
        var state = await ReadStateAsync(hr);
        var person = state.GetProperty("people").EnumerateArray()
            .FirstOrDefault(p => string.Equals(p.GetProperty("login").GetString(), login, StringComparison.OrdinalIgnoreCase));
        Assert.True(person.ValueKind == JsonValueKind.Object, $"Account {login} not found on the group server");
        return person.GetProperty("id").GetInt32();
    }

    public static async Task<int> AbsenceIdAsync(TempusApiClient hr)
    {
        var people = (await ReadStateAsync(hr)).GetProperty("people").EnumerateArray().Select(p => p.GetProperty("id").GetInt32());
        foreach (var id in people)
        {
            var absences = (await ReadStateAsync(hr, id)).GetProperty("absences").EnumerateArray();
            foreach (var absence in absences)
                return absence.GetProperty("id").GetInt32();
        }
        Assert.Fail("No absence request found on the group server");
        return 0;
    }

    public static string[] ProjectNames(JsonElement report) => report.GetProperty("projekte").EnumerateArray()
        .Select(p => p.GetProperty("name").GetString()!).Order().ToArray();

    public static string[] AllProjectNames(JsonElement state) => state.GetProperty("projects").EnumerateArray()
        .Select(p => p.GetProperty("name").GetString()!).Order().ToArray();

    public static string[] LeadProjectNames(JsonElement state, int personId) => state.GetProperty("projects").EnumerateArray()
        .Where(p => p.GetProperty("leadId").ValueKind == JsonValueKind.Number && p.GetProperty("leadId").GetInt32() == personId)
        .Select(p => p.GetProperty("name").GetString()!).Order().ToArray();

    public static object NewAccount(string login) => new
    {
        name = login,
        login,
        password = TestConfig.Require("TEMPUS_GROUP_PASSWORD"),
        role = "Mitarbeit",
        start = "2026-11-01",
        opening = 0,
        minutes = new[] { 480, 480, 480, 480, 480, 0, 0 },
    };

    public static object CurrentPlan(JsonElement state)
    {
        var plan = state.GetProperty("plans").EnumerateArray().Last();
        return new
        {
            since = plan.GetProperty("since").GetString(),
            minutes = plan.GetProperty("tage").EnumerateArray().Select(d => d.GetInt32()).ToArray(),
        };
    }

    public static string Clock(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    public static void AssertAllowed(HttpResponseMessage response, string step) =>
        Assert.True(response.IsSuccessStatusCode, $"{step}: must be allowed, got {(int)response.StatusCode}");

    public static void AssertDenied(HttpResponseMessage response, string step) =>
        Assert.False(response.IsSuccessStatusCode, $"{step}: must be rejected, got {(int)response.StatusCode}");
}
