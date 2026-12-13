using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresEnvFactAttribute : FactAttribute
{
    public RequiresEnvFactAttribute(params string[] names)
    {
        if (TestConfig.IsCi) return;
        var missing = names.Where(n => TestConfig.Optional(n) == null).ToArray();
        if (missing.Length > 0)
            Skip = "Missing environment variables: " + string.Join(", ", missing);
    }
}
