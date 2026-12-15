using Allure.Net.Commons;
using Allure.Xunit.Attributes;

namespace Tempus.Api.Tests;

public sealed class DevelopmentLeadAccessTests
{
    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-042 Entwicklungsleitung: alle Projekte, keine Personaldaten")]
    [Trait("TC", "TC-042")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task DevelopmentLead_AllProjects_NoPersonnelData()
    {
        string[] allProjects;
        int employeeId, absenceId;
        using (var hr = await GroupServer.LoginAsync("elena.rossi"))
        {
            employeeId = await GroupServer.PersonIdAsync(hr, "nora.keller");
            absenceId = await GroupServer.AbsenceIdAsync(hr);
            allProjects = GroupServer.AllProjectNames(await GroupServer.ReadStateAsync(hr));
        }

        using var developmentLead = await GroupServer.LoginAsync("jonas.baumann");

        var report = await developmentLead.GetAsync($"/api/project-report?month={GroupServer.Month}");
        GroupServer.AssertAllowed(report, "Read project report");
        Assert.Equal(allProjects, GroupServer.ProjectNames(await GroupServer.ReadJsonAsync(report)));

        GroupServer.AssertDenied(
            await developmentLead.GetAsync($"/api/state?person={employeeId}&month={GroupServer.Month}"),
            "Read journal of an employee");
        GroupServer.AssertDenied(
            await developmentLead.GetAsync($"/api/hr/slip/{employeeId}?month={GroupServer.Month}"),
            "Read payslip of an employee");
        GroupServer.AssertDenied(
            await developmentLead.PutAsync($"/api/absences/{absenceId}", new { status = "Bewilligt" }),
            "Decide absence request");
        GroupServer.AssertDenied(
            await developmentLead.PostAsync($"/api/people/{employeeId}/close", new { month = GroupServer.Month, closed = true }),
            "Close month of a person");
    }
}
