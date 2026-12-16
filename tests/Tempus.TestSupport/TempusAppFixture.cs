using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Tempus.TestSupport;

public sealed class TempusAppFixture : IAsyncLifetime
{
    private readonly ConcurrentQueue<string> _output = new();
    private Process? _app;
    private string? _dataDir;

    public string BaseUrl { get; private set; } = "";

    public string? DataDir { get; private set; }

    public async Task InitializeAsync()
    {
        var external = TestConfig.Optional("TEMPUS_LOCAL_URL");
        if (external != null)
        {
            BaseUrl = external.TrimEnd('/');
            DataDir = TestConfig.Optional("TEMPUS_LOCAL_DATA_DIR");
            await WaitUntilReachableAsync(TimeSpan.FromSeconds(30));
            return;
        }

        var root = FindRepositoryRoot();
        _dataDir = Path.Combine(Path.GetTempPath(), "TempusTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dataDir);
        DataDir = _dataDir;
        File.Copy(Path.Combine(root, "Demodaten", "tempus.sqlite3"), Path.Combine(_dataDir, "tempus.sqlite3"));

        int port = GetFreePort();
        BaseUrl = $"http://127.0.0.1:{port}";

        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in new[] { "run", "--no-launch-profile", "--project", Path.Combine(root, "Tempus.Web"), "--",
                     "--Port", port.ToString(), "--DataDir", _dataDir, "--NoBrowser", "true" })
            psi.ArgumentList.Add(arg);

        _app = Process.Start(psi) ?? throw new InvalidOperationException("Tempus.Web could not be started.");
        _app.OutputDataReceived += (_, e) => { if (e.Data != null) _output.Enqueue(e.Data); };
        _app.ErrorDataReceived += (_, e) => { if (e.Data != null) _output.Enqueue(e.Data); };
        _app.BeginOutputReadLine();
        _app.BeginErrorReadLine();

        await WaitUntilReachableAsync(TimeSpan.FromMinutes(2));
    }

    public Task DisposeAsync()
    {
        if (_app is { HasExited: false })
        {
            _app.Kill(entireProcessTree: true);
            _app.WaitForExit(10_000);
        }
        _app?.Dispose();
        if (_dataDir != null)
        {
            try { Directory.Delete(_dataDir, recursive: true); } catch (IOException) { /* SQLite may still hold the file briefly */ }
        }
        return Task.CompletedTask;
    }

    private async Task WaitUntilReachableAsync(TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (_app is { HasExited: true })
                throw new InvalidOperationException($"Tempus.Web exited early with code {_app.ExitCode}.{Environment.NewLine}{Tail()}");
            try
            {
                var response = await http.GetAsync(BaseUrl);
                if (response.IsSuccessStatusCode) return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(500);
        }
        throw new TimeoutException($"Tempus.Web was not reachable at {BaseUrl} within {timeout}.{Environment.NewLine}{Tail()}");
    }

    private string Tail() => string.Join(Environment.NewLine, _output.TakeLast(20));

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Tempus.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Tempus.sln not found above the test output directory.");
    }
}
