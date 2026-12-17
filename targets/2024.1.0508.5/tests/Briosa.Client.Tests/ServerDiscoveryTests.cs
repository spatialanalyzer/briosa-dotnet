using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Identity = Briosa.Client.Transport.BriosaProtocolIdentity;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed class ServerDiscoveryTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly string _root = Path.Combine(Path.GetTempPath(), "briosa-selection-" + Guid.NewGuid());

    [Fact]
    public void ReadmeSelectionPinsTheIntendedStableServer()
    {
        var readme = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "README.md"));
        var sample = Assert.Single(Regex.Matches(readme,
            """var selection = new BriosaServerSelection\s*\{\s*Version\s*=\s*"([^"]+)"([^}]*)\};"""));
        var selection = new BriosaServerSelection { Version = sample.Groups[1].Value };
        selection.Validate();

        var target = Identity.SpatialAnalyzerTarget;
        var previous = new BriosaInstallation($"briosa-0.13.1-sa-{target}-win-x64", "Briosa.Server.exe",
            "0.13.1", "26f80ca4dee0f377ad52ff68c27f2a089bf878c2", target, "win-x64", 3, 3, "hash", "user");
        var current = new BriosaInstallation($"briosa-0.14.0-sa-{target}-win-x64", "Briosa.Server.exe",
            "0.14.0", Identity.SourceRevision, target, "win-x64", 4, 1, "hash", "user");
        var (selected, code) = ServerSelectionPolicy.Select([previous, current], selection);
        Assert.Null(code);
        Assert.Same(current, selected);
        Assert.Equal("server-installation-incompatible", ServerSelectionPolicy.Select([previous], selection).Code);
        var previousPin = new BriosaServerSelection { Version = previous.Version };
        Assert.Equal("server-installation-incompatible", ServerSelectionPolicy.Select([previous, current], previousPin).Code);
        Assert.Empty(sample.Groups[2].Value.Trim());
    }

    [Fact]
    public void SharedSelectionVectorsHaveIdenticalOutcomes()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "selection-cases.json")));
        foreach (var scenario in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            var options = scenario.GetProperty("options").Deserialize<BriosaServerSelection>(
                JsonOptions)!;
            options.Validate();
            var candidates = scenario.GetProperty("candidates").EnumerateArray().Select(c => new BriosaInstallation(
                Text(c, "id")!, Text(c, "path")!, Text(c, "version")!, Text(c, "sourceRevision")!,
                Text(c, "target")!, Text(c, "rid")!, c.GetProperty("major").GetUInt32(),
                c.GetProperty("revision").GetUInt32(), Text(c, "manifestSha256")!, Text(c, "scope")!)).ToArray();
            var (selected, code) = ServerSelectionPolicy.Select(candidates, options,
                Text(scenario, "target")!, scenario.GetProperty("requiredMajor").GetUInt32(),
                scenario.GetProperty("minimumRevision").GetUInt32());
            Assert.Equal(Text(scenario, "selectedId"), selected?.InstallationId);
            Assert.Equal(Text(scenario, "error"), code);
        }
    }

    [Fact]
    public void ManagedInstallationRequiresCommittedIdentityAndManifestDigest()
    {
        var path = Install();
        var selected = InstalledServerDiscovery.ReadExecutable(path, "user");
        Assert.Equal("0.7.0", selected.Version);
        Assert.Equal(Identity.SpatialAnalyzerTarget, selected.SpatialAnalyzerTarget);
        var manifestPath = Path.Combine(Path.GetDirectoryName(path)!, "manifest.json");
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        manifest["sourceRevision"] = new string('c', 40);
        File.WriteAllText(manifestPath, manifest.ToJsonString());
        Assert.Throws<IOException>(() => InstalledServerDiscovery.ReadExecutable(path, "user"));
    }

    [Fact]
    public void StagedOrMissingFilesCannotBecomeInstallations()
    {
        var path = Install();
        File.Delete(Path.Combine(Path.GetDirectoryName(path)!, "Briosa.Worker.exe"));
        Assert.Throws<FileNotFoundException>(() => InstalledServerDiscovery.ReadExecutable(path, "user"));
    }

    [Fact]
    public void ExplicitMissingPathNeverFallsBackToInstalledProducts()
    {
        var report = BriosaInstallations.Discover(new BriosaServerSelection
        {
            ExecutablePath = Path.Combine(_root, "missing", "Briosa.Server.exe")
        });
        Assert.Null(report.Selected);
        Assert.Equal(OperatingSystem.IsWindows() ? "server-installation-invalid" : "server-platform-unsupported", report.DiagnosticCode);
    }

    [Fact]
    public void BuildIdentityIsIndependentOfCompatibleContractButStillMatchesSelectedInstallation()
    {
        var (server, capabilities) = Snapshot();
        BriosaProtocolCompatibility.Validate(server, capabilities);
        var installation = new BriosaInstallation("id", "path", server.Version.BriosaVersion,
            server.Version.SourceRevision, Identity.SpatialAnalyzerTarget, "win-x64", 4, 1, "hash", "user");
        BriosaProtocolCompatibility.ValidateInstallation(server, installation);
        server.Version.SourceRevision = new string('b', 40);
        BriosaProtocolCompatibility.Validate(server, capabilities);
        Assert.Throws<BriosaCompatibilityException>(() => BriosaProtocolCompatibility.ValidateInstallation(server, installation));
        server.Compatibility.Major = 2;
        Assert.Throws<BriosaCompatibilityException>(() => BriosaProtocolCompatibility.Validate(server, capabilities));
    }

    [Fact]
    public void MissingContractIsRejectedIncludingTheLegacyBuild()
    {
        var (server, capabilities) = Snapshot();
        server.Compatibility = null;
        Assert.Throws<BriosaCompatibilityException>(() => BriosaProtocolCompatibility.Validate(server, capabilities));
        server.Version.BriosaVersion = ServerSelectionPolicy.LegacyVersion;
        server.Version.SourceRevision = ServerSelectionPolicy.LegacyRevision;
        Assert.Throws<BriosaCompatibilityException>(() => BriosaProtocolCompatibility.Validate(server, capabilities));
        server.Version.SourceRevision = new string('a', 40);
        Assert.Throws<BriosaCompatibilityException>(() => BriosaProtocolCompatibility.Validate(server, capabilities));
    }

    private static (Transport.GetServerInfoResponse, Transport.ListCapabilitiesResponse) Snapshot() =>
        (new Transport.GetServerInfoResponse
        {
            Version = new Transport.VersionCoordinates
            {
                BriosaVersion = "0.14.0",
                SourceRevision = new string('a', 40),
                ProtocolPackage = "briosa",
                SpatialAnalyzerTarget = Identity.SpatialAnalyzerTarget
            },
            Compatibility = new Transport.CompatibilityContract { Major = 4, Revision = 1 },
            TargetIsolationMode = Transport.TargetIsolationMode.SingleTenant
        }, new Transport.ListCapabilitiesResponse { ProtocolPackage = "briosa", SpatialAnalyzerTarget = Identity.SpatialAnalyzerTarget });

    [Fact]
    public void ExplicitPathPinsArePortableEvenInsideAStore()
    {
        if (!OperatingSystem.IsWindows()) return;
        var path = InstallCurrent("machine", "0.14.2");
        var pin = new BriosaServerSelection { ExecutablePath = path, AllowedScopes = ["machine"] };
        var failure = Assert.Throws<BriosaStartupException>(() => BriosaInstallations.Resolve(pin));
        Assert.Equal("server-installation-incompatible", failure.DiagnosticCode);
        Assert.Contains("portable", failure.Message, StringComparison.Ordinal);
        Assert.Contains("AllowedScopes", failure.Message, StringComparison.Ordinal);
        Assert.Contains("InstallationId", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(_root, failure.Message, StringComparison.OrdinalIgnoreCase);
        var portable = pin with { AllowedScopes = ["portable"] };
        Assert.Equal("portable", BriosaInstallations.Resolve(portable).Scope);
        var incompatible = Assert.Throws<BriosaStartupException>(() =>
            BriosaInstallations.Resolve(portable with { Version = "0.14.1" }));
        Assert.DoesNotContain("AllowedScopes", incompatible.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ElevatedDiscoveryExplainsEveryExcludedServerAndStillSelectsProtectedOnes()
    {
        Assert.Equal("server-distribution-not-found", Discover(true, _ => false).DiagnosticCode);
        InstallCurrent("user", "0.14.0");
        var first = InstallCurrent("machine", "0.14.1");
        var second = InstallCurrent("machine", "0.14.2");
        var unprotected = Discover(true, _ => false);
        Assert.Null(unprotected.Selected);
        Assert.Equal("server-installation-unprotected", unprotected.DiagnosticCode);
        Assert.Equal([first, second], unprotected.Diagnostics.Select(d => d.Path).Order(StringComparer.Ordinal));
        Assert.All(unprotected.Diagnostics, d => Assert.Equal("server-installation-unprotected", d.Code));

        var mixed = Discover(true, path => path == first);
        Assert.Null(mixed.DiagnosticCode);
        Assert.Equal(first, mixed.Selected?.ExecutablePath);
        Assert.Equal(new BriosaDiscoveryDiagnostic(second, "server-installation-unprotected"),
            Assert.Single(mixed.Diagnostics));
        var ordinary = Discover(false, _ => throw new InvalidOperationException("Unexpected protection check."));
        Assert.Empty(ordinary.Diagnostics);
        Assert.Equal(second, ordinary.Selected?.ExecutablePath);
        Assert.Equal(3, ordinary.Installations.Count);
    }

    [Fact]
    public void InstallerReceiptsDoNotMaskExcludedOrDamagedServers()
    {
        var installer = Path.Combine(_root, "machine", "Briosa", "Packages", "products", "installer");
        var payload = Directory.CreateDirectory(Path.Combine(installer, "payload"));
        File.WriteAllText(Path.Combine(payload.FullName, "Briosa.Installer.exe"), "inert");
        File.WriteAllText(Path.Combine(installer, "receipt.json"), JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            package = new { id = "installer", component = "installer", version = "0.4.1", runtimeIdentifier = "win-x64" },
            files = new Dictionary<string, string> { ["Briosa.Installer.exe"] = new string('b', 64) },
        }));
        Assert.Equal("server-distribution-not-found", Discover(true, _ => false).DiagnosticCode);
        var path = InstallCurrent("machine", "0.14.1");
        Assert.Equal("server-installation-unprotected", Discover(true, _ => false).DiagnosticCode);
        File.Delete(path);
        var damaged = Discover(true, _ => false);
        Assert.Equal("server-installation-invalid", damaged.DiagnosticCode);
        Assert.Equal(new BriosaDiscoveryDiagnostic(path, "server-installation-invalid"), Assert.Single(damaged.Diagnostics));
        InstallCurrent("machine", "0.14.2");
        var mixed = Discover(true, _ => false);
        Assert.Equal("server-installation-invalid", mixed.DiagnosticCode);
        Assert.Contains(mixed.Diagnostics, d => d.Code == "server-installation-unprotected");
    }

    private BriosaDiscoveryReport Discover(bool elevated, Func<string, bool> protection) =>
        InstalledServerDiscovery.DiscoverStores(new BriosaServerSelection { AllowedScopes = ["user", "machine"] },
            elevated, Path.Combine(_root, "user"), Path.Combine(_root, "machine"), [], [], protection);

    private string InstallCurrent(string scope, string version) =>
        Install(Path.Combine(_root, scope, "Briosa", "Packages"), version, 4, 1);

    private string Install() => Install(_root, "0.7.0", 1, 0);

    private static string Install(string store, string version, uint major, uint revision)
    {
        var id = "briosa-" + version + "-sa-" + Identity.SpatialAnalyzerTarget + "-win-x64";
        var product = Path.Combine(store, "products", id);
        var payload = Path.Combine(product, "payload");
        Directory.CreateDirectory(payload);
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 3,
            artifactName = id,
            briosaVersion = version,
            sourceRevision = new string('a', 40),
            spatialAnalyzerTarget = Identity.SpatialAnalyzerTarget,
            runtimeIdentifier = "win-x64",
            protocolPackage = "briosa",
            spatialAnalyzerBundled = false,
            compatibility = new { major, revision }
        });
        File.WriteAllBytes(Path.Combine(payload, "manifest.json"), manifest);
        File.WriteAllText(Path.Combine(payload, "Briosa.Server.exe"), "inert");
        File.WriteAllText(Path.Combine(payload, "Briosa.Worker.exe"), "inert");
        File.WriteAllText(Path.Combine(product, "receipt.json"), JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            package = new { id, component = "server", version, spatialAnalyzerTarget = Identity.SpatialAnalyzerTarget, runtimeIdentifier = "win-x64" },
            files = new Dictionary<string, string>
            {
                ["manifest.json"] = Convert.ToHexStringLower(SHA256.HashData(manifest)),
                ["Briosa.Server.exe"] = new string('a', 64),
                ["Briosa.Worker.exe"] = new string('a', 64)
            }
        }));
        return Path.Combine(payload, "Briosa.Server.exe");
    }

    private static string? Text(JsonElement value, string name) =>
        value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
