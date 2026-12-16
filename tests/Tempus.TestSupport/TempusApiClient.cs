using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace Tempus.TestSupport;

public sealed class TempusApiClient : IDisposable
{
    private readonly HttpClient _http;

    public TempusApiClient(string baseUrl, string? entranceUser = null, string? entrancePassword = null)
    {
        _http = new HttpClient(new HttpClientHandler { UseCookies = true, CookieContainer = new() })
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30),
        };
        _http.DefaultRequestHeaders.Add("X-Tempus", "1");
        if (entranceUser != null)
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{entranceUser}:{entrancePassword}"));
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
        }
    }

    public Task<HttpResponseMessage> LoginAsync(string login, string password) =>
        _http.PostAsJsonAsync("api/login", new { login, password });

    public Task<HttpResponseMessage> GetAsync(string path) => _http.GetAsync(path.TrimStart('/'));

    public Task<HttpResponseMessage> GetWithCookieAsync(string path, string cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path.TrimStart('/'));
        request.Headers.Add("Cookie", cookie);
        return _http.SendAsync(request);
    }

    public Task<HttpResponseMessage> PostAsync(string path, object body) =>
        _http.PostAsJsonAsync(path.TrimStart('/'), body);

    public Task<HttpResponseMessage> PutAsync(string path, object body) =>
        _http.PutAsJsonAsync(path.TrimStart('/'), body);

    public Task<HttpResponseMessage> DeleteAsync(string path) => _http.DeleteAsync(path.TrimStart('/'));

    public Task<HttpResponseMessage> LogoutAsync() => _http.PostAsync("api/logout", null);

    public void Dispose() => _http.Dispose();
}
