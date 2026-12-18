using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class ProjectLeadApiTests(TempusAppFixture app)
{
    private const string ProjectName = "TC-Projekt-062";

    [Fact(DisplayName = "TC-062 Projektleitung zuweisen, wechseln und aufheben")]
    [Trait("TC", "TC-062")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task ProjectLead_AssignChangeAndRemove_ControlsWhichLeadSeesTheProject()
    {
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-062a", "2026-10-01", role: "Projektleitung");
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-062b", "2026-10-01", role: "Projektleitung");
        var employeeId = await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-062e", "2026-10-01");
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");
        var projectId = await LocalApp.CreateProjectAsync(admin, ProjectName);
        var leadA = await LocalApp.PersonIdAsync(admin, "tc-062a");
        var leadB = await LocalApp.PersonIdAsync(admin, "tc-062b");
        using var sessionA = await LocalApp.SignInAsync(app.BaseUrl, "tc-062a");
        using var sessionB = await LocalApp.SignInAsync(app.BaseUrl, "tc-062b");

        Task<HttpResponseMessage> SetLead(TempusApiClient api, int? personId) =>
            api.PutAsync($"/api/projects/{projectId}/lead", new { personId });

        async Task<bool> Sees(TempusApiClient api) =>
            (await LocalApp.ProjectReportAsync(api)).GetProperty("projekte").EnumerateArray()
                .Any(p => p.GetProperty("name").GetString() == ProjectName);

        async Task<string?> LeadName()
        {
            var lead = LocalApp.ReportProject(await LocalApp.ProjectReportAsync(admin), ProjectName).GetProperty("leitung");
            return lead.GetString();
        }

        // 1-2: a new project has no lead and is invisible to project leads
        Assert.Null(await LeadName());
        Assert.False(await Sees(sessionA), "1) before assignment, lead A");
        Assert.False(await Sees(sessionB), "2) before assignment, lead B");

        // 3: only a person with the role Projektleitung can be assigned
        await LocalApp.AssertRejectedAsync(await SetLead(admin, employeeId), "3) employee as lead", "Projektleitung");

        // 4-5: only administration may change the lead
        LocalApp.AssertForbidden(await SetLead(sessionA, leadA), "4) project lead assigns itself");
        Assert.False(await Sees(sessionA), "5) still invisible after the denied request");

        // 6-7: assigned lead sees the project, the other one does not
        LocalApp.AssertAccepted(await SetLead(admin, leadA), "6) assign lead A");
        Assert.True(await Sees(sessionA), "7a) lead A sees the project");
        Assert.False(await Sees(sessionB), "7b) lead B does not see the project");
        Assert.Equal("Test tc-062a", await LeadName());

        // 8-9: after the change the access moves to the new lead
        LocalApp.AssertAccepted(await SetLead(admin, leadB), "8) change to lead B");
        Assert.False(await Sees(sessionA), "9a) former lead A loses access");
        Assert.True(await Sees(sessionB), "9b) lead B sees the project");
        Assert.Equal("Test tc-062b", await LeadName());

        // 10-11: removing the lead takes the access away, the project stays for administration
        LocalApp.AssertAccepted(await SetLead(admin, null), "10) remove lead");
        Assert.False(await Sees(sessionB), "11a) lead B loses access");
        Assert.Null(await LeadName());
    }
}
