using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using System.Text.Json;

namespace Tempus.Api.Tests;

public sealed class AdminAccessTests
{
    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-044 Administration: übergreifender Lesezugriff")]
    [Trait("TC", "TC-044")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Admin_CrossFunctionReadAccess_Allowed()
    {
        using var admin = await GroupServer.LoginAsync("andrea.schmid");
        var employeeId = await GroupServer.PersonIdAsync(admin, "nora.keller");

        var ownState = await GroupServer.ReadStateAsync(admin);
        var accounts = ownState.GetProperty("people").EnumerateArray()
            .Select(p => p.GetProperty("login").GetString()).ToArray();
        Assert.Contains("nora.keller", accounts, StringComparer.OrdinalIgnoreCase);
        Assert.True(accounts.Length > 1, "Account list must contain more than the own account");

        var report = await admin.GetAsync($"/api/project-report?month={GroupServer.Month}");
        GroupServer.AssertAllowed(report, "Read project report");
        Assert.Equal(GroupServer.AllProjectNames(ownState), GroupServer.ProjectNames(await GroupServer.ReadJsonAsync(report)));

        GroupServer.AssertAllowed(
            await admin.GetAsync($"/api/hr/hours?month={GroupServer.Month}"),
            "Read hours list");

        var employeeState = await GroupServer.ReadStateAsync(admin, employeeId);
        Assert.Equal(JsonValueKind.Array, employeeState.GetProperty("entries").ValueKind);
        Assert.Equal(JsonValueKind.Array, employeeState.GetProperty("audit").ValueKind);
    }
}
