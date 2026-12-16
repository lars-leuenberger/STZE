using Allure.Net.Commons;
using Allure.Xunit.Attributes;

namespace Tempus.Api.Tests;

public sealed class HrAccessTests
{
    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-043 HR: Personaldaten erlaubt, Administration verweigert")]
    [Trait("TC", "TC-043")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Hr_PersonnelDataAllowed_AdministrationDenied()
    {
        using var hr = await GroupServer.LoginAsync("elena.rossi");
        var employeeId = await GroupServer.PersonIdAsync(hr, "nora.keller");

        var employeeState = await GroupServer.ReadStateAsync(hr, employeeId);
        GroupServer.AssertAllowed(
            await hr.GetAsync($"/api/hr/hours?month={GroupServer.Month}"),
            "Read hours list");
        GroupServer.AssertAllowed(
            await hr.GetAsync($"/api/hr/slip/{employeeId}?month={GroupServer.Month}"),
            "Read payslip of an employee");

        GroupServer.AssertDenied(
            await hr.GetAsync($"/api/project-report?month={GroupServer.Month}"),
            "Read project report");
        GroupServer.AssertDenied(
            await hr.PostAsync("/api/people", GroupServer.NewAccount("tc-043")),
            "Create account");
        GroupServer.AssertDenied(
            await hr.PostAsync($"/api/people/{employeeId}/plan", GroupServer.CurrentPlan(employeeState)),
            "Change weekly plan of an employee");
        GroupServer.AssertDenied(
            await hr.PostAsync("/api/projects", new { name = "TC-043" }),
            "Create project");
    }
}
