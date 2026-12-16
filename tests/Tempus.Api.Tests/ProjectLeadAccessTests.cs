using Allure.Net.Commons;
using Allure.Xunit.Attributes;

namespace Tempus.Api.Tests;

public sealed class ProjectLeadAccessTests
{
    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-041 Projektleitung: nur zugewiesene Projekte")]
    [Trait("TC", "TC-041")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task ProjectLead_OnlyAssignedProjects_NoPersonnelData()
    {
        string[] assignedProjects;
        int employeeId;
        using (var admin = await GroupServer.LoginAsync("andrea.schmid"))
        {
            var leadId = await GroupServer.PersonIdAsync(admin, "samira.frei");
            employeeId = await GroupServer.PersonIdAsync(admin, "nora.keller");
            assignedProjects = GroupServer.LeadProjectNames(await GroupServer.ReadStateAsync(admin), leadId);
        }

        Assert.NotEmpty(assignedProjects);

        using var projectLead = await GroupServer.LoginAsync("samira.frei");

        var report = await projectLead.GetAsync($"/api/project-report?month={GroupServer.Month}");
        GroupServer.AssertAllowed(report, "Read project report");
        Assert.Equal(assignedProjects, GroupServer.ProjectNames(await GroupServer.ReadJsonAsync(report)));

        GroupServer.AssertDenied(
            await projectLead.GetAsync($"/api/state?person={employeeId}&month={GroupServer.Month}"),
            "Read journal and absences of an employee");
        GroupServer.AssertDenied(
            await projectLead.GetAsync($"/api/hr/slip/{employeeId}?month={GroupServer.Month}"),
            "Read payslip of an employee");
    }
}
