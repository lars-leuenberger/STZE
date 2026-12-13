namespace Tempus.Core.Tests;

public class WorkingTimeTests
{
    [Fact(DisplayName = "TC-900 Nettoarbeitszeit berechnen")]
    [Trait("TC", "TC-900")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    public void Calculate_NetWorkingHours_ReturnsCorrectResult()
    {
        Assert.Equal(240, Arbeitszeit.Netto(480, 750, 30));
        Assert.Equal(1440, Arbeitszeit.Netto(0, 1440, 0));
    }
}
