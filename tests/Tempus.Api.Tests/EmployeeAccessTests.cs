using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using System.Text.Json;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

public sealed class EmployeeAccessTests
{
    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-039 Mitarbeit: eigene Daten erlaubt, fremde verweigert")]
    [Trait("TC", "TC-039")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Employee_OwnData_AllowedAndForeignDataDenied()
    {
        int foreignPersonId, foreignEntryId;
        object foreignEntry;
        using (var hr = await GroupServer.LoginAsync("elena.rossi"))
        {
            foreignPersonId = await GroupServer.PersonIdAsync(hr, "luca.meier");
            var entries = (await GroupServer.ReadStateAsync(hr, foreignPersonId)).GetProperty("entries").EnumerateArray().ToArray();
            Assert.NotEmpty(entries);
            var entry = entries[0];
            foreignEntryId = entry.GetProperty("id").GetInt32();
            foreignEntry = new
            {
                day = entry.GetProperty("day").GetString(),
                from = GroupServer.Clock(entry.GetProperty("fromMin").GetInt32()),
                to = GroupServer.Clock(entry.GetProperty("toMin").GetInt32()),
                pause = entry.GetProperty("pause").GetInt32(),
                projectId = entry.GetProperty("projectId").GetInt32(),
                note = entry.GetProperty("note").GetString(),
            };
        }

        using var employee = await GroupServer.LoginAsync("nora.keller");

        var own = await employee.GetAsync($"/api/state?month={GroupServer.Month}");
        GroupServer.AssertAllowed(own, "Read own journal and time account");
        var ownState = await GroupServer.ReadJsonAsync(own);
        Assert.Equal(JsonValueKind.Object, ownState.GetProperty("summary").ValueKind);

        GroupServer.AssertDenied(
            await employee.GetAsync($"/api/state?person={foreignPersonId}&month={GroupServer.Month}"),
            "Read foreign journal");
        GroupServer.AssertDenied(
            await employee.PutAsync($"/api/entries/{foreignEntryId}", foreignEntry),
            "Change foreign entry");
        GroupServer.AssertDenied(
            await employee.DeleteAsync($"/api/entries/{foreignEntryId}"),
            "Delete foreign entry");
    }

    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-040 Mitarbeit: übergreifende Funktionen verweigert")]
    [Trait("TC", "TC-040")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Employee_CrossFunctions_Denied()
    {
        int foreignPersonId;
        using (var hr = await GroupServer.LoginAsync("elena.rossi"))
            foreignPersonId = await GroupServer.PersonIdAsync(hr, "luca.meier");

        using var employee = await GroupServer.LoginAsync("nora.keller");

        GroupServer.AssertDenied(
            await employee.GetAsync($"/api/project-report?month={GroupServer.Month}"),
            "Read project report");
        GroupServer.AssertDenied(
            await employee.GetAsync($"/api/hr/hours?month={GroupServer.Month}"),
            "Read HR hours list");
        GroupServer.AssertDenied(
            await employee.GetAsync($"/api/hr/slip/{foreignPersonId}?month={GroupServer.Month}"),
            "Read foreign payslip");

        var people = (await GroupServer.ReadStateAsync(employee)).GetProperty("people").EnumerateArray().ToArray();
        Assert.Single(people);
        Assert.Equal("nora.keller", people[0].GetProperty("login").GetString(), ignoreCase: true);

        GroupServer.AssertDenied(
            await employee.PostAsync("/api/people", GroupServer.NewAccount("tc-040")),
            "Create account");
    }

    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-045 Ohne gültige Sitzung kein Zugriff")]
    [Trait("TC", "TC-045")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Employee_WithoutValidSession_Denied()
    {
        using (var anonymous = GroupServer.NewClient())
        {
            GroupServer.AssertDenied(
                await anonymous.GetAsync($"/api/state?month={GroupServer.Month}"),
                "Read journal without session");
            GroupServer.AssertDenied(
                await anonymous.GetAsync($"/api/project-report?month={GroupServer.Month}"),
                "Read project report without session");
            GroupServer.AssertDenied(
                await anonymous.GetAsync($"/api/hr/hours?month={GroupServer.Month}"),
                "Read HR hours list without session");
        }

        string oldSession;
        using (var employee = GroupServer.NewClient())
        {
            var login = await employee.LoginAsync("nora.keller", TestConfig.Require("TEMPUS_GROUP_PASSWORD"));
            Assert.True(login.IsSuccessStatusCode, $"Employee login failed: {(int)login.StatusCode}");
            oldSession = login.Headers.GetValues("Set-Cookie").First().Split(';')[0];
            var logout = await employee.LogoutAsync();
            Assert.True(logout.IsSuccessStatusCode, $"Employee logout failed: {(int)logout.StatusCode}");
        }

        using var replay = GroupServer.NewClient();
        GroupServer.AssertDenied(
            await replay.GetWithCookieAsync($"/api/state?month={GroupServer.Month}", oldSession),
            "Read journal with logged-out session");
    }

    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-046 Einsicht ins Änderungsprotokoll nur für eigene Daten und Personalbüro")]
    [Trait("TC", "TC-046")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-09")]
    [Trait("Risiko", "R-09")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Employee_AuditLog_VisibleOnlyForOwnerAndHr()
    {
        int employeeId, foreignPersonId;
        using (var hr = await GroupServer.LoginAsync("elena.rossi"))
        {
            employeeId = await GroupServer.PersonIdAsync(hr, "nora.keller");
            foreignPersonId = await GroupServer.PersonIdAsync(hr, "luca.meier");
            var allowed = await GroupServer.ReadStateAsync(hr, employeeId);
            Assert.Equal(JsonValueKind.Array, allowed.GetProperty("audit").ValueKind);
        }

        using (var employee = await GroupServer.LoginAsync("nora.keller"))
        {
            var own = await GroupServer.ReadStateAsync(employee, employeeId);
            Assert.Equal(JsonValueKind.Array, own.GetProperty("audit").ValueKind);
            GroupServer.AssertDenied(
                await employee.GetAsync($"/api/state?person={foreignPersonId}&month={GroupServer.Month}"),
                "Read audit log of another employee");
        }

        using var projectLead = await GroupServer.LoginAsync("mara.vogel");
        GroupServer.AssertDenied(
            await projectLead.GetAsync($"/api/state?person={employeeId}&month={GroupServer.Month}"),
            "Read audit log as project lead");
    }
}
