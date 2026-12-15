using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Briosa.Client.Tests;

#pragma warning disable CA1515 // xUnit requires a public collection definition.
[CollectionDefinition(nameof(ServerProcessSettings), DisableParallelization = true)]
public sealed class ServerProcessSettings;
#pragma warning restore CA1515

[Collection(nameof(ServerProcessSettings))]
public sealed class StartupDiagnosticsTests
{
    private const string TestServer = "BRIOSA_TEST_SERVER_EXE";
    private static BriosaStartOptions ControlOnly => new()
    {
        StartSpatialAnalyzerSdk = false,
        LaunchSpatialAnalyzer = false,
        ConnectToSpatialAnalyzer = false,
        StartupTimeout = TimeSpan.FromSeconds(10)
    };

    [Fact]
    public void SingleSizeOverridesLeaveTheOtherSettingToTheServer()
    {
        Assert.Equal("--Briosa:Logging:File:MaxFileSizeMiB=500", Assert.Single(
            new BriosaLoggingOptions { MaxFileSizeMiB = 500 }.ToArguments()));
        Assert.Equal("--Briosa:Logging:File:MaxTotalSizeMiB=19", Assert.Single(
            new BriosaLoggingOptions { MaxTotalSizeMiB = 19 }.ToArguments()));
        Assert.Throws<ArgumentException>(() =>
            new BriosaLoggingOptions { MaxFileSizeMiB = 500, MaxTotalSizeMiB = 200 }.ToArguments());
    }

    [Theory]
    [InlineData(2, "server-configuration-invalid")]
    [InlineData(3, "server-endpoint-bind-failed")]
    [InlineData(0, "server-process-exited")]
    [InlineData(17, "server-process-exited")]
    [InlineData(null, "startup-timeout")]
    public async Task PendingDiscoveryDistinguishesOwnedExitFromExpiredBudget(int? code, string diagnostic)
    {
        if (!OperatingSystem.IsWindows()) return;
        // A competing listener can occupy the selected port and never answer
        // discovery. Have an inert process exit only after that call is live.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = "/d /q",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        })!;
        var launcher = new ControlledLauncher(process, new Uri($"http://127.0.0.1:{port}"));
        var client = new BriosaClient(new(), launcher, new GrpcClientTransportFactory());
        await using var lifetime = client.ConfigureAwait(true);
        var start = client.StartAsync(code is null
            ? ControlOnly with { StartupTimeout = TimeSpan.FromSeconds(3) }
            : ControlOnly);
        using var connection = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(8));
        if (code is int exit)
        {
            await process.StandardInput.WriteLineAsync("exit " + exit.ToString(CultureInfo.InvariantCulture));
            await process.StandardInput.FlushAsync();
        }

        var failure = await Assert.ThrowsAsync<BriosaStartupException>(() => start);

        Assert.Equal(diagnostic, failure.DiagnosticCode);
        Assert.Equal($"Briosa startup failed ({diagnostic}).", failure.Message);
        if (code is not null) Assert.Null(failure.InnerException);
    }

    [PackagedServerTheory]
    [InlineData("200", false)]
    [InlineData("1000", true)]
    public async Task SingleFileOverrideIsCheckedAgainstTheInheritedServerTotal(string total, bool accepted)
    {
        var root = Directory.CreateTempSubdirectory("briosa-logging-");
        var settings = new Dictionary<string, string>
        {
            ["Briosa__Desktop__Mode"] = "Disabled",
            ["Briosa__Telemetry__Enabled"] = "false",
            ["Briosa__Logging__File__MaxTotalSizeMiB"] = total
        };
        var saved = settings.Keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var (key, value) in settings) Environment.SetEnvironmentVariable(key, value);
            var options = ControlOnly with
            {
                ServerSelection = new()
                {
                    ExecutablePath = Environment.GetEnvironmentVariable(TestServer),
                    AllowPrerelease = true,
                    SpatialAnalyzerExecutablePath = Path.Combine(root.FullName, "Spatial Analyzer64.exe")
                },
                Logging = new()
                {
                    MaxFileSizeMiB = 500,
                    ConsoleEnabled = false,
                    FileEnabled = false,
                    FileDirectory = root.FullName
                },
                StartupTimeout = TimeSpan.FromSeconds(30)
            };
            var client = new BriosaClient();
            await using var lifetime = client.ConfigureAwait(true);
            if (accepted)
            {
                await client.StartAsync(options).ConfigureAwait(true);
                Assert.False((await client.GetServerSnapshotAsync().ConfigureAwait(true)).ReadyForMp);
            }
            else
            {
                var failure = await Assert.ThrowsAsync<BriosaStartupException>(() => client.StartAsync(options))
                    .ConfigureAwait(true);
                Assert.Equal("server-configuration-invalid", failure.DiagnosticCode);
            }
        }
        finally
        {
            foreach (var (key, value) in saved) Environment.SetEnvironmentVariable(key, value);
            root.Delete(recursive: true);
        }
    }

    private sealed class PackagedServerTheoryAttribute : TheoryAttribute
    {
        public PackagedServerTheoryAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TestServer)))
                Skip = "Set BRIOSA_TEST_SERVER_EXE to a matching packaged server for control-plane startup tests.";
        }
    }

    private sealed class ControlledLauncher(Process process, Uri address) : IBriosaServerLauncher
    {
        public Task<IOwnedBriosaServer> LaunchAsync(BriosaLoggingOptions? logging, CancellationToken cancellationToken) =>
            Task.FromResult<IOwnedBriosaServer>(new OwnedBriosaServer(process, address));
    }
}
