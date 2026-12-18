using System.Diagnostics;
using System.Net.Http.Json;
using ProductManagement.Application.Products;

namespace ProductManagement.IntegrationTests.Products;

internal sealed class ApiProcess : IAsyncDisposable
{
    // Exclude appsettings files as well as environment overrides (LocalSql takes precedence).
    private readonly DirectoryInfo _root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Path.GetRandomFileName()));
    private readonly Process _process = new();
    private readonly HttpClient _client = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
    private readonly TaskCompletionSource<Uri> _listening = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _started;

    public int Id => _process.Id;

    public async Task<HttpClient> StartAsync(string connectionString, string marker, CancellationToken cancellationToken)
    {
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        startup.CancelAfter(TimeSpan.FromSeconds(45));

        // Use the referenced API build, not dotnet run, a launch profile or an in-process test host.
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { typeof(Program).Assembly.Location, "--urls", "http://127.0.0.1:0" },
            WorkingDirectory = _root.FullName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment.Clear();
        start.Environment["DOTNET_ENVIRONMENT"] = "Production";
        start.Environment["ConnectionStrings__DefaultConnection"] = connectionString;
        start.Environment["Logging__LogLevel__Default"] = "Warning";
        start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";

        _process.StartInfo = start;
        _process.OutputDataReceived += OnOutput;
        _process.ErrorDataReceived += static (_, _) => { }; // Drain without forwarding potentially sensitive diagnostics.
        _started = _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        ProductDto? probe;
        var stage = "binding the loopback endpoint";
        try
        {
            _client.BaseAddress = await _listening.Task.WaitAsync(startup.Token);
            stage = "checking /health";
            using var health = await _client.GetAsync("/health", startup.Token);
            health.EnsureSuccessStatusCode();

            // Liveness alone cannot prove which database this process will write to.
            stage = "verifying the isolated database";
            probe = await _client.GetFromJsonAsync<ProductDto>("/api/products/100000", startup.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            var reason = _process.HasExited ? $"exit code {_process.ExitCode}" : ex switch
            {
                OperationCanceledException => "startup timeout",
                HttpRequestException { StatusCode: { } status } => $"HTTP {(int)status}",
                _ => ex.GetType().Name
            };
            throw new InvalidOperationException($"API PID {Id} failed while {stage} ({reason}); refusing writes.");
        }

        if (probe?.Name != marker)
        {
            throw new InvalidOperationException($"API PID {Id} failed the database marker check; refusing writes.");
        }
        return _client;
    }

    private void OnOutput(object sender, DataReceivedEventArgs args)
    {
        const string prefix = "Now listening on: http://127.0.0.1:";
        var line = args.Data?.Trim();
        if (line is null)
        {
            _listening.TrySetException(new EndOfStreamException());
        }
        else if (line.StartsWith(prefix, StringComparison.Ordinal) &&
            int.TryParse(line.AsSpan(prefix.Length), out var port) && port is > 0 and <= 65535)
        {
            _listening.TrySetResult(new Uri($"http://127.0.0.1:{port}"));
        }
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        try
        {
            if (_started && !_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await _process.WaitForExitAsync(shutdown.Token);
            }
        }
        finally
        {
            _process.Dispose();
            _root.Delete();
        }
    }
}
