using System.Globalization;
using Allure.Xunit.Attributes;
using Allure.Net.Commons;

namespace Tempus.Core.Tests;

public class LohnTests
{
    private static decimal Betrag(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    private static LohnEingabe Eingabe(string modell = "Stundenlohn", string ansatz = "30.00", string korrektur = "0", string zulagen = "20.00", string sozialbeitraege = "35.00")
        => new("Testfirma", modell, Betrag(ansatz), Betrag(korrektur), Betrag(zulagen), Betrag(sozialbeitraege), 0, 0, 0, 0, "", false);

    [Fact(DisplayName = "TC-034 Lohn gemäss Abnahmebeispiel")]
    [Trait("TC", "TC-034")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-08")]
    [Trait("Risiko", "R-08")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_AcceptanceExample_ReturnsExpectedAmounts()
    {
        var betrag = Lohn.Berechne(Eingabe(), 480);

        Assert.Equal(240.00m, betrag.Basis);
        Assert.Equal(260.00m, betrag.Brutto);
        Assert.Equal(35.00m, betrag.Abzuege);
        Assert.Equal(225.00m, betrag.Netto);
    }

    [Theory(DisplayName = "TC-035 Kaufmännische Rundung auf Rappen")]
    [InlineData("33.33", 430, "238.87")]
    [InlineData("0.01", 30, "0.01")]
    [Trait("TC", "TC-035")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-08")]
    [Trait("Risiko", "R-08")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_HourlyRateWithMidpoint_RoundsAwayFromZero(string ansatz, int minuten, string basis)
    {
        var betrag = Lohn.Berechne(Eingabe(ansatz: ansatz, zulagen: "0", sozialbeitraege: "0"), minuten);

        Assert.Equal(Betrag(basis), betrag.Basis);
    }

    [Theory(DisplayName = "TC-036 Gültige Betragsgrenzen")]
    [InlineData("0", "1000000.00", "35.00", "1000240.00", "1000205.00")]
    [InlineData("-10.00", "20.00", "35.00", "250.00", "215.00")]
    [InlineData("0", "20.00", "260.00", "260.00", "0.00")]
    [Trait("TC", "TC-036")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-08")]
    [Trait("Risiko", "R-08")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_AmountsAtLimit_ReturnsGrossAndNet(string korrektur, string zulagen, string sozialbeitraege, string brutto, string netto)
    {
        var betrag = Lohn.Berechne(Eingabe(korrektur: korrektur, zulagen: zulagen, sozialbeitraege: sozialbeitraege), 480);

        Assert.Equal(Betrag(brutto), betrag.Brutto);
        Assert.Equal(Betrag(netto), betrag.Netto);
    }

    [Theory(DisplayName = "TC-036 Ungültige Betragsgrenzen abweisen")]
    [InlineData("0", "1000000.01", "35.00")]
    [InlineData("0", "20.005", "35.00")]
    [InlineData("0", "-10.00", "35.00")]
    [InlineData("0", "20.00", "260.01")]
    [InlineData("-300.00", "20.00", "35.00")]
    [Trait("TC", "TC-036")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-08")]
    [Trait("Risiko", "R-08")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_InvalidAmounts_ThrowsFachfehler(string korrektur, string zulagen, string sozialbeitraege)
    {
        var eingabe = Eingabe(korrektur: korrektur, zulagen: zulagen, sozialbeitraege: sozialbeitraege);

        Assert.Throws<Fachfehler>(() => Lohn.Berechne(eingabe, 480));
    }

    [Fact(DisplayName = "TC-036 Unbekanntes Lohnmodell abweisen")]
    [Trait("TC", "TC-036")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-08")]
    [Trait("Risiko", "R-08")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_UnknownModel_ThrowsFachfehler()
    {
        Assert.Throws<Fachfehler>(() => Lohn.Berechne(Eingabe(modell: "Wochenlohn"), 480));
    }

    [Theory(DisplayName = "TC-037 Monatslohn ohne Umrechnung")]
    [InlineData(0)]
    [InlineData(9600)]
    [Trait("TC", "TC-037")]
    [Trait("Level", "Unit")]
    [Trait("Priority", "P1")]
    [Trait("Testziel", "Z-08")]
    [Trait("Risiko", "R-08")]
    [AllureParentSuite("Unit")]
    [AllureSeverity(SeverityLevel.critical)]
    public void Berechne_MonthlySalary_ReturnsRateAsBasis(int minuten)
    {
        var betrag = Lohn.Berechne(Eingabe(modell: "Monatslohn", ansatz: "5000.00"), minuten);

        Assert.Equal(5000.00m, betrag.Basis);
    }
}
