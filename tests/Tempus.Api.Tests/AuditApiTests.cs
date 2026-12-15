using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class AuditApiTests(TempusAppFixture app)
{
    [Fact(DisplayName = "TC-047 Inhalt des Änderungsprotokolls")]
    [Trait("TC", "TC-047")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task AuditLog_ShowsBookingActionsNewestFirstAndKeepsFiftyEntries()
    {
        var personId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-047", "2026-10-01");
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");
        using var api = await LocalApp.SignInAsync(app.BaseUrl, "tc-047");
        var projectId = await LocalApp.ProjectIdAsync(api, "Kundenportal");

        // 1-2: record, change and delete a booking, the login is not logged
        await LocalApp.AddEntryAsync(api, "2026-11-03", "08:00", "12:00", projectId);
        var booking = Assert.Single(await LocalApp.EntriesAsync(api));
        LocalApp.AssertAccepted(await LocalApp.ChangeEntryAsync(api, booking.Id, "2026-11-03", "08:00", "12:30", projectId), "Change booking");
        LocalApp.AssertAccepted(await api.DeleteAsync($"/api/entries/{booking.Id}"), "Delete booking");

        var audit = await ReadAuditAsync(admin, personId);
        Assert.Equal(["Arbeitszeit gelöscht", "Arbeitszeit korrigiert", "Arbeitszeit erfasst"],
            audit.Take(3).Select(a => a.Action[..a.Action.IndexOf(" · ", StringComparison.Ordinal)]).ToArray());
        Assert.All(audit.Take(3), a =>
        {
            Assert.Equal("Test tc-047", a.Actor);
            Assert.True(DateTimeOffset.TryParse(a.At, out _), $"Timestamp '{a.At}'");
        });
        Assert.DoesNotContain(audit, a => a.Action.Contains("Anmeld", StringComparison.OrdinalIgnoreCase));

        // 3-4: only the latest 50 entries are shown
        for (var i = 0; i < 26; i++)
        {
            await LocalApp.AddEntryAsync(api, "2026-11-04", "08:00", "12:00", projectId);
            var created = Assert.Single(await LocalApp.EntriesAsync(api));
            LocalApp.AssertAccepted(await api.DeleteAsync($"/api/entries/{created.Id}"), "Delete booking");
        }
        var capped = await ReadAuditAsync(admin, personId);
        Assert.Equal(50, capped.Length);
        Assert.StartsWith("Arbeitszeit gelöscht", capped[0].Action);
    }

    private static async Task<(string At, string Actor, string Action)[]> ReadAuditAsync(TempusApiClient admin, int personId) =>
        (await LocalApp.ReadStateAsync(admin, personId)).GetProperty("audit").EnumerateArray()
            .Select(a => (a.GetProperty("at").GetString()!, a.GetProperty("actor").GetString()!, a.GetProperty("action").GetString()!)).ToArray();
}
