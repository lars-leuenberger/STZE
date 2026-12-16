using Allure.Xunit.Attributes;
using Allure.Net.Commons;

namespace Tempus.Core.Tests;

public class ArbeitszeitTests
{
    [Fact(DisplayName = "TC-001 Netto-Arbeitszeit berechnen")]
    [Trait("TC", "TC-001")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-01")]
    [Trait("Risiko", "R-01")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Netto_ValidTimes_ReturnsNetMinutes()
    {
        Assert.Equal(240, Arbeitszeit.Netto(480, 750, 30));
        Assert.Equal(1440, Arbeitszeit.Netto(0, 1440, 0));
    }

    [Theory(DisplayName = "TC-006 Gültiges Datum an den Grenzen einlesen")]
    [InlineData("2000-01-01", 2000, 1, 1)]
    [InlineData("2099-12-31", 2099, 12, 31)]
    [Trait("TC", "TC-006")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Datum_BoundaryDate_ReturnsDate(string text, int year, int month, int day)
    {
        Assert.Equal(new DateOnly(year, month, day), Arbeitszeit.Datum(text));
    }

    [Theory(DisplayName = "TC-006 Ungültiges Datum an den Grenzen abweisen")]
    [InlineData("1999-12-31")]
    [InlineData("2100-01-01")]
    [InlineData("2026-13-01")]
    [Trait("TC", "TC-006")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Datum_InvalidDate_ThrowsFachfehler(string text)
    {
        Assert.Throws<Fachfehler>(() => Arbeitszeit.Datum(text));
    }

    [Theory(DisplayName = "TC-006 Gültige Uhrzeit an den Grenzen einlesen")]
    [InlineData("00:00", false, 0)]
    [InlineData("23:59", false, 1439)]
    [InlineData("24:00", true, 1440)]
    [Trait("TC", "TC-006")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Minute_BoundaryTime_ReturnsMinutes(string text, bool tagesende, int expected)
    {
        Assert.Equal(expected, Arbeitszeit.Minute(text, tagesende));
    }

    [Theory(DisplayName = "TC-006 Ungültige Uhrzeit an den Grenzen abweisen")]
    [InlineData("24:00", false)]
    [InlineData("25:00", false)]
    [InlineData("25:00", true)]
    [InlineData("7:5", false)]
    [Trait("TC", "TC-006")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Minute_InvalidTime_ThrowsFachfehler(string text, bool tagesende)
    {
        Assert.Throws<Fachfehler>(() => Arbeitszeit.Minute(text, tagesende));
    }

    [Theory(DisplayName = "TC-007 Pause und Reihenfolge gültig an den Grenzen")]
    [InlineData(480, 720, 0, 240)]
    [InlineData(480, 720, 239, 1)]
    [Trait("TC", "TC-007")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Netto_BoundaryBreak_ReturnsNetMinutes(int von, int bis, int pause, int expected)
    {
        Assert.Equal(expected, Arbeitszeit.Netto(von, bis, pause));
    }

    [Theory(DisplayName = "TC-007 Pause und Reihenfolge ungültig an den Grenzen")]
    [InlineData(480, 720, 240)]
    [InlineData(480, 720, -1)]
    [InlineData(480, 480, 0)]
    [InlineData(720, 480, 0)]
    [InlineData(-1, 60, 0)]
    [InlineData(0, 1441, 0)]
    [Trait("TC", "TC-007")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Netto_InvalidBreakOrOrder_ThrowsFachfehler(int von, int bis, int pause)
    {
        Assert.Throws<Fachfehler>(() => Arbeitszeit.Netto(von, bis, pause));
    }

    [Theory(DisplayName = "TC-017 Tageswert ohne Abwesenheit")]
    [InlineData(480, 540, 60)]
    [InlineData(0, 120, 120)]
    [InlineData(480, 0, -480)]
    [Trait("TC", "TC-017")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-04")]
    [Trait("Risiko", "R-04")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_NoAbsence_ReturnsDifferenceWithoutCredit(int plan, int arbeit, int differenz)
    {
        var wert = Arbeitszeit.Berechne(plan, arbeit, null);

        Assert.Equal(plan, wert.Soll);
        Assert.Equal(0, wert.Gutschrift);
        Assert.Equal(differenz, wert.Differenz);
    }

    [Theory(DisplayName = "TC-021 Tageswert je Abwesenheitsart")]
    [InlineData("Ferien", 480, 480, 0)]
    [InlineData("Krankheit", 480, 480, 0)]
    [InlineData("Gleitzeitabbau", 480, 0, -480)]
    [InlineData("Unbezahlter Urlaub", 0, 0, 0)]
    [InlineData("Sabbatical", 0, 0, 0)]
    [Trait("TC", "TC-021")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-05")]
    [Trait("Risiko", "R-05")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_ApprovedAbsence_ReturnsExpectedTargetCreditAndDifference(string art, int soll, int gutschrift, int differenz)
    {
        var wert = Arbeitszeit.Berechne(480, 0, art);

        Assert.Equal(soll, wert.Soll);
        Assert.Equal(gutschrift, wert.Gutschrift);
        Assert.Equal(differenz, wert.Differenz);
    }

    [Theory(DisplayName = "TC-060 Wochentag Montag bis Sonntag")]
    [InlineData(2026, 11, 2, 0)]
    [InlineData(2026, 11, 3, 1)]
    [InlineData(2026, 11, 4, 2)]
    [InlineData(2026, 11, 5, 3)]
    [InlineData(2026, 11, 6, 4)]
    [InlineData(2026, 11, 7, 5)]
    [InlineData(2026, 11, 8, 6)]
    [Trait("TC", "TC-060")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-04")]
    [Trait("Risiko", "R-04")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Wochentag_DayOfWeek_ReturnsIndexStartingAtMonday(int year, int month, int day, int expected)
    {
        Assert.Equal(expected, Arbeitszeit.Wochentag(new DateOnly(year, month, day)));
    }

    [Theory(DisplayName = "TC-061 Datum als ISO-Text ausgeben")]
    [InlineData(2000, 1, 1, "2000-01-01")]
    [InlineData(2026, 2, 5, "2026-02-05")]
    [InlineData(2099, 12, 31, "2099-12-31")]
    [Trait("TC", "TC-061")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-02")]
    [Trait("Risiko", "R-02")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Iso_Date_ReturnsPaddedIsoText(int year, int month, int day, string expected)
    {
        Assert.Equal(expected, new DateOnly(year, month, day).Iso());
    }

    [Fact(DisplayName = "TC-021 Liste der Abwesenheitsarten")]
    [Trait("TC", "TC-021")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-05")]
    [Trait("Risiko", "R-05")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Abwesenheitsarten_Default_ContainsExactlyTheFiveTypes()
    {
        Assert.Equivalent(
            new[] { "Ferien", "Krankheit", "Gleitzeitabbau", "Unbezahlter Urlaub", "Sabbatical" },
            Arbeitszeit.Abwesenheitsarten,
            strict: true);
    }
}
