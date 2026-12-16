using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class BookingApiTests(TempusAppFixture app)
{
    [Fact(DisplayName = "TC-003 Buchung speichern, in Journal und Projektbericht prüfen, ändern und löschen")]
    [Trait("TC", "TC-003")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-01")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-01")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Booking_Lifecycle_KeepsJournalAndProjectReportConsistent()
    {
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-003", "2026-10-01");
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");
        var projectId = await LocalApp.CreateProjectAsync(admin, "TC-Projekt-003");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-003");

        // 1-3: save booking a and read it back in the journal and the project report
        await LocalApp.AddEntryAsync(api, "2026-11-03", "08:00", "12:30", projectId, 30, "TC-003");
        var a = Assert.Single(await LocalApp.EntriesAsync(api));
        Assert.Equal(("2026-11-03", 480, 750, 30, projectId, "TC-003"), (a.Day, a.FromMin, a.ToMin, a.Pause, a.ProjectId, a.Note));
        Assert.Equal(240, a.Net);

        var project = LocalApp.ReportProject(await LocalApp.ProjectReportAsync(admin), "TC-Projekt-003");
        Assert.Equal(240, project.GetProperty("minuten").GetInt32());
        var participant = Assert.Single(project.GetProperty("beteiligte").EnumerateArray());
        Assert.Equal("Test tc-003", participant.GetProperty("name").GetString());
        Assert.Equal(240, participant.GetProperty("minuten").GetInt32());

        // 4-6: second booking, change the first one
        await LocalApp.AddEntryAsync(api, "2026-11-04", "08:00", "12:00", projectId);
        AssertAccepted(await LocalApp.ChangeEntryAsync(api, a.Id, "2026-11-03", "08:00", "13:00", projectId, 30, "TC-003"));
        var journal = await LocalApp.EntriesAsync(api);
        Assert.Equal([270, 240], journal.Select(e => e.Net));
        Assert.Equal(["08:00", "13:00"], [TestClock.Clock(journal[0].FromMin), TestClock.Clock(journal[0].ToMin)]);

        // 7-8: delete the second booking
        AssertAccepted(await api.DeleteAsync($"/api/entries/{journal[1].Id}"));
        var afterDelete = Assert.Single(await LocalApp.EntriesAsync(api));
        Assert.Equal(270, afterDelete.Net);

        // 9: end 24:00 is allowed
        await LocalApp.AddEntryAsync(api, "2026-11-02", "16:00", "24:00", projectId);
        var late = (await LocalApp.EntriesAsync(api)).First(e => e.Day == "2026-11-02");
        Assert.Equal((960, 1440, 480), (late.FromMin, late.ToMin, late.Net));
    }

    [TimeOfDayFact("00:40", "23:55", DisplayName = "TC-008 Ungültige Buchungsdaten abweisen: Arbeitstag, Notizlänge, Pause und Änderung")]
    [Trait("TC", "TC-008")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Testziel", "Z-10")]
    [Trait("Risiko", "R-02")]
    [Trait("Risiko", "R-10")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Booking_InvalidData_IsRejectedAndKeepsJournal()
    {
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-008", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-008");
        var projectId = await LocalApp.ProjectIdAsync(api, SeedProject);
        await LocalApp.AddEntryAsync(api, "2026-11-06", "08:00", "12:00", projectId, 0, "original");

        var now = TestClock.MinuteOfDay;
        var today = TestClock.Today;

        // a-e: working day between entry date and today
        await LocalApp.AssertRejectedAsync(await LocalApp.SaveEntryAsync(api, "2026-09-30", "08:00", "12:00", projectId), "a) before entry");
        await LocalApp.AddEntryAsync(api, "2026-10-01", "08:00", "12:00", projectId);
        await LocalApp.AssertRejectedAsync(
            await LocalApp.SaveEntryAsync(api, TestClock.Iso(DateTime.Now.AddDays(1)), "08:00", "12:00", projectId), "c) tomorrow");
        await LocalApp.AssertRejectedAsync(
            await LocalApp.SaveEntryAsync(api, today, TestClock.Clock(now - 30), TestClock.Clock(now + 5), projectId), "d) end in the future");
        await LocalApp.AddEntryAsync(api, today, TestClock.Clock(now - 30), TestClock.Clock(now - 5), projectId);

        // f-g: note of 300 and 301 characters
        await LocalApp.AddEntryAsync(api, "2026-11-03", "08:00", "12:00", projectId, 0, new string('x', 300));
        await LocalApp.AssertRejectedAsync(
            await LocalApp.SaveEntryAsync(api, "2026-11-04", "08:00", "12:00", projectId, 0, new string('x', 301)), "g) note of 301 characters");

        // h: pause as long as the presence (A-11: the message names the cause)
        await LocalApp.AssertRejectedAsync(
            await LocalApp.SaveEntryAsync(api, "2026-11-04", "08:00", "12:00", projectId, 240), "h) pause", "Pause");

        // i: invalid change of an existing booking, no partial change
        var original = (await LocalApp.EntriesAsync(api)).Single(e => e.Day == "2026-11-06");
        await LocalApp.AssertRejectedAsync(
            await LocalApp.ChangeEntryAsync(api, original.Id, "2026-11-06", "08:00", "07:00", projectId, 0, "geändert"), "i) end before begin", "Ende");

        var journal = await LocalApp.EntriesAsync(api, null, "2026-10", "2026-11", TestClock.CurrentMonth);
        Assert.Equal(["2026-10-01", "2026-11-03", "2026-11-06", today], journal.Select(e => e.Day).OrderBy(d => d, StringComparer.Ordinal));
        Assert.Equal(300, journal.Single(e => e.Day == "2026-11-03").Note.Length);
        var unchanged = journal.Single(e => e.Day == "2026-11-06");
        Assert.Equal((480, 720, 0, "original"), (unchanged.FromMin, unchanged.ToMin, unchanged.Pause, unchanged.Note));
    }

    [TimeOfDayFact("00:40", "23:55", DisplayName = "TC-012 Überschneidung und Konflikte: eigene Buchung, laufende Stempeluhr, bewilligte Abwesenheit")]
    [Trait("TC", "TC-012")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Testziel", "Z-10")]
    [Trait("Risiko", "R-02")]
    [Trait("Risiko", "R-10")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Booking_Conflicts_AreRejected()
    {
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-012", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-012");
        using var hr = await LocalApp.SignInAsync(app.BaseUrl, "hr");
        var projectId = await LocalApp.ProjectIdAsync(api, SeedProject);
        await LocalApp.AddEntryAsync(api, "2026-11-03", "08:00", "12:00", projectId);
        await LocalApp.RequestAndDecideAsync(api, personId, hr, "2026-11-05", "2026-11-05", "Ferien", "Bewilligt");

        // a-c: intervals that touch the existing booking are fine, an overlap is not
        await LocalApp.AssertRejectedAsync(await LocalApp.SaveEntryAsync(api, "2026-11-03", "11:59", "13:00", projectId), "a) overlap by one minute");
        await LocalApp.AddEntryAsync(api, "2026-11-03", "12:00", "13:00", projectId);
        await LocalApp.AddEntryAsync(api, "2026-11-03", "07:00", "08:00", projectId);
        var journal = await LocalApp.EntriesAsync(api);
        Assert.Equal(["07:00-08:00", "08:00-12:00", "12:00-13:00"],
            journal.Select(e => $"{TestClock.Clock(e.FromMin)}-{TestClock.Clock(e.ToMin)}"));

        // d: overlap names the cause and leaves the journal unchanged
        await LocalApp.AssertRejectedAsync(await LocalApp.SaveEntryAsync(api, "2026-11-03", "10:00", "14:00", projectId), "d) overlap", "überschneid");
        Assert.Equal(journal, await LocalApp.EntriesAsync(api));

        // running timer: wait for the next minute so that the timer start lies before the end of the booking
        AssertAccepted(await api.PostAsync("/api/timer/start", new { projectId, note = "" }));
        var started = (await LocalApp.ReadStateAsync(api)).GetProperty("timer").GetProperty("fromMin").GetInt32();
        await Task.Delay(TimeSpan.FromSeconds(61));
        await LocalApp.AssertRejectedAsync(
            await LocalApp.SaveEntryAsync(api, TestClock.Today, TestClock.Clock(started - 30), TestClock.Clock(TestClock.MinuteOfDay), projectId),
            "booking over the running timer", "Stempeluhr");

        // approved all-day absence and a free day
        await LocalApp.AssertRejectedAsync(await LocalApp.SaveEntryAsync(api, "2026-11-05", "08:00", "12:00", projectId), "booking on the absence day", "Abwesenheit");
        await LocalApp.AddEntryAsync(api, "2026-11-04", "08:00", "12:00", projectId);
    }

    [Fact(DisplayName = "TC-052 Zeitgleiche überlappende Buchungen")]
    [Trait("TC", "TC-052")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [Trait("Testziel", "Z-11")]
    [Trait("Risiko", "R-11")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task Booking_SimultaneousOverlappingRequests_SavesExactlyOne()
    {
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-052", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-052");
        var projectId = await LocalApp.ProjectIdAsync(api, SeedProject);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => LocalApp.SaveEntryAsync(api, "2026-11-03", "08:00", "12:00", projectId)));

        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        Assert.Equal(9, responses.Count(r => !r.IsSuccessStatusCode && !LocalApp.IsServerError(r)));
        Assert.Single(await LocalApp.EntriesAsync(api));
    }

    private const string SeedProject = "Kundenportal";

    private static void AssertAccepted(HttpResponseMessage response) => LocalApp.AssertAccepted(response, "Request");
}
