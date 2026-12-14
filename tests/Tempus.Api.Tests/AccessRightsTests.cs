using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

public sealed class AccessRightsTests
{
    [RequiresEnvFact("TEMPUS_BASE_URL", "TEMPUS_ENTRANCE_USER", "TEMPUS_ENTRANCE_PASSWORD", "TEMPUS_GROUP_PASSWORD",
        DisplayName = "TC-903 Mitarbeit darf die HR-Stundenliste nicht lesen, das Personalbüro schon")]
    [Trait("TC", "TC-903")]
    [Trait("Level", "AccessRights")]
    [Trait("Priority", "P1")]
    [AllureParentSuite("AccessRights")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Employee_CannotReadHrHours_ButHrCan()
    {
        var month = DateTime.Today.ToString("yyyy-MM");

        using (var hr = NewClient())
        {
            var login = await hr.LoginAsync("elena.rossi", TestConfig.Require("TEMPUS_GROUP_PASSWORD"));
            Assert.True(login.IsSuccessStatusCode, $"HR login failed: {(int)login.StatusCode}");
            var allowed = await hr.GetAsync($"/api/hr/hours?month={month}");
            Assert.True(allowed.IsSuccessStatusCode, $"HR must be allowed, got {(int)allowed.StatusCode}");
        }

        using (var employee = NewClient())
        {
            var login = await employee.LoginAsync("nora.keller", TestConfig.Require("TEMPUS_GROUP_PASSWORD"));
            Assert.True(login.IsSuccessStatusCode, $"Employee login failed: {(int)login.StatusCode}");
            var denied = await employee.GetAsync($"/api/hr/hours?month={month}");
            Assert.False(denied.IsSuccessStatusCode, $"Employee must be rejected, got {(int)denied.StatusCode}");
        }
    }

    private static TempusApiClient NewClient() => new(
        TestConfig.Require("TEMPUS_BASE_URL"),
        TestConfig.Require("TEMPUS_ENTRANCE_USER"),
        TestConfig.Require("TEMPUS_ENTRANCE_PASSWORD"));
}
