using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class BalanceApiTests(TempusAppFixture app)
{
    [Fact(DisplayName = "TC-018 Wochenplan an den Grenzen und vor Eintritt")]
    [Trait("TC", "TC-018")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-04")]
    [Trait("Risiko", "R-04")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task WeeklyPlan_AtLimitsAndBeforeEntry_IsAcceptedOrRejected()
    {
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-018", "2026-10-01");
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");

        Task<HttpResponseMessage> Save(string since, params int[] minutes) =>
            admin.PostAsync($"/api/people/{personId}/plan", new { since, minutes });

        LocalApp.AssertAccepted(await Save("2026-12-01", 480, 480, 480, 480, 480, 0, 0), "a) 2400 minutes");
        LocalApp.AssertAccepted(await Save("2026-12-07", 1440, 960, 0, 0, 0, 0, 0), "b) 1440 minutes on one day");
        await LocalApp.AssertRejectedAsync(await Save("2026-12-14", 1441, 0, 0, 0, 0, 0, 0), "c) 1441 minutes on one day");
        await LocalApp.AssertRejectedAsync(await Save("2026-12-14", -1, 480, 480, 480, 480, 0, 0), "d) negative day value");
        await LocalApp.AssertRejectedAsync(await Save("2026-12-14", 480, 480, 480, 480, 481, 0, 0), "e) 2401 minutes per week");
        await LocalApp.AssertRejectedAsync(await Save("2026-09-30", 480, 480, 480, 480, 480, 0, 0), "f) before entry");

        var plans = (await LocalApp.ReadStateAsync(admin, personId, "2026-12")).GetProperty("plans").EnumerateArray()
            .Select(p => (p.GetProperty("since").GetString(), p.GetProperty("minutes").GetString())).ToArray();
        Assert.Equal(
            [("2026-10-01", "480,480,480,480,480,0,0"), ("2026-12-01", "480,480,480,480,480,0,0"), ("2026-12-07", "1440,960,0,0,0,0,0")],
            plans);
    }

    [Fact(DisplayName = "TC-019 Gleitzeitsaldo Teilzeit mit datiertem Planwechsel")]
    [Trait("TC", "TC-019")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-04")]
    [Trait("Risiko", "R-04")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task PartTimeBalance_WithDatedPlanChange_MatchesDemoCalculation()
    {
        // D-02: plan A (Mon-Wed 480) from 01.11., plan B (Mon-Thu 480) from 16.11., opening balance +120
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-019", "2026-11-01", opening: 120, plan: [480, 480, 480, 0, 0, 0, 0]);
        using (var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin"))
            LocalApp.AssertAccepted(
                await admin.PostAsync($"/api/people/{personId}/plan", new { since = "2026-11-16", minutes = new[] { 480, 480, 480, 480, 0, 0, 0 } }),
                "Plan B from 16.11.");

        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-019");
        var projectId = await LocalApp.ProjectIdAsync(api, "Kundenportal");
        foreach (var day in new[] { "02", "03", "04", "09", "10", "11", "16" })
            await LocalApp.AddEntryAsync(api, $"2026-11-{day}", "08:00", "16:00", projectId);
        await LocalApp.AddEntryAsync(api, "2026-11-05", "08:00", "10:00", projectId);

        var state = await LocalApp.ReadStateAsync(api);
        var summary = state.GetProperty("summary");
        Assert.Equal(
            (carry: 120, actual: 3480, target: 7200, delta: -3720, balance: -3600),
            (summary.GetProperty("carry").GetInt32(), summary.GetProperty("actual").GetInt32(), summary.GetProperty("target").GetInt32(),
                summary.GetProperty("delta").GetInt32(), summary.GetProperty("balance").GetInt32()));

        // work on a day without plan raises the balance, plan B applies from 16.11.
        var thursday = LocalApp.DayRow(state, "2026-11-05");
        Assert.Equal((0, 120, 120), (thursday.GetProperty("soll").GetInt32(), thursday.GetProperty("arbeit").GetInt32(), thursday.GetProperty("delta").GetInt32()));
        var planB = LocalApp.DayRow(state, "2026-11-16");
        Assert.Equal((480, 480, 0), (planB.GetProperty("soll").GetInt32(), planB.GetProperty("arbeit").GetInt32(), planB.GetProperty("delta").GetInt32()));

        // the day rows (basis of the CSV export, which the browser builds) add up to the summary
        var days = state.GetProperty("days").EnumerateArray().ToArray();
        Assert.Equal(30, days.Length);
        Assert.Equal(3480, days.Sum(d => d.GetProperty("arbeit").GetInt32()));
        Assert.Equal(7200, days.Sum(d => d.GetProperty("soll").GetInt32()));
    }
}
