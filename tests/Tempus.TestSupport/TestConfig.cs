namespace Tempus.TestSupport;

public static class TestConfig
{
    public static bool IsCi => Environment.GetEnvironmentVariable("CI") == "true";

    public static string? Optional(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static string Require(string name) =>
        Optional(name) ?? throw new InvalidOperationException(
            $"Environment variable {name} is not set. See tests/README.md.");

    public static string DemoPassword => Require("TEMPUS_DEMO_PASSWORD");
}
