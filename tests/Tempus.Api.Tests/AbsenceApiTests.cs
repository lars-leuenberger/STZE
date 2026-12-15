using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class AbsenceApiTests(TempusAppFixture app)
{
    [Fact(DisplayName = "TC-022 Abwesenheit beantragen und zurückziehen")]
    [Trait("TC", "TC-022")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-05")]
    [Trait("Risiko", "R-05")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Absence_RequestAndWithdraw_ChecksPeriodAndOverlap()
    {
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-022", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-022");

        await LocalApp.AssertRejectedAsync(await LocalApp.RequestAbsenceAsync(api, "2026-09-30", "2026-10-01"), "a) before entry");
        await LocalApp.AssertRejectedAsync(await LocalApp.RequestAbsenceAsync(api, "2026-11-20", "2026-11-19"), "b) reversed period");
        LocalApp.AssertAccepted(await LocalApp.RequestAbsenceAsync(api, "2026-11-16", "2026-11-17"), "c) valid request");
        await LocalApp.AssertRejectedAsync(await LocalApp.RequestAbsenceAsync(api, "2026-11-17", "2026-11-18"), "d) overlap", "überschneidet");

        var requestId = await LocalApp.AbsenceIdAsync(api, personId, "2026-11-16", "Beantragt");
        LocalApp.AssertAccepted(await LocalApp.DecideAsync(api, requestId, "Zurückgezogen"), "Withdraw c)");
        LocalApp.AssertAccepted(await LocalApp.RequestAbsenceAsync(api, "2026-11-17", "2026-11-18"), "e) request after withdrawal");

        var open = (await LocalApp.ReadStateAsync(api)).GetProperty("absences").EnumerateArray()
            .Where(a => a.GetProperty("status").GetString() == "Beantragt")
            .Select(a => (a.GetProperty("von").GetString(), a.GetProperty("bis").GetString())).ToArray();
        Assert.Equal([("2026-11-17", "2026-11-18")], open);
    }

    [Fact(DisplayName = "TC-023 Abwesenheit entscheiden: bewilligen, widerrufen, ablehnen, Buchungskonflikt, eigener HR-Antrag")]
    [Trait("TC", "TC-023")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-05")]
    [Trait("Risiko", "R-05")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Absence_Decisions_OnlyApprovedAbsencesTakeEffect()
    {
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-023", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-023");
        using var hr = await LocalApp.SignInAsync(app.BaseUrl, "hr");
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");
        var projectId = await LocalApp.ProjectIdAsync(api, "Kundenportal");

        async Task<(int Credit, int Delta)> DayAsync(string day)
        {
            var row = LocalApp.DayRow(await LocalApp.ReadStateAsync(hr, personId), day);
            return (row.GetProperty("gutschrift").GetInt32(), row.GetProperty("delta").GetInt32());
        }

        // 1-4: only an approved absence credits the planned time
        LocalApp.AssertAccepted(await LocalApp.RequestAbsenceAsync(api, "2026-11-18", "2026-11-18"), "Request 18.11.");
        Assert.Equal((0, -480), await DayAsync("2026-11-18"));
        var first = await LocalApp.AbsenceIdAsync(hr, personId, "2026-11-18", "Beantragt");
        LocalApp.AssertAccepted(await LocalApp.DecideAsync(hr, first, "Bewilligt"), "Approve");
        Assert.Equal((480, 0), await DayAsync("2026-11-18"));
        LocalApp.AssertAccepted(await LocalApp.DecideAsync(hr, first, "Widerrufen"), "Revoke");
        Assert.Equal((0, -480), await DayAsync("2026-11-18"));
        LocalApp.AssertAccepted(await LocalApp.RequestAbsenceAsync(api, "2026-11-18", "2026-11-18"), "New request 18.11.");
        var second = await LocalApp.AbsenceIdAsync(hr, personId, "2026-11-18", "Beantragt");
        LocalApp.AssertAccepted(await LocalApp.DecideAsync(hr, second, "Abgelehnt"), "Reject");
        Assert.Equal((0, -480), await DayAsync("2026-11-18"));

        // 5-7: approval is refused while the person has a booking in the period
        await LocalApp.AddEntryAsync(api, "2026-11-19", "08:00", "12:00", projectId);
        LocalApp.AssertAccepted(await LocalApp.RequestAbsenceAsync(api, "2026-11-19", "2026-11-19"), "Request 19.11.");
        var conflict = await LocalApp.AbsenceIdAsync(hr, personId, "2026-11-19", "Beantragt");
        await LocalApp.AssertRejectedAsync(await LocalApp.DecideAsync(hr, conflict, "Bewilligt"), "Approve with booking", "Arbeitsbuchungen");
        Assert.Equal(conflict, await LocalApp.AbsenceIdAsync(hr, personId, "2026-11-19", "Beantragt"));
        var booking = Assert.Single(await LocalApp.EntriesAsync(api));
        LocalApp.AssertAccepted(await api.DeleteAsync($"/api/entries/{booking.Id}"), "Delete booking");
        LocalApp.AssertAccepted(await LocalApp.DecideAsync(hr, conflict, "Bewilligt"), "Approve without booking");

        // 8-10: hr cannot approve the own request, administration can
        var hrId = await LocalApp.PersonIdAsync(admin, "hr");
        LocalApp.AssertAccepted(await LocalApp.RequestAbsenceAsync(hr, "2026-12-21", "2026-12-21"), "hr requests own vacation");
        var own = await LocalApp.AbsenceIdAsync(admin, hrId, "2026-12-21", "Beantragt");
        LocalApp.AssertForbidden(await LocalApp.DecideAsync(hr, own, "Bewilligt"), "hr approves own request");
        LocalApp.AssertAccepted(await LocalApp.DecideAsync(admin, own, "Bewilligt"), "admin approves request of hr");
        Assert.Equal(own, await LocalApp.AbsenceIdAsync(admin, hrId, "2026-12-21", "Bewilligt"));
    }
}
