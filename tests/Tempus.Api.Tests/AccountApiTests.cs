using System.Net;
using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class AccountApiTests(TempusAppFixture app)
{
    [Fact(DisplayName = "TC-055 Passwortwechsel")]
    [Trait("TC", "TC-055")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [Trait("Testziel", "Z-12")]
    [Trait("Risiko", "R-12")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task PasswordChange_ChecksOldPasswordAndLength_AndEndsOtherSessions()
    {
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-055", "2026-10-01");
        using var sessionA = await LocalApp.SignInAsync(app.BaseUrl, "tc-055");
        using var sessionB = await LocalApp.SignInAsync(app.BaseUrl, "tc-055");

        Task<HttpResponseMessage> Change(TempusApiClient api, string oldPassword, string newPassword) =>
            api.PostAsync("/api/password", new { old = oldPassword, newPassword });
        var nine = new string('a', 9);
        var ten = new string('b', 10);
        var max = new string('c', 128);

        // 1-3: wrong old password and lengths 9 and 129 are rejected
        await LocalApp.AssertRejectedAsync(await Change(sessionA, "wrong-password", ten), "Wrong old password", "Bisheriges Passwort");
        await LocalApp.AssertRejectedAsync(await Change(sessionA, TestConfig.DemoPassword, nine), "9 characters", "10 bis 128");
        await LocalApp.AssertRejectedAsync(await Change(sessionA, TestConfig.DemoPassword, new string('d', 129)), "129 characters", "10 bis 128");

        // 4-5: 10 characters are accepted and end the existing sessions
        LocalApp.AssertAccepted(await Change(sessionA, TestConfig.DemoPassword, ten), "10 characters");
        Assert.Equal(HttpStatusCode.Unauthorized, (await sessionB.GetAsync($"/api/state?month={LocalApp.Month}")).StatusCode);

        // 6: 128 characters are accepted and work for the login
        using var renewed = await LocalApp.SignInAsync(app.BaseUrl, "tc-055", ten);
        LocalApp.AssertAccepted(await Change(renewed, ten, max), "128 characters");
        using var final = await LocalApp.SignInAsync(app.BaseUrl, "tc-055", max);
        LocalApp.AssertAccepted(await final.GetAsync($"/api/state?month={LocalApp.Month}"), "Read state with the new password");
    }

    [Fact(DisplayName = "TC-056 Anmeldebegrenzung nach zehn Fehlversuchen")]
    [Trait("TC", "TC-056")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [Trait("Testziel", "Z-12")]
    [Trait("Risiko", "R-12")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task Login_AfterTenFailures_IsBlockedUntilTheWindowEnds()
    {
        await LocalApp.CreatePersonAsync(app.BaseUrl, "tc-056", "2026-10-01");
        using var api = new TempusApiClient(app.BaseUrl);

        for (var i = 1; i <= 10; i++)
        {
            var failed = await api.LoginAsync("tc-056", "wrong-password");
            Assert.True(failed.StatusCode == HttpStatusCode.Unauthorized, $"Attempt {i}: expected 401 but got {(int)failed.StatusCode}");
        }

        // the correct password is blocked as well (A-18)
        Assert.Equal((HttpStatusCode)429, (await api.LoginAsync("tc-056", TestConfig.DemoPassword)).StatusCode);

        await Task.Delay(TimeSpan.FromSeconds(121));
        LocalApp.AssertAccepted(await api.LoginAsync("tc-056", TestConfig.DemoPassword), "Login after the window");
    }

    [Fact(DisplayName = "TC-057 Konto anlegen: Login und Anfangssaldo")]
    [Trait("TC", "TC-057")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [Trait("Testziel", "Z-12")]
    [Trait("Risiko", "R-12")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task CreateAccount_ChecksLoginFormatUniquenessAndOpeningBalance()
    {
        using var admin = await LocalApp.SignInAsync(app.BaseUrl, "admin");
        Task<HttpResponseMessage> Create(string login, int opening = 0) =>
            admin.PostAsync("/api/people", LocalApp.NewAccount(login, opening: opening));

        // a-b: capital letters and blanks violate the login format (F22)
        await LocalApp.AssertRejectedAsync(await Create("Test.User"), "a) capital letters");
        await LocalApp.AssertRejectedAsync(await Create("test user"), "b) blank");

        // c-g: unique login and opening balance within ±600000 minutes
        LocalApp.AssertAccepted(await Create("tc-057.a_1", 600000), "c) valid login, +600000");
        await LocalApp.AssertRejectedAsync(await Create("tc-057.a_1"), "d) login taken", "vergeben");
        LocalApp.AssertAccepted(await Create("tc-057b", -600000), "e) -600000");
        await LocalApp.AssertRejectedAsync(await Create("tc-057c", 600001), "f) +600001");
        await LocalApp.AssertRejectedAsync(await Create("tc-057d", -600001), "g) -600001");

        var logins = (await LocalApp.ReadStateAsync(admin)).GetProperty("people").EnumerateArray()
            .Select(p => p.GetProperty("login").GetString()!).ToArray();
        Assert.Contains("tc-057.a_1", logins);
        Assert.Contains("tc-057b", logins);
        Assert.DoesNotContain(logins, l => l.StartsWith("test", StringComparison.OrdinalIgnoreCase) || l is "tc-057c" or "tc-057d");
    }
}
