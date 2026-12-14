using Allure.Net.Commons;
using Allure.Xunit.Attributes;
using System.Net;
using System.Text.Json;
using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[Collection(TempusAppCollection.Name)]
public sealed class LoginApiTests(TempusAppFixture app)
{
    [Fact(DisplayName = "TC-901 Anmeldung mit gültigen Daten ermöglicht den Zugriff auf den Zustand")]
    [Trait("TC", "TC-901")]
    [Trait("Level", "Api")]
    [Trait("Priority", "P2")]
    [AllureParentSuite("Api")]
    [AllureSeverity(SeverityLevel.normal)]
    public async Task Login_WithValidCredentials_AllowsReadingState()
    {
        using var api = new TempusApiClient(app.BaseUrl);

        var before = await api.GetAsync("/api/state");
        Assert.Equal(HttpStatusCode.Unauthorized, before.StatusCode);

        var login = await api.LoginAsync("nora", TestConfig.DemoPassword);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

        var state = await api.GetAsync("/api/state");
        Assert.Equal(HttpStatusCode.OK, state.StatusCode);
        using var json = JsonDocument.Parse(await state.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Object, json.RootElement.ValueKind);
    }
}
