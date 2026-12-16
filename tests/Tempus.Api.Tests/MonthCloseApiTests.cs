using System.Text.Json;
using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class MonthCloseApiTests(TempusAppFixture app)
{
    [Fact(DisplayName = "TC-030 Monat abschliessen: Voraussetzungen")]
    [Trait("TC", "TC-030")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-07")]
    [Trait("Risiko", "R-07")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task MonthClose_Preconditions_AreEnforced()
    {
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-030", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-030");
        using var hr = await LocalApp.SignInAsync(app.BaseUrl, "hr");

        // 1-3: the current month, a month before entry and a month with an open earlier month
        await LocalApp.AssertRejectedAsync(await LocalApp.CloseMonthAsync(hr, personId, TestClock.CurrentMonth), "Close current month", "vergangen");
        await LocalApp.AssertRejectedAsync(await LocalApp.CloseMonthAsync(hr, personId, "2026-09"), "Close month before entry", "Eintritt");
        await LocalApp.AssertRejectedAsync(await LocalApp.CloseMonthAsync(hr, personId, "2026-11"), "Close November with open October", "früheren Monate");

        // 4: October can be closed
        LocalApp.AssertAccepted(await LocalApp.CloseMonthAsync(hr, personId, "2026-10"), "Close October");

        // 5-6: an open request blocks the closing until it is withdrawn
        LocalApp.AssertAccepted(await LocalApp.RequestAbsenceAsync(api, "2026-11-23", "2026-11-23"), "Request 23.11.");
        await LocalApp.AssertRejectedAsync(await LocalApp.CloseMonthAsync(hr, personId, "2026-11"), "Close November with open request", "Anträge");
        LocalApp.AssertAccepted(
            await LocalApp.DecideAsync(api, await LocalApp.AbsenceIdAsync(api, personId, "2026-11-23", "Beantragt"), "Zurückgezogen"), "Withdraw request");
        LocalApp.AssertAccepted(await LocalApp.CloseMonthAsync(hr, personId, "2026-11"), "Close November");
        Assert.True((await LocalApp.ReadStateAsync(hr, personId, "2026-11")).GetProperty("closed").GetBoolean());
    }

    [Fact(DisplayName = "TC-031 Sperrwirkung des abgeschlossenen Monats, Wiederöffnen und Korrektur")]
    [Trait("TC", "TC-031")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-07")]
    [Trait("Risiko", "R-07")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task ClosedMonth_BlocksChanges_UntilReopenedFromTheLatestMonth()
    {
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-031", "2026-10-01");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-031");
        using var hr = await LocalApp.SignInAsync(app.BaseUrl, "hr");
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");
        var projectId = await LocalApp.ProjectIdAsync(api, "Kundenportal");
        await LocalApp.AddEntryAsync(api, "2026-11-03", "08:00", "12:00", projectId);
        LocalApp.AssertAccepted(await LocalApp.CloseMonthAsync(hr, personId, "2026-10"), "Close October");
        LocalApp.AssertAccepted(await LocalApp.CloseMonthAsync(hr, personId, "2026-11"), "Close November");
        var booking = Assert.Single(await LocalApp.EntriesAsync(api));

        // 1-6: nothing in the closed month can change
        await LocalApp.AssertRejectedAsync(await LocalApp.SaveEntryAsync(api, "2026-11-04", "08:00", "12:00", projectId), "Create booking", "abgeschlossen");
        await LocalApp.AssertRejectedAsync(
            await LocalApp.ChangeEntryAsync(api, booking.Id, "2026-11-03", "08:00", "12:30", projectId), "Change booking", "abgeschlossen");
        await LocalApp.AssertRejectedAsync(await api.DeleteAsync($"/api/entries/{booking.Id}"), "Delete booking", "abgeschlossen");
        await LocalApp.AssertRejectedAsync(await LocalApp.RequestAbsenceAsync(api, "2026-11-24", "2026-11-24"), "Request absence", "abgeschlossen");
        await LocalApp.AssertRejectedAsync(
            await admin.PostAsync($"/api/people/{personId}/plan", new { since = "2026-11-01", minutes = new[] { 480, 480, 480, 480, 0, 0, 0 } }),
            "Change weekly plan", "abgeschlossen");
        Assert.Equal(booking, Assert.Single(await LocalApp.EntriesAsync(api)));

        // 7-9: reopening works from the latest month only, then the booking can be corrected
        await LocalApp.AssertRejectedAsync(await LocalApp.CloseMonthAsync(hr, personId, "2026-10", closed: false), "Reopen October first", "jüngsten");
        LocalApp.AssertAccepted(await LocalApp.CloseMonthAsync(hr, personId, "2026-11", closed: false), "Reopen November");
        LocalApp.AssertAccepted(await LocalApp.ChangeEntryAsync(api, booking.Id, "2026-11-03", "08:00", "12:30", projectId), "Correct booking");
        Assert.Equal(270, Assert.Single(await LocalApp.EntriesAsync(api)).Net);
    }

    [Fact(DisplayName = "TC-033 Lohnblatt: Entwurf und definitiv speichern, Sperre der Wiederöffnung")]
    [Trait("TC", "TC-033")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-07")]
    [Trait("Testziel", "Z-08")]
    [Trait("Risiko", "R-07")]
    [Trait("Risiko", "R-08")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Payslip_DraftAndFinal_BlocksReopeningTheMonth()
    {
        var personId = await LocalApp.SeedAbsenceMonthAsync(app.BaseUrl, "tc-033");
        using var hr = await LocalApp.SignInAsync(app.BaseUrl, "hr");

        Task<HttpResponseMessage> Save(bool final, decimal allowances = 0) => hr.PutAsync($"/api/hr/slip/{personId}?month={LocalApp.Month}", new
        {
            arbeitgeber = "Testfirma",
            modell = "Stundenlohn",
            ansatz = 30.00m,
            korrektur = 0m,
            zulagen = allowances,
            sozialbeitraege = 0m,
            pensionskasse = 0m,
            versicherung = 0m,
            steuer = 0m,
            weitere = 0m,
            bemerkung = "",
            definitiv = final,
        });

        // 1-2: draft is calculated from 8700 minutes (7260 work + 1440 credit), final needs a closed month
        LocalApp.AssertAccepted(await Save(final: false), "Save draft");
        var draft = await ReadSlipAsync(hr, personId);
        Assert.Equal(4350.00m, draft.GetProperty("betrag").GetProperty("basis").GetDecimal());
        await LocalApp.AssertRejectedAsync(await Save(final: true), "Save final while the month is open", "abgeschlossen");

        // 3-5: close the month, save final, further changes are rejected
        LocalApp.AssertAccepted(await LocalApp.CloseMonthAsync(hr, personId, LocalApp.Month), "Close November");
        LocalApp.AssertAccepted(await Save(final: true), "Save final");
        Assert.True((await ReadSlipAsync(hr, personId)).GetProperty("eingabe").GetProperty("definitiv").GetBoolean());
        await LocalApp.AssertRejectedAsync(await Save(final: true, allowances: 10m), "Change final payslip", "wieder öffnen");

        // 6-8: the month stays closed until the final payslip is reopened
        await LocalApp.AssertRejectedAsync(await LocalApp.CloseMonthAsync(hr, personId, LocalApp.Month, closed: false), "Reopen month with final payslip", "Lohnblatt");
        LocalApp.AssertAccepted(await hr.PostAsync($"/api/hr/slip/{personId}/reopen?month={LocalApp.Month}", new { }), "Reopen payslip");
        LocalApp.AssertAccepted(await LocalApp.CloseMonthAsync(hr, personId, LocalApp.Month, closed: false), "Reopen month");
    }

    private static async Task<JsonElement> ReadSlipAsync(TempusApiClient hr, int personId)
    {
        var response = await hr.GetAsync($"/api/hr/slip/{personId}?month={LocalApp.Month}");
        LocalApp.AssertAccepted(response, "Read payslip");
        return (await LocalApp.ReadJsonAsync(response)).GetProperty("slip");
    }
}
