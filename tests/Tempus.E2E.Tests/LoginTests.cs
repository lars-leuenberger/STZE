using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Tempus.TestSupport;

namespace Tempus.E2E.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class LoginTests : BrowserTestBase
{
    private readonly TempusAppFixture _app;

    public LoginTests(TempusAppFixture app)
    {
        _app = app;
    }

    [Fact(DisplayName = "TC-902 Anmeldung mit gültigen Daten zeigt die Übersicht")]
    [Trait("TC", "TC-902")]
    [Trait("Level", "E2E")]
    [Trait("Priority", "P1")]
    [AllureParentSuite("E2E")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Login_WithValidCredentials_ShowsOverview() => Run(() =>
    {
        var wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(10));
        Driver.Navigate().GoToUrl(_app.BaseUrl);

        var loginField = wait.Until(d => d.FindElement(By.CssSelector("#loginform input[name='login']")));
        loginField.SendKeys("nora");
        Driver.FindElement(By.CssSelector("#loginform input[name='password']")).SendKeys(TestConfig.DemoPassword);
        Driver.FindElement(By.CssSelector("#loginform button")).Click();

        var navigation = wait.Until(d => d.FindElement(By.CssSelector("nav[aria-label='Navigation']")));
        Assert.Contains("Übersicht", navigation.Text);
    });
}
