using System.Text.Json;
using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class ReportApiTests(TempusAppFixture app)
{
    private static (int Carry, int Actual, int Credit, int Target, int Delta, int Balance) Summary(JsonElement state)
    {
        var s = state.GetProperty("summary");
        return (s.GetProperty("carry").GetInt32(), s.GetProperty("actual").GetInt32(), s.GetProperty("credit").GetInt32(),
            s.GetProperty("target").GetInt32(), s.GetProperty("delta").GetInt32(), s.GetProperty("balance").GetInt32());
    }

    [Fact(DisplayName = "TC-026 Monatsabrechnung mit Abwesenheiten und HR-Stundenliste")]
    [Trait("TC", "TC-026")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-05")]
    [Trait("Testziel", "Z-06")]
    [Trait("Risiko", "R-05")]
    [Trait("Risiko", "R-06")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task MonthStatement_WithAbsences_MatchesDemoCalculationInPersonalAndHrView()
    {
        var personId = await LocalApp.SeedAbsenceMonthAsync(app.BaseUrl, "tc-026");

        // D-04: work 7260, paid absences 1440, target 9600
        using var person = await LocalApp.SignInAsync(app.BaseUrl, "tc-026");
        Assert.Equal((Carry: 0, Actual: 7260, Credit: 1440, Target: 9600, Delta: -900, Balance: -900), Summary(await LocalApp.ReadStateAsync(person)));

        // the HR hours list shows the same values (the CSV export of it is built in the browser)
        using var hr = await LocalApp.SignInAsync(app.BaseUrl, "hr");
        var response = await hr.GetAsync($"/api/hr/hours?month={LocalApp.Month}");
        LocalApp.AssertAccepted(response, "Read hours list");
        var row = (await LocalApp.ReadJsonAsync(response)).EnumerateArray().Single(r => r.GetProperty("id").GetInt32() == personId);
        var sum = row.GetProperty("sum");
        Assert.Equal((7260, 9600, 1440, -900, -900),
            (sum.GetProperty("actual").GetInt32(), sum.GetProperty("target").GetInt32(), sum.GetProperty("credit").GetInt32(),
                sum.GetProperty("delta").GetInt32(), sum.GetProperty("balance").GetInt32()));
        Assert.Equal(480, row.GetProperty("unpaid").GetInt32());
        Assert.False(row.GetProperty("closed").GetBoolean());
    }

    [Fact(DisplayName = "TC-027 Projektsumme und Monatstotal nach Änderung und Löschung")]
    [Trait("TC", "TC-027")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-06")]
    [Trait("Risiko", "R-06")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task ProjectTotals_AfterChangeAndDelete_StayConsistentWithMonthTotal()
    {
        // D-05: A 480 + 240, B 240
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-027", "2026-10-01");
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");
        var projectA = await LocalApp.CreateProjectAsync(admin, "TC-Projekt-A");
        var projectB = await LocalApp.CreateProjectAsync(admin, "TC-Projekt-B");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-027");
        await LocalApp.AddEntryAsync(api, "2026-11-03", "08:00", "12:00", projectB);
        await LocalApp.AddEntryAsync(api, "2026-11-04", "08:00", "16:00", projectA);
        await LocalApp.AddEntryAsync(api, "2026-11-05", "08:00", "12:00", projectA);

        async Task<(int A, int B, int Work)> ReadAsync()
        {
            var report = await LocalApp.ProjectReportAsync(admin);
            return (LocalApp.ReportProject(report, "TC-Projekt-A").GetProperty("minuten").GetInt32(),
                LocalApp.ReportProject(report, "TC-Projekt-B").GetProperty("minuten").GetInt32(),
                Summary(await LocalApp.ReadStateAsync(api)).Actual);
        }

        Assert.Equal((720, 240, 960), await ReadAsync());

        var changed = (await LocalApp.EntriesAsync(api)).Single(e => e.Day == "2026-11-04");
        LocalApp.AssertAccepted(await LocalApp.ChangeEntryAsync(api, changed.Id, "2026-11-04", "08:00", "15:00", projectA, 30), "Change booking 04.11.");
        var afterChange = await ReadAsync();
        Assert.Equal((630, 240, 870), afterChange);
        Assert.Equal(afterChange.Work, afterChange.A + afterChange.B);

        var deleted = (await LocalApp.EntriesAsync(api)).Single(e => e.Day == "2026-11-03");
        LocalApp.AssertAccepted(await api.DeleteAsync($"/api/entries/{deleted.Id}"), "Delete booking 03.11.");
        Assert.Equal((630, 0, 630), await ReadAsync());
        Assert.Empty(LocalApp.ReportProject(await LocalApp.ProjectReportAsync(admin), "TC-Projekt-B").GetProperty("beteiligte").EnumerateArray());
    }
}
