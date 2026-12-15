using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Microsoft.Data.Sqlite;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class TimerApiTests(TempusAppFixture app)
{
    private const string Project = "Kundenportal";

    [TimeOfDayFact("00:05", "23:55", DisplayName = "TC-014 Stempeluhr: starten, doppelt starten, verwerfen und nach einer vollen Minute stoppen")]
    [Trait("TC", "TC-014")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [Trait("Testziel", "Z-03")]
    [Trait("Risiko", "R-03")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task Timer_StartDiscardAndStop_BooksOnlyAfterAFullMinute()
    {
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-014", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-014");
        var projectId = await LocalApp.ProjectIdAsync(api, Project);
        var month = TestClock.CurrentMonth;

        // 1-4: start, second start is rejected, discard leaves no booking
        LocalApp.AssertAccepted(await api.PostAsync("/api/timer/start", new { projectId, note = "TC-014" }), "Start timer");
        await LocalApp.AssertRejectedAsync(await api.PostAsync("/api/timer/start", new { projectId, note = "TC-014" }), "Second start", "läuft bereits");
        LocalApp.AssertAccepted(await api.DeleteAsync("/api/timer"), "Discard timer");
        var afterDiscard = await LocalApp.ReadStateAsync(api, null, month);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, afterDiscard.GetProperty("timer").ValueKind);
        Assert.DoesNotContain(await LocalApp.EntriesAsync(api, null, month), e => e.Day == TestClock.Today);

        // 5-6: stopping within the starting minute is rejected, the timer keeps running
        await TestClock.WaitForMinuteStartAsync(latestSecond: 40);
        LocalApp.AssertAccepted(await api.PostAsync("/api/timer/start", new { projectId, note = "TC-014" }), "Start timer");
        var started = (await LocalApp.ReadStateAsync(api, null, month)).GetProperty("timer").GetProperty("fromMin").GetInt32();
        await LocalApp.AssertRejectedAsync(await api.PostAsync("/api/timer/stop", new { pause = 0 }), "Immediate stop", "Zeitminute");
        Assert.Equal(started, (await LocalApp.ReadStateAsync(api, null, month)).GetProperty("timer").GetProperty("fromMin").GetInt32());

        // 7-9: stopping after 61 seconds books from the stored start
        await Task.Delay(TimeSpan.FromSeconds(61));
        LocalApp.AssertAccepted(await api.PostAsync("/api/timer/stop", new { pause = 0 }), "Stop timer");
        var booking = Assert.Single(await LocalApp.EntriesAsync(api, null, month), e => e.Day == TestClock.Today);
        Assert.Equal(started, booking.FromMin);
        Assert.Equal((0, projectId, "TC-014"), (booking.Pause, booking.ProjectId, booking.Note));
        Assert.True(booking.Net >= 1, $"Net minutes {booking.Net}");
    }

    [TimeOfDayFact("00:05", "23:55", DisplayName = "TC-016 Stoppen über Mitternacht")]
    [Trait("TC", "TC-016")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [Trait("Testziel", "Z-03")]
    [Trait("Risiko", "R-03")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task Timer_StoppedAfterMidnight_SplitsBookingAtDayBoundary()
    {
        Assert.True(app.DataDir != null,
            "TC-016 backdates the timer in the database of the local instance. Set TEMPUS_LOCAL_DATA_DIR when TEMPUS_LOCAL_URL is used (A-15).");
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-016", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-016");
        var projectId = await LocalApp.ProjectIdAsync(api, Project);
        LocalApp.AssertAccepted(await api.PostAsync("/api/timer/start", new { projectId, note = "" }), "Start timer");

        var yesterday = DateTime.Now.AddDays(-1);
        Backdate(personId, TestClock.Iso(yesterday), 1380);

        // 1: a pause over midnight is rejected and the timer keeps running
        await LocalApp.AssertRejectedAsync(await api.PostAsync("/api/timer/stop", new { pause = 15 }), "Stop with pause", "Pause");
        Assert.Equal(1380, (await LocalApp.ReadStateAsync(api, null, TestClock.CurrentMonth)).GetProperty("timer").GetProperty("fromMin").GetInt32());

        // 2-3: without pause the work is split at midnight
        var before = TestClock.MinuteOfDay;
        LocalApp.AssertAccepted(await api.PostAsync("/api/timer/stop", new { pause = 0 }), "Stop without pause");
        var after = TestClock.MinuteOfDay;
        var entries = await LocalApp.EntriesAsync(api, null, TestClock.Iso(yesterday)[..7], TestClock.CurrentMonth);

        var late = Assert.Single(entries, e => e.Day == TestClock.Iso(yesterday));
        Assert.Equal((1380, 1440, 0, 60), (late.FromMin, late.ToMin, late.Pause, late.Net));
        var early = Assert.Single(entries, e => e.Day == TestClock.Today);
        Assert.Equal((0, 0), (early.FromMin, early.Pause));
        Assert.InRange(early.ToMin, before, after);
        Assert.Equal(early.ToMin, early.Net);
    }

    private void Backdate(int personId, string day, int fromMin)
    {
        using (var db = new SqliteConnection($"Data Source={Path.Combine(app.DataDir!, "tempus.sqlite3")}"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "update timers set day = $day, fromMin = $fromMin where owner = $owner";
            command.Parameters.AddWithValue("$day", day);
            command.Parameters.AddWithValue("$fromMin", fromMin);
            command.Parameters.AddWithValue("$owner", personId);
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        SqliteConnection.ClearAllPools();
    }
}
