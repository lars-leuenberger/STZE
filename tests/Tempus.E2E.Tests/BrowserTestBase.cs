using System.Runtime.CompilerServices;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace Tempus.E2E.Tests;

public abstract class BrowserTestBase : IDisposable
{
    protected IWebDriver Driver { get; }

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
            ((ITakesScreenshot)Driver).GetScreenshot().SaveAsFile(Path.Combine(dir, name + ".png"));
            File.WriteAllText(Path.Combine(dir, name + ".html"), $"<!-- {Driver.Url} -->\n{Driver.PageSource}");
        }
        catch (Exception) {}
    }

    public void Dispose() => Driver.Quit();
}
