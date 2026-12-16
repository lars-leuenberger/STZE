using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using OpenQA.Selenium;
using Tempus.TestSupport;

namespace Tempus.E2E.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class BookingTests(TempusAppFixture app) : BrowserTestBase
{
    [Fact(DisplayName = "TC-005 Buchung über die Oberfläche erfassen, ändern und löschen")]
    [Trait("TC", "TC-005")]
    [Trait("Level", "E2E")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-01")]
    [Trait("Risiko", "R-01")]
    [AllureParentSuite("E2E")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Booking_CreatedChangedDeletedInUi_PersistsAfterReload()
    {
        await SeedData.CreatePersonAsync(app.BaseUrl, "tc-005", "TC 005", "2026-10-01");

        Run(() =>
        {
            SignIn(app.BaseUrl, "tc-005");
            OpenTab("Arbeitszeiten");
            SelectMonth("2026-11");

            OpenEntryForm("2026-11-03", "08:00", "12:30", 30, SeedData.Project);
            SubmitDialog();

            Wait.Until(d => d.FindElement(By.Id("notice")).Text == "Änderung gespeichert.");
            Assert.Equal("", Driver.FindElement(By.Id("formerror")).GetAttribute("textContent"));

            Driver.Navigate().Refresh();
            Wait.Until(d => d.FindElement(By.CssSelector("nav[aria-label='Navigation']")));
            OpenTab("Arbeitszeiten");
            SelectMonth("2026-11");
            SetField(By.Id("filterDay"), "2026-11-03");

            var rows = JournalRows();
            var row = Assert.Single(rows);
            Assert.Equal("03.11.2026", row[0]);
            Assert.Equal(SeedData.Project, row[1]);
            Assert.Equal("08:00", row[2]);
            Assert.Equal("12:30", row[3]);
            Assert.Equal("30 min", row[4]);
            Assert.Equal("4:00", row[5]);

            Driver.FindElement(By.CssSelector("#view table tbody button[data-action='entry']")).Click();
            Wait.Until(d => d.FindElement(By.CssSelector("#dialog[open] input[name='to']")));
            SetField(By.CssSelector("#dialog input[name='to']"), "13:30");
            SubmitDialog();

            var changed = Wait.Until(d =>
            {
                var current = JournalRows();
                return current.Length == 1 && current[0][3] == "13:30" ? current[0] : null;
            });
            Assert.Equal("08:00", changed[2]);
            Assert.Equal("5:00", changed[5]);

            Driver.FindElement(By.CssSelector("#view table tbody button[data-action='delEntry']")).Click();
            Wait.Until(d => d.FindElement(By.CssSelector("#dialog[open] #submit")));
            SubmitDialog();

            Wait.Until(d => d.FindElements(By.CssSelector("#view p.empty")).Count == 1);
            Assert.Empty(JournalRows());

            Driver.Navigate().Refresh();
            Wait.Until(d => d.FindElement(By.CssSelector("nav[aria-label='Navigation']")));
            OpenTab("Arbeitszeiten");
            SelectMonth("2026-11");
            Assert.Empty(JournalRows());
        });
    }

    [Fact(DisplayName = "TC-051 Fehlermeldung in der Oberfläche")]
    [Trait("TC", "TC-051")]
    [Trait("Level", "E2E")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-10")]
    [Trait("Risiko", "R-10")]
    [AllureParentSuite("E2E")]
    [AllureSeverity(SeverityLevel.critical)]
    public async Task Booking_InvalidPause_ShowsMessageAndKeepsJournal()
    {
        await SeedData.CreatePersonAsync(app.BaseUrl, "tc-051", "TC 051", "2026-10-01");
        await SeedData.CreateEntryAsync(app.BaseUrl, "tc-051", "2026-11-03", "08:00", "12:00", 0);

        Run(() =>
        {
            SignIn(app.BaseUrl, "tc-051");
            OpenTab("Arbeitszeiten");
            SelectMonth("2026-11");

            OpenEntryForm("2026-11-04", "08:00", "12:00", 240, SeedData.Project);
            SubmitDialog();

            var error = Wait.Until(d =>
            {
                var text = d.FindElement(By.Id("formerror")).Text;
                return text.Length > 0 ? text : null;
            });
            Assert.Contains("Pause", error);

            Driver.FindElement(By.CssSelector("#dialog footer button[data-action='dismiss']")).Click();
            Driver.Navigate().Refresh();
            Wait.Until(d => d.FindElement(By.CssSelector("nav[aria-label='Navigation']")));
            OpenTab("Arbeitszeiten");
            SelectMonth("2026-11");

            var row = Assert.Single(JournalRows());
            Assert.Equal("03.11.2026", row[0]);
            Assert.Equal("08:00", row[2]);
            Assert.Equal("12:00", row[3]);
        });
    }
}
