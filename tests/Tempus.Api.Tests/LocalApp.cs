using System.Globalization;
using System.Net;
using System.Text.Json;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

/// <summary>One booking as the journal returns it.</summary>
internal sealed record Entry(int Id, string Day, int FromMin, int ToMin, int Pause, int ProjectId, string Note)
{
    public int Net => ToMin - FromMin - Pause;
}

/// <summary>Helpers for the API tests against the local instance (no secrets, only the demo password of the instance).</summary>
internal static class LocalApp
{
    public const string Month = "2026-11";
    public static readonly int[] FullTime = [480, 480, 480, 480, 480, 0, 0];

    public static async Task<TempusApiClient> SignInAsync(string baseUrl, string login, string? password = null)
    {
        var api = new TempusApiClient(baseUrl);
        var response = await api.LoginAsync(login, password ?? TestConfig.DemoPassword);
        AssertAccepted(response, $"Login of {login}");
        return api;
    }

    /// <summary>Creates an employee through admin and returns the person id.</summary>
    public static async Task<int> CreatePersonAsync(string baseUrl, string login, string start, int opening = 0,
        int[]? plan = null, string role = "Mitarbeit")
    {
        using var admin = await SignInAsync(baseUrl, "admin");
        var response = await admin.PostAsync("/api/people", NewAccount(login, start, opening, plan, role));
        AssertAccepted(response, $"Create account {login}");
        return await PersonIdAsync(admin, login);
    }

    public static object NewAccount(string login, string start = "2026-10-01", int opening = 0, int[]? plan = null,
        string role = "Mitarbeit", string? password = null) => new
    {
        name = $"Test {login}",
        login,
        password = password ?? TestConfig.DemoPassword,
        role,
        start,
        opening,
        minutes = plan ?? FullTime,
    };

    public static async Task<int> PersonIdAsync(TempusApiClient admin, string login)
    {
        var state = await ReadStateAsync(admin);
        return state.GetProperty("people").EnumerateArray()
            .First(p => string.Equals(p.GetProperty("login").GetString(), login, StringComparison.OrdinalIgnoreCase))
            .GetProperty("id").GetInt32();
    }

    public static async Task<int> CreateProjectAsync(TempusApiClient admin, string name)
    {
        AssertAccepted(await admin.PostAsync("/api/projects", new { name }), $"Create project {name}");
        return await ProjectIdAsync(admin, name);
    }

    public static async Task<int> ProjectIdAsync(TempusApiClient api, string name)
    {
        var state = await ReadStateAsync(api);
        return state.GetProperty("projects").EnumerateArray()
            .First(p => p.GetProperty("name").GetString() == name)
            .GetProperty("id").GetInt32();
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    /// <summary>Reads /api/state; without a person the state of the signed-in user, otherwise the one of that person.</summary>
    public static async Task<JsonElement> ReadStateAsync(TempusApiClient api, int? person = null, string? month = null)
    {
        var query = person is null ? $"month={month ?? Month}" : $"person={person}&month={month ?? Month}";
        var response = await api.GetAsync($"/api/state?{query}");
        AssertAccepted(response, "Read state");
        return await ReadJsonAsync(response);
    }

    public static async Task<Entry[]> EntriesAsync(TempusApiClient api, int? person = null, params string[] months)
    {
        var entries = new List<Entry>();
        foreach (var month in months.Length == 0 ? [Month] : months.Distinct())
            entries.AddRange((await ReadStateAsync(api, person, month)).GetProperty("entries").EnumerateArray().Select(ToEntry));
        return entries.OrderBy(e => e.Day).ThenBy(e => e.FromMin).ToArray();
    }

    private static Entry ToEntry(JsonElement e) => new(
        e.GetProperty("id").GetInt32(), e.GetProperty("day").GetString()!, e.GetProperty("fromMin").GetInt32(),
        e.GetProperty("toMin").GetInt32(), e.GetProperty("pause").GetInt32(), e.GetProperty("projectId").GetInt32(),
        e.GetProperty("note").GetString()!);

    public static object EntryBody(string day, string from, string to, int projectId, int pause = 0, string note = "") =>
        new { day, from, to, pause, projectId, note };

    public static Task<HttpResponseMessage> SaveEntryAsync(TempusApiClient api, string day, string from, string to,
        int projectId, int pause = 0, string note = "") =>
        api.PostAsync("/api/entries", EntryBody(day, from, to, projectId, pause, note));

    public static Task<HttpResponseMessage> ChangeEntryAsync(TempusApiClient api, int id, string day, string from, string to,
        int projectId, int pause = 0, string note = "") =>
        api.PutAsync($"/api/entries/{id}", EntryBody(day, from, to, projectId, pause, note));

    public static async Task AddEntryAsync(TempusApiClient api, string day, string from, string to, int projectId,
        int pause = 0, string note = "") =>
        AssertAccepted(await SaveEntryAsync(api, day, from, to, projectId, pause, note), $"Save booking {day} {from}-{to}");

    public static Task<HttpResponseMessage> RequestAbsenceAsync(TempusApiClient api, string von, string bis,
        string kind = "Ferien", string note = "") =>
        api.PostAsync("/api/absences", new { von, bis, kind, note });

    public static async Task<int> AbsenceIdAsync(TempusApiClient api, int person, string von, string status)
    {
        var state = await ReadStateAsync(api, person);
        return state.GetProperty("absences").EnumerateArray()
            .First(a => a.GetProperty("von").GetString() == von && a.GetProperty("status").GetString() == status)
            .GetProperty("id").GetInt32();
    }

    public static Task<HttpResponseMessage> DecideAsync(TempusApiClient api, int absenceId, string status) =>
        api.PutAsync($"/api/absences/{absenceId}", new { status });

    /// <summary>Requests an absence as the person and lets the decider approve or reject it.</summary>
    public static async Task RequestAndDecideAsync(TempusApiClient person, int personId, TempusApiClient decider,
        string von, string bis, string kind, string status)
    {
        AssertAccepted(await RequestAbsenceAsync(person, von, bis, kind), $"Request {kind} {von}");
        var id = await AbsenceIdAsync(decider, personId, von, "Beantragt");
        AssertAccepted(await DecideAsync(decider, id, status), $"Decide {kind} {von}: {status}");
    }

    public static Task<HttpResponseMessage> CloseMonthAsync(TempusApiClient hr, int personId, string month, bool closed = true) =>
        hr.PostAsync($"/api/people/{personId}/close", new { month, closed });

    /// <summary>The day row of the month evaluation (plan, target, work, credit, difference).</summary>
    public static JsonElement DayRow(JsonElement state, string day) =>
        state.GetProperty("days").EnumerateArray().First(d => d.GetProperty("day").GetString() == day);

    public static async Task<JsonElement> ProjectReportAsync(TempusApiClient api, string month = Month)
    {
        var response = await api.GetAsync($"/api/project-report?month={month}");
        AssertAccepted(response, "Read project report");
        return await ReadJsonAsync(response);
    }

    public static JsonElement ReportProject(JsonElement report, string name) =>
        report.GetProperty("projekte").EnumerateArray().First(p => p.GetProperty("name").GetString() == name);

    /// <summary>
    /// Employee with 15 booked workdays, three paid absence days, one unpaid day and one rejected request in November 2026:
    /// work 7260, credit 1440, target 9600 and unpaid 480 minutes.
    /// </summary>
    public static async Task<int> SeedAbsenceMonthAsync(string baseUrl, string login)
    {
        var personId = await CreatePersonAsync(baseUrl, login, "2026-11-01");
        using var person = await SignInAsync(baseUrl, login);
        using var hr = await SignInAsync(baseUrl, "hr");
        var projectId = await ProjectIdAsync(person, "Kundenportal");

        string[] fullDays = ["02", "03", "04", "05", "06", "09", "16", "17", "18", "19", "23", "24", "25", "26", "27"];
        foreach (var day in fullDays) await AddEntryAsync(person, $"2026-11-{day}", "08:00", "16:00", projectId);
        await AddEntryAsync(person, "2026-11-20", "08:00", "09:00", projectId);

        await RequestAndDecideAsync(person, personId, hr, "2026-11-10", "2026-11-11", "Ferien", "Bewilligt");
        await RequestAndDecideAsync(person, personId, hr, "2026-11-12", "2026-11-12", "Krankheit", "Bewilligt");
        await RequestAndDecideAsync(person, personId, hr, "2026-11-13", "2026-11-13", "Unbezahlter Urlaub", "Bewilligt");
        await RequestAndDecideAsync(person, personId, hr, "2026-11-20", "2026-11-20", "Ferien", "Abgelehnt");
        return personId;
    }

    public static void AssertAccepted(HttpResponseMessage response, string what) =>
        Assert.True(response.IsSuccessStatusCode, $"{what}: expected 2xx but got {(int)response.StatusCode} {Body(response)}");

    /// <summary>A business rule rejection: status 400 and, if given, a keyword in the error message.</summary>
    public static async Task AssertRejectedAsync(HttpResponseMessage response, string what, string? keyword = null)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{what}: expected 400 but got {(int)response.StatusCode} {body}");
        if (keyword != null)
            Assert.True(body.Contains(keyword, StringComparison.OrdinalIgnoreCase), $"{what}: message does not mention '{keyword}': {body}");
    }

    public static void AssertForbidden(HttpResponseMessage response, string what) =>
        Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{what}: expected 403 but got {(int)response.StatusCode} {Body(response)}");

    private static string Body(HttpResponseMessage response) => response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
}

/// <summary>The clock of the local instance is the clock of this machine (A-12).</summary>
internal static class TestClock
{
    public static string Iso(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string Today => Iso(DateTime.Now);
    public static string CurrentMonth => DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static int MinuteOfDay => DateTime.Now.Hour * 60 + DateTime.Now.Minute;

    public static string Clock(int minute) => $"{minute / 60:00}:{minute % 60:00}";

    /// <summary>Starts a new minute window when less than the given number of seconds are left in the current minute.</summary>
    public static async Task WaitForMinuteStartAsync(int latestSecond)
    {
        if (DateTime.Now.Second > latestSecond)
            await Task.Delay(TimeSpan.FromSeconds(61 - DateTime.Now.Second));
    }
}
