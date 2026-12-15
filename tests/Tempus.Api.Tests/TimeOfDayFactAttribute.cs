namespace Tempus.Api.Tests;

/// <summary>
/// A test that depends on the time of day of the local instance, for example bookings relative to "now".
/// It is skipped outside the given window so that a run shortly after midnight does not fail without a defect.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TimeOfDayFactAttribute : FactAttribute
{
    public TimeOfDayFactAttribute(string earliest, string latest)
    {
        var now = TimeOnly.FromDateTime(DateTime.Now);
        if (now < TimeOnly.Parse(earliest) || now > TimeOnly.Parse(latest))
            Skip = $"Runs only between {earliest} and {latest} (time of the local instance).";
    }
}
