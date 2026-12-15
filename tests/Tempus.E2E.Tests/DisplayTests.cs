using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using OpenQA.Selenium;
using Tempus.TestSupport;

namespace Tempus.E2E.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class DisplayTests(TempusAppFixture app) : BrowserTestBase
{
    [Fact(DisplayName = "TC-058 Person und Monat in Ansichten, doppelte Namen")]
    [Trait("TC", "TC-058")]
    [Trait("Level", "E2E")]
    [Trait("Priority", "P3")]
    [Trait("Testziel", "Z-13")]
    [Trait("Risiko", "R-13")]
    [AllureParentSuite("E2E")]
    [AllureSeverity(SeverityLevel.minor)]
    public async Task Views_DuplicateDisplayNames_ShowPersonUniquelyAndMonth()
    {
        await SeedData.CreatePersonAsync(app.BaseUrl, "tc-058a", "Martina Müller", "2026-10-01");
        await SeedData.CreatePersonAsync(app.BaseUrl, "tc-058b", "Martina Müller", "2026-10-01");
        var personId = await SeedData.PersonIdAsync(app.BaseUrl, "tc-058b");

        Run(() =>
        {
            SignIn(app.BaseUrl, "hr");
            OpenTab("Arbeitszeiten");
            SelectPerson(personId);
            SelectMonth("2026-11");

            AssertPersonAndMonthShown();

            OpenTab("Monatsauswertung");
            AssertPersonAndMonthShown();
        });
    }

    [Fact(DisplayName = "TC-059 Statusanzeigen für Monat und Stempeluhr")]
    [Trait("TC", "TC-059")]
    [Trait("Level", "E2E")]
    [Trait("Priority", "P3")]
    [Trait("Testziel", "Z-13")]
    [Trait("Risiko", "R-13")]
    [AllureParentSuite("E2E")]
    [AllureSeverity(SeverityLevel.minor)]
    public async Task Views_MonthAndTimerStatus_AreDisplayed()
    {
        await SeedData.CreatePersonAsync(app.BaseUrl, "tc-059", "TC 059", "2026-10-01");
        await SeedData.CloseMonthAsync(app.BaseUrl, "tc-059", "2026-10");

        Run(() =>
        {
            SignIn(app.BaseUrl, "tc-059");
            OpenTab("Monatsauswertung");

            SelectMonth("2026-10");
            Assert.Equal("Abgeschlossen", MonthStatus());

            SelectMonth("2026-11");
            Assert.Equal("Offen", MonthStatus());

            OpenTab("Übersicht");
            Assert.Equal("Gestoppt", TimerStatus());

            Driver.FindElement(By.CssSelector("button[data-action='start']")).Click();
            Wait.Until(d => d.FindElement(By.CssSelector("#dialog[open] #submit")));
            SubmitDialog();
            Wait.Until(d => TimerStatus() == "Läuft");

            Thread.Sleep(TimeSpan.FromSeconds(61));

            Driver.FindElement(By.CssSelector("button[data-action='stop']")).Click();
            Wait.Until(d => d.FindElement(By.CssSelector("#dialog[open] #submit")));
            SubmitDialog();
            Wait.Until(d => TimerStatus() == "Gestoppt");
        });
    }

    private void AssertPersonAndMonthShown()
    {
        var content = Driver.FindElement(By.CssSelector(".content")).GetAttribute("textContent")!;
        Assert.Contains("Martina Müller", content);
        Assert.Contains("tc-058b", content);
        Assert.DoesNotContain("tc-058a", content);
        Assert.Contains("2026-11", content);
        Assert.Contains("November 2026", content);
    }

    private string MonthStatus() =>
        Driver.FindElement(By.CssSelector("#view .actions .pill")).GetAttribute("textContent")!.Trim();

    private string TimerStatus() =>
        Driver.FindElement(By.XPath("//section[contains(@class,'panel')][.//h2[normalize-space()='Stempeluhr']]//span[contains(@class,'pill')]"))
            .GetAttribute("textContent")!.Trim();
}
