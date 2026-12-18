using System.Runtime.CompilerServices;
using System.Text;
using Allure.Net.Commons;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using Tempus.TestSupport;

namespace Tempus.E2E.Tests;

public abstract class BrowserTestBase : IDisposable
{
    protected IWebDriver Driver { get; }

    protected WebDriverWait Wait
    {
        get
        {
            var wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(10));
            wait.IgnoreExceptionTypes(typeof(StaleElementReferenceException));
            return wait;
        }
    }

    protected BrowserTestBase()
    {
        var options = new ChromeOptions();
        options.AddArgument("--headless=new");
        options.AddArgument("--window-size=1400,900");
        if (Environment.GetEnvironmentVariable("CI") == "true")
        {
            options.AddArgument("--no-sandbox");
            options.AddArgument("--disable-dev-shm-usage");
        }
        Driver = new ChromeDriver(options);
    }

    protected void SignIn(string baseUrl, string login)
    {
        Driver.Navigate().GoToUrl(baseUrl);
        Wait.Until(d => d.FindElement(By.CssSelector("#loginform input[name='login']"))).SendKeys(login);
        Driver.FindElement(By.CssSelector("#loginform input[name='password']")).SendKeys(TestConfig.DemoPassword);
        Driver.FindElement(By.CssSelector("#loginform button")).Click();
        Wait.Until(d => d.FindElement(By.CssSelector("nav[aria-label='Navigation']")));
    }

    protected void OpenTab(string title) =>
        Driver.FindElement(By.XPath($"//nav[@aria-label='Navigation']//button[normalize-space()='{title}']")).Click();

    protected void SetField(By by, string value)
    {
        var element = Driver.FindElement(by);
        ((IJavaScriptExecutor)Driver).ExecuteScript(
            "const e = arguments[0]; e.value = arguments[1];" +
            "e.dispatchEvent(new Event('input', { bubbles: true }));" +
            "e.dispatchEvent(new Event('change', { bubbles: true }));",
            element, value);
    }

    protected void SelectMonth(string month)
    {
        SetField(By.Id("month"), month);
        Wait.Until(d =>
        {
            try { return d.FindElement(By.CssSelector(".report-head")).GetAttribute("textContent")!.EndsWith(month); }
            catch (StaleElementReferenceException) { return false; }
        });
    }

    protected void SelectPerson(int personId)
    {
        var select = Driver.FindElement(By.Id("person"));
        new SelectElement(select).SelectByValue(personId.ToString());
        Wait.Until(d =>
        {
            try { return !select.Enabled; }
            catch (StaleElementReferenceException) { return true; }
        });
    }

    protected void OpenEntryForm(string day, string from, string to, int pause, string project)
    {
        Driver.FindElement(By.CssSelector("button[data-action='entry']")).Click();
        Wait.Until(d => d.FindElement(By.CssSelector("#dialog[open] input[name='day']")));
        SetField(By.CssSelector("#dialog input[name='day']"), day);
        new SelectElement(Driver.FindElement(By.CssSelector("#dialog select[name='projectId']"))).SelectByText(project);
        SetField(By.CssSelector("#dialog input[name='from']"), from);
        SetField(By.CssSelector("#dialog input[name='to']"), to);
        SetField(By.CssSelector("#dialog input[name='pause']"), pause.ToString());
    }

    protected void SubmitDialog() => Driver.FindElement(By.Id("submit")).Click();

    // Reads all cells in one script call: the UI re-renders the table, so separate calls can hit stale elements.
    protected string[][] JournalRows()
    {
        var rows = (IReadOnlyCollection<object>)((IJavaScriptExecutor)Driver).ExecuteScript(
            "return Array.from(document.querySelectorAll('#view table tbody tr'), " +
            "row => Array.from(row.querySelectorAll('td'), cell => cell.textContent.trim()));")!;
        return rows
            .Select(row => ((IReadOnlyCollection<object>)row).Cast<string>().ToArray())
            .ToArray();
    }

    protected void Run(Action test, [CallerMemberName] string name = "")
    {
        try
        {
            test();
        }
        catch
        {
            SaveEvidence(name);
            throw;
        }
    }

    private void SaveEvidence(string name)
    {
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "screenshots");
            Directory.CreateDirectory(dir);
            var screenshot = ((ITakesScreenshot)Driver).GetScreenshot();
            var html = $"<!-- {Driver.Url} -->\n{Driver.PageSource}";
            screenshot.SaveAsFile(Path.Combine(dir, name + ".png"));
            File.WriteAllText(Path.Combine(dir, name + ".html"), html);
            AllureApi.AddAttachment("screenshot", "image/png", screenshot.AsByteArray, ".png");
            AllureApi.AddAttachment("page source", "text/html", Encoding.UTF8.GetBytes(html), ".html");
        }
        catch (Exception) {}
    }

    public void Dispose() => Driver.Quit();
}
