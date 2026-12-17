using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

/// <summary>
/// Lifecycle bounds, the configured interaction mode and compatibility checks
/// for the server generation selected by this client.
/// </summary>
public sealed class ServerInfoAdditionsTests
{
    [Fact]
    public void PublishedLifecycleBoundsAreOptionalDurations()
    {
        var server = ServerInfo(revision: 1);
        server.LifecycleBounds = new Transport.LifecycleBounds
        {
            StartSdkMilliseconds = 45_000,
            LaunchSpatialAnalyzerMilliseconds = 30_000,
            ConnectSpatialAnalyzerMilliseconds = 60_000,
            RecoverSdkMilliseconds = 55_000,
            StopSdkMilliseconds = 15_000,
            CloseOwnedSpatialAnalyzerMilliseconds = 30_001,
            StartupWithLaunchMilliseconds = 100_000,
            StartupWithoutLaunchMilliseconds = 70_000,
            HostGracefulShutdown = new Transport.GracefulShutdownBound { FiniteMilliseconds = 105_000 },
        };
        server.ConfiguredSpatialAnalyzerInteractionMode = Transport.ConfiguredSpatialAnalyzerInteractionMode.Silent;

        var snapshot = ProtocolMapping.MapSnapshot(server, Capabilities());

        var bounds = Assert.IsType<LifecycleBounds>(snapshot.LifecycleBounds);
        Assert.Equal(TimeSpan.FromSeconds(45), bounds.StartSdk);
        Assert.Equal(TimeSpan.FromSeconds(30), bounds.LaunchSpatialAnalyzer);
        Assert.Equal(TimeSpan.FromSeconds(60), bounds.ConnectToSpatialAnalyzer);
        Assert.Equal(TimeSpan.FromSeconds(55), bounds.RecoverSdk);
        Assert.Equal(TimeSpan.FromSeconds(15), bounds.StopSdk);
        Assert.Equal(TimeSpan.FromMilliseconds(30_001), bounds.CloseOwnedSpatialAnalyzer);
        Assert.Equal(TimeSpan.FromSeconds(100), bounds.StartupWithLaunch);
        Assert.Equal(TimeSpan.FromSeconds(70), bounds.StartupWithoutLaunch);
        Assert.Equal(GracefulShutdownBoundKind.Finite, bounds.HostGracefulShutdown.Kind);
        Assert.Equal(TimeSpan.FromSeconds(105), bounds.HostGracefulShutdown.Limit);
        Assert.Equal(ConfiguredSpatialAnalyzerInteractionMode.Silent, snapshot.ConfiguredInteractionMode);
    }

    // Simulate missing bounds and an UNSPECIFIED mode.
    [Fact]
    public void WithoutPublishedBoundsTheSnapshotSaysSo()
    {
        var snapshot = ProtocolMapping.MapSnapshot(ServerInfo(revision: 1), Capabilities());

        Assert.Null(snapshot.LifecycleBounds);
        Assert.Equal(ConfiguredSpatialAnalyzerInteractionMode.Unknown, snapshot.ConfiguredInteractionMode);
    }

    // An absent or zero allowance is unavailable, never unbounded, and leaves
    // every other allowance usable.
    [Fact]
    public void AnAbsentOrZeroAllowanceIsUnavailableOnItsOwn()
    {
        var server = ServerInfo(revision: 1);
        server.LifecycleBounds = new Transport.LifecycleBounds
        {
            StartSdkMilliseconds = 0,
            StartupWithLaunchMilliseconds = 100_000,
        };

        var bounds = ProtocolMapping.MapSnapshot(server, Capabilities()).LifecycleBounds!;

        Assert.Null(bounds.StartSdk);
        Assert.Null(bounds.LaunchSpatialAnalyzer);
        Assert.Null(bounds.ConnectToSpatialAnalyzer);
        Assert.Null(bounds.RecoverSdk);
        Assert.Null(bounds.StopSdk);
        Assert.Null(bounds.CloseOwnedSpatialAnalyzer);
        Assert.Null(bounds.StartupWithoutLaunch);
        Assert.Equal(TimeSpan.FromSeconds(100), bounds.StartupWithLaunch);
        Assert.Equal(GracefulShutdownBoundKind.Unavailable, bounds.HostGracefulShutdown.Kind);
        Assert.Null(bounds.HostGracefulShutdown.Limit);
    }

    [Fact]
    public void TheLargestAllowanceTheProtocolCarriesIsPreserved()
    {
        var server = ServerInfo(revision: 1);
        server.LifecycleBounds = new Transport.LifecycleBounds { StartupWithLaunchMilliseconds = uint.MaxValue };

        var bounds = ProtocolMapping.MapSnapshot(server, Capabilities()).LifecycleBounds!;

        Assert.Equal(TimeSpan.FromMilliseconds(uint.MaxValue), bounds.StartupWithLaunch);
    }

    // Read from the limit case: absent, unset, zero, or too large to represent
    // is unavailable; only the explicit case is unbounded.
    [Theory]
    [InlineData("absent", GracefulShutdownBoundKind.Unavailable, null)]
    [InlineData("unset", GracefulShutdownBoundKind.Unavailable, null)]
    [InlineData("zero", GracefulShutdownBoundKind.Unavailable, null)]
    [InlineData("finite", GracefulShutdownBoundKind.Finite, 4_294_967_294L)]
    [InlineData("huge", GracefulShutdownBoundKind.Unavailable, null)]
    [InlineData("unbounded", GracefulShutdownBoundKind.Unbounded, null)]
    public void TheHostShutdownBoundIsReadFromItsLimitCase(
        string shape,
        GracefulShutdownBoundKind expectedKind,
        long? expectedMilliseconds)
    {
        var server = ServerInfo(revision: 1);
        server.LifecycleBounds = new Transport.LifecycleBounds { StartupWithLaunchMilliseconds = 100_000 };
        server.LifecycleBounds.HostGracefulShutdown = shape switch
        {
            "absent" => null,
            "unset" => new Transport.GracefulShutdownBound(),
            "zero" => new Transport.GracefulShutdownBound { FiniteMilliseconds = 0 },
            "finite" => new Transport.GracefulShutdownBound { FiniteMilliseconds = 4_294_967_294 },
            "huge" => new Transport.GracefulShutdownBound { FiniteMilliseconds = ulong.MaxValue },
            _ => new Transport.GracefulShutdownBound { Unbounded = new Transport.UnboundedShutdownWait() },
        };

        var bounds = ProtocolMapping.MapSnapshot(server, Capabilities()).LifecycleBounds!;

        Assert.Equal(expectedKind, bounds.HostGracefulShutdown.Kind);
        Assert.Equal(
            expectedMilliseconds is { } milliseconds ? TimeSpan.FromMilliseconds(milliseconds) : null,
            bounds.HostGracefulShutdown.Limit);
        // Fall back per purpose: the startup allowance stays usable.
        Assert.Equal(TimeSpan.FromSeconds(100), bounds.StartupWithLaunch);
    }

    // Configuration only, mapped by name. UNSPECIFIED and unknown numbers are Unknown.
    [Theory]
    [InlineData(Transport.ConfiguredSpatialAnalyzerInteractionMode.Unspecified, ConfiguredSpatialAnalyzerInteractionMode.Unknown)]
    [InlineData(Transport.ConfiguredSpatialAnalyzerInteractionMode.Unchanged, ConfiguredSpatialAnalyzerInteractionMode.Unchanged)]
    [InlineData(Transport.ConfiguredSpatialAnalyzerInteractionMode.Silent, ConfiguredSpatialAnalyzerInteractionMode.Silent)]
    [InlineData(Transport.ConfiguredSpatialAnalyzerInteractionMode.Automatic, ConfiguredSpatialAnalyzerInteractionMode.Automatic)]
    [InlineData(Transport.ConfiguredSpatialAnalyzerInteractionMode.Manual, ConfiguredSpatialAnalyzerInteractionMode.Manual)]
    [InlineData((Transport.ConfiguredSpatialAnalyzerInteractionMode)42, ConfiguredSpatialAnalyzerInteractionMode.Unknown)]
    [InlineData((Transport.ConfiguredSpatialAnalyzerInteractionMode)(-1), ConfiguredSpatialAnalyzerInteractionMode.Unknown)]
    public void TheConfiguredInteractionModeHasAnUnknownMember(
        Transport.ConfiguredSpatialAnalyzerInteractionMode wire,
        ConfiguredSpatialAnalyzerInteractionMode expected)
    {
        var server = ServerInfo(revision: 1);
        server.ConfiguredSpatialAnalyzerInteractionMode = wire;

        var snapshot = ProtocolMapping.MapSnapshot(server, Capabilities());

        Assert.Equal(expected, snapshot.ConfiguredInteractionMode);
        // An unknown mode never makes the bounds unavailable.
        Assert.Null(snapshot.LifecycleBounds);
    }

    [Fact]
    public void ClientRequiresTheRevisionWithTcpFixtureItems()
    {
        Assert.Equal(4U, Transport.BriosaProtocolIdentity.CompatibilityMajor);
        Assert.Equal(1U, Transport.BriosaProtocolIdentity.CompatibilityRevision);
        Assert.Equal(1U, ServerSelectionPolicy.MinimumCompatibilityRevision);
    }

    [Theory]
    [InlineData(1U)]
    [InlineData(2U)]
    public void LiveDiscoveryAcceptsRevisionOneAndLaterOfMajorFour(uint revision)
    {
        var snapshot = ProtocolMapping.MapSnapshot(ServerInfo(revision), Capabilities());

        Assert.Equal("0.14.1", snapshot.BriosaVersion);
    }

    [Fact]
    public void SelectionAcceptsInstallationsDeclaringRevisionOneOrLater()
    {
        var released = Installation("released", "0.14.0", revision: 1);
        var patch = Installation("patch", "0.14.1", revision: 2);

        Assert.Equal("released", ServerSelectionPolicy.Select([released], new BriosaServerSelection()).Selected?.InstallationId);
        Assert.Equal("patch", ServerSelectionPolicy.Select([patch], new BriosaServerSelection()).Selected?.InstallationId);
        Assert.Equal("patch", ServerSelectionPolicy.Select([released, patch], new BriosaServerSelection()).Selected?.InstallationId);
        Assert.Equal(
            "released",
            ServerSelectionPolicy.Select(
                [released, patch],
                new BriosaServerSelection { MaximumVersionExclusive = "0.14.1" }).Selected?.InstallationId);
        Assert.True(ServerSelectionPolicy.Compatible(4, 1, "0.14.0", new string('a', 40)));
        Assert.True(ServerSelectionPolicy.Compatible(4, 2, "0.14.1", new string('a', 40)));
    }

    // A 4.0 server ignores the TCP fixture item fields, so neither check admits it.
    [Fact]
    public void RevisionZeroIsIncompatibleDuringSelectionAndLiveDiscovery()
    {
        var old = Installation("preview", "0.14.0-dev.2", revision: 0);
        var newer = Installation("later", "0.14.9", revision: 0);
        var current = Installation("current", "0.14.0", revision: 1);

        Assert.False(ServerSelectionPolicy.Compatible(4, 0, old.Version, old.SourceRevision));
        Assert.Same(current, ServerSelectionPolicy.Select([old, newer, current], new BriosaServerSelection()).Selected);
        foreach (var pin in new[]
        {
            new BriosaServerSelection { Version = old.Version, AllowPrerelease = true },
            new BriosaServerSelection { Version = newer.Version },
            new BriosaServerSelection { InstallationId = newer.InstallationId },
        })
        {
            var (selected, code) = ServerSelectionPolicy.Select([old, newer, current], pin);
            Assert.Null(selected);
            Assert.Equal("server-installation-incompatible", code);
        }

        var failure = Assert.Throws<BriosaCompatibilityException>(
            () => BriosaProtocolCompatibility.Validate(ServerInfo(revision: 0), Capabilities()));
        Assert.Equal("server-contract-incompatible", failure.DiagnosticCode);
    }

    [Theory]
    [InlineData("0.10.0", 0U)]
    [InlineData("0.10.1", 1U)]
    [InlineData("0.13.1", 3U)]
    public void OlderMajorIsIncompatibleDuringSelectionAndLiveDiscovery(string version, uint revision)
    {
        var old = Installation("previous", version, revision) with { ContractMajor = 3 };
        var current = Installation("current", "0.14.0", 1);

        Assert.False(ServerSelectionPolicy.Compatible(3, revision, version, old.SourceRevision));
        Assert.Same(current, ServerSelectionPolicy.Select([old, current], new BriosaServerSelection()).Selected);
        var (selected, code) = ServerSelectionPolicy.Select([old, current], new BriosaServerSelection { Version = version });
        Assert.Null(selected);
        Assert.Equal("server-installation-incompatible", code);

        var server = ServerInfo(revision);
        server.Compatibility.Major = 3;
        server.Version.BriosaVersion = version;
        var failure = Assert.Throws<BriosaCompatibilityException>(
            () => BriosaProtocolCompatibility.Validate(server, Capabilities()));
        Assert.Equal("server-contract-incompatible", failure.DiagnosticCode);
    }

    // Live coordinates must still match the selected installation's manifest.
    [Theory]
    [InlineData(0U, 0U, true)]
    [InlineData(1U, 1U, true)]
    [InlineData(1U, 0U, false)]
    [InlineData(0U, 1U, false)]
    public void LiveCoordinatesMustMatchTheSelectedInstallation(uint live, uint manifest, bool matches)
    {
        var server = ServerInfo(live);
        var installation = Installation("selected", "0.14.1", manifest);

        if (matches)
        {
            BriosaProtocolCompatibility.ValidateInstallation(server, installation);
        }
        else
        {
            var failure = Assert.Throws<BriosaCompatibilityException>(
                () => BriosaProtocolCompatibility.ValidateInstallation(server, installation));
            Assert.Equal("server-installation-contract-mismatch", failure.DiagnosticCode);
        }
    }

    private static BriosaInstallation Installation(string id, string version, uint revision) =>
        new(id, $@"C:\Briosa\{id}\Briosa.Server.exe", version, new string('a', 40),
            Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget, "win-x64", 4, revision,
            new string(id[0], 64), "user");

    private static Transport.GetServerInfoResponse ServerInfo(uint revision) => new()
    {
        Version = new Transport.VersionCoordinates
        {
            BriosaVersion = "0.14.1",
            SourceRevision = new string('a', 40),
            ProtocolPackage = Transport.BriosaProtocolIdentity.ProtocolPackage,
            SpatialAnalyzerTarget = Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget,
        },
        Compatibility = new Transport.CompatibilityContract { Major = 4, Revision = revision },
        TargetIsolationMode = Transport.TargetIsolationMode.SingleTenant,
    };

    private static Transport.ListCapabilitiesResponse Capabilities() => new()
    {
        ProtocolPackage = Transport.BriosaProtocolIdentity.ProtocolPackage,
        SpatialAnalyzerTarget = Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget,
        AdmissionProfile = "standard",
        PolicyFingerprint = "sha256:" + new string('b', 64),
    };
}
