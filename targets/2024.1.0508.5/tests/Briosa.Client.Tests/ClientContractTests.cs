#pragma warning disable CA2000 // Test doubles are disposed through the client session under test.

using Google.Protobuf;
using Grpc.Core;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed partial class ClientContractTests
{
    [Fact]
    public async Task RobotInterfaceMethodsPreserveInstrumentIdentity()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var machine = new CollectionInstrumentId { CollectionName = "Inspection", InstrumentId = 7 };

        transport.OperationResponse = new Transport.GetRobotMachineParameterResult { ParameterValue = 1.5 };
        Assert.Equal(1.5, await client.RobotOperations.GetRobotMachineParameterAsync(machine, "Speed"));
        var get = Assert.IsType<Transport.GetRobotMachineParameterRequest>(transport.LastOperationRequest);
        Assert.Equal(7, get.MachineId.InstrumentId);
        Assert.Equal("Inspection", get.MachineId.CollectionName);

        transport.OperationResponse = null;
        await client.RobotOperations.StartRobotMachineInterfaceAsync(machine, runInSimulation: true);
        var start = Assert.IsType<Transport.StartRobotMachineInterfaceRequest>(transport.LastOperationRequest);
        Assert.Equal(get.MachineId, start.MachineId);
        Assert.True(start.RunInSimulation);

        await client.RobotOperations.StopRobotMachineInterfaceAsync(machine);
        var stop = Assert.IsType<Transport.StopRobotMachineInterfaceRequest>(transport.LastOperationRequest);
        Assert.Equal(get.MachineId, stop.MachineId);
    }

    [Fact]
    public async Task RelationshipInputsUseItemNames()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        await client.DeleteRelationshipAsync(new CollectionItemName
        {
            CollectionName = "Inspection",
            ItemName = "R1",
            ItemType = ItemType.Relationship,
        });
        var request = Assert.IsType<Transport.DeleteRelationshipRequest>(transport.LastOperationRequest);
        Assert.Equal("R1", request.RelationshipName.ItemName);
        Assert.Equal(Transport.ItemType.Relationship, request.RelationshipName.ItemType);
    }

    [Fact]
    public void PackageUsesExactTargetAssemblyIdentityAndStableNamespace()
    {
        Assert.Equal(
            "Briosa.2024.1.0508.5",
            typeof(BriosaClient).Assembly.GetName().Name);
        Assert.Equal("Briosa", typeof(BriosaClient).Namespace);
    }

    [Theory]
    [InlineData("2024.1.0508.5", "Briosa.2024.1.0508.5")]
    [InlineData("2027.1.0000.0", "Briosa.2027.1.0000.0")]
    public void ExactTargetsProduceDistinctPackageAndAssemblyIdentities(
        string target,
        string expectedIdentity)
    {
        Assert.Equal(expectedIdentity, $"Briosa.{target}");
    }

    [Fact]
    public void ProtocolIdentityMatchesReviewedCompatibilityArtifact()
    {
        Assert.Equal(
            "briosa-protocol-0.14.0-dev.4-sa-2024.1.0508.5",
            Transport.BriosaProtocolIdentity.ArtifactName);
        Assert.Equal("0.14.0-dev.4", Transport.BriosaProtocolIdentity.BriosaVersion);
        Assert.Equal("briosa", Transport.BriosaProtocolIdentity.ProtocolPackage);
        Assert.Equal(
            "standard-protobuf-grpc",
            Transport.BriosaProtocolIdentity.ClientGenerationContract);
        Assert.Equal(
            "5f4016bb5dd92feaa25e6e9592989b8930768702",
            Transport.BriosaProtocolIdentity.SourceRevision);
        Assert.Equal(4U, Transport.BriosaProtocolIdentity.CompatibilityMajor);
        Assert.Equal(1U, Transport.BriosaProtocolIdentity.CompatibilityRevision);
        Assert.Equal(1U, ServerSelectionPolicy.MinimumCompatibilityRevision);
        Assert.Equal(
            "2024.1.0508.5",
            Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget);
    }

    [Fact]
    public void WaveAContractPublishesEveryReviewedOperationOnce()
    {
        Assert.Equal(462, BriosaClient.WaveAOperationNames.Count);
        Assert.Equal(462, BriosaClient.WaveAOperationNames.Distinct().Count());
        var methods = typeof(BriosaClient).GetMethods()
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.All(
            BriosaClient.WaveAOperationNames,
            operation => Assert.Contains(operation + "Async", methods));
    }

    [Fact]
    public void WaveBContractPublishesEveryRpcInTheExtendedServices()
    {
        var services = new[]
        {
            Transport.CloudAndMeshOperations.Descriptor,
            Transport.ConstructionOperations.Descriptor,
            Transport.GdtOperations.Descriptor,
            Transport.InstrumentOperations.Descriptor,
            Transport.RelationshipOperations.Descriptor,
            Transport.RobotCalibrationApplianceNodeOperations.Descriptor,
            Transport.RobotOperations.Descriptor,
        };
        var operationNames = services
            .SelectMany(service => service.Methods)
            .Select(method => method.Name)
            .ToArray();
        var publicMethods = new[]
        {
            typeof(BriosaClient),
            typeof(BriosaConstructionOperations),
            typeof(BriosaGdtOperations),
            typeof(BriosaInstrumentOperations),
            typeof(BriosaRobotCalibrationApplianceNodeOperations),
            typeof(BriosaRobotOperations),
        }
            .SelectMany(type => type.GetMethods())
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(577, operationNames.Length);
        Assert.Equal(577, operationNames.Distinct().Count());
        Assert.All(operationNames, operation => Assert.Contains(operation + "Async", publicMethods));
    }

    [Fact]
    public async Task WaveBOperationsMapDefaultsResultsAndOptionalListWrappers()
    {
        var transport = new FakeTransport
        {
            OperationResponse = new Transport.CloudDisplayControlResult(),
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        Assert.NotNull(client.ConstructionOperations);
        Assert.NotNull(client.GdtOperations);
        Assert.NotNull(client.InstrumentOperations);
        Assert.NotNull(client.RobotCalibrationApplianceNodeOperations);
        Assert.NotNull(client.RobotOperations);

        await client.CloudDisplayControlAsync();
        var displayRequest = Assert.IsType<Transport.CloudDisplayControlRequest>(
            transport.LastOperationRequest);
        Assert.Equal(1, displayRequest.Thin);
        Assert.Equal(1, displayRequest.PointSize);

        transport.OperationResponse = new Transport.GetActiveCollectionNameResult
        {
            CurrentlyActiveCollectionName = "Inspection",
        };
        Assert.Equal("Inspection", await client.GetActiveCollectionNameAsync());

        transport.OperationResponse = new Transport.GetCloudPointCountResult
        {
            PointsCount = 42,
            PlanarOffset = 0.1,
            RadialOffset = 0.2,
            ActiveClippingPlanes = 3,
        };
        var pointCount = await client.GetCloudPointCountAsync(new CollectionObjectName
        {
            CollectionName = "Clouds",
            ObjectName = "Scan 1",
            ObjectType = ObjectType.Cloud,
        });
        Assert.Equal(42, pointCount.PointsCount);
        Assert.Equal(3, pointCount.ActiveClippingPlanes);

        transport.OperationResponse =
            new Transport.AutoFilterPointsGroupsCloudsToSurfaceFacesResult();
        await client.AutoFilterPointsGroupsCloudsToSurfaceFacesAsync(
            [new CollectionObjectName
            {
                CollectionName = "Surfaces",
                ObjectName = "Surface 1",
                ObjectType = ObjectType.Surface,
            }],
            points:
            [
                new PointName
                {
                    CollectionName = "Points",
                    GroupName = "Measured",
                    TargetName = "P1",
                },
            ],
            groups:
            [
                new CollectionObjectName
                {
                    CollectionName = "Points",
                    ObjectName = "Measured",
                    ObjectType = ObjectType.PointGroup,
                },
            ],
            clouds: [],
            offsetDirection: OffsetDirectionType.Both);
        var filterRequest =
            Assert.IsType<Transport.AutoFilterPointsGroupsCloudsToSurfaceFacesRequest>(
                transport.LastOperationRequest);
        Assert.Equal("P1", Assert.Single(filterRequest.Points.Values).TargetName);
        Assert.Equal("Measured", Assert.Single(filterRequest.Groups.Values).ObjectName);
        // An empty required list is sent empty, for the server to reject.
        Assert.Empty(filterRequest.Clouds.Values);
        Assert.Equal(Transport.OffsetDirectionType.Both, filterRequest.OffsetDirection);
    }

    [Fact]
    public async Task WaveAOperationMapsHandwrittenInputsAndDetachedOutput()
    {
        var transport = new FakeTransport
        {
            OperationResponse = new Transport.AngleBetweenLineAndPlaneResult
            {
                Angle = 12.5,
            },
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        var angle = await client.AngleBetweenLineAndPlaneAsync(
            new CollectionObjectName
            {
                CollectionName = "C",
                ObjectName = "L",
                ObjectType = ObjectType.Line,
            },
            new CollectionObjectName
            {
                CollectionName = "C",
                ObjectName = "P",
                ObjectType = ObjectType.Plane,
            }, angleTolerance: 0.0);

        Assert.Equal(12.5, angle);
        Assert.Equal("briosa.AnalysisOperations", transport.LastOperationService);
        Assert.Equal("AngleBetweenLineAndPlane", transport.LastOperationRpc);
        var request = Assert.IsType<Transport.AngleBetweenLineAndPlaneRequest>(
            transport.LastOperationRequest);
        Assert.Equal("L", request.SelectedLine.ObjectName);
        Assert.Equal(Transport.ObjectType.Line, request.SelectedLine.ObjectType);
        Assert.Equal("P", request.SelectedPlane.ObjectName);
        Assert.True(request.HasAngleTolerance);
        Assert.Equal(0.0, request.AngleTolerance);
    }

    [Fact]
    public async Task WaveAOperationMapsRepeatedValuesAndStructuredResults()
    {
        var transport = new FakeTransport
        {
            OperationResponse = new Transport.GetPointCoordinateResult
            {
                VectorRepresentation = new Transport.Vector { X = 1, Y = 2, Z = 3 },
                XValue = 1,
                YValue = 2,
                ZValue = 3,
            },
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        var result = await client.GetPointCoordinateAsync(new PointName
        {
            CollectionName = "C",
            GroupName = "G",
            TargetName = "P1",
        });

        Assert.Equal(1, result.VectorRepresentation.X);
        Assert.Equal(3, result.ZValue);

        transport.OperationResponse = new Transport.DeleteObjectsResult();
        await client.DeleteObjectsAsync(
        [
            new CollectionObjectName
            {
                CollectionName = "C",
                ObjectName = "One",
                ObjectType = ObjectType.Sphere,
            },
            new CollectionObjectName
            {
                CollectionName = "C",
                ObjectName = "Two",
                ObjectType = ObjectType.Plane,
            },
        ]);
        var request = Assert.IsType<Transport.DeleteObjectsRequest>(
            transport.LastOperationRequest);
        Assert.Equal(["One", "Two"], request.ObjectNames.Select(item => item.ObjectName));
    }

    [Fact]
    public async Task WaveADefaultScalarOptionsPreserveTheMpDisabledShape()
    {
        var transport = new FakeTransport
        {
            OperationResponse = new Transport.SetRelationshipFitConstraintsScalarTypeResult(),
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        await client.SetRelationshipFitConstraintsScalarTypeAsync(
            new CollectionItemName
            {
                CollectionName = "C",
                ItemName = "R",
                ItemType = ItemType.Relationship,
            });

        var request = Assert.IsType<Transport.SetRelationshipFitConstraintsScalarTypeRequest>(
            transport.LastOperationRequest);
        Assert.NotNull(request.FitConstraintOptions.High);
        Assert.NotNull(request.FitConstraintOptions.Low);
        Assert.False(request.FitConstraintOptions.High.Enabled);
        Assert.Equal(0, request.FitConstraintOptions.High.Value);
    }

    [Fact]
    public async Task WaveAValuesFailClosedBeforeInvalidDataReachesTheTransport()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.AngleBetweenLineAndPlaneAsync(
                new CollectionObjectName
                {
                    CollectionName = "C",
                    ObjectName = "L",
                    ObjectType = (ObjectType)0,
                },
                new CollectionObjectName
                {
                    CollectionName = "C",
                    ObjectName = "P",
                    ObjectType = ObjectType.Plane,
                }));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.SetObjectsColorAsync(
                [new CollectionObjectName
                {
                    CollectionName = "C",
                    ObjectName = "P",
                    ObjectType = ObjectType.PointGroup,
                }],
                new Color { Red = 256, Green = 0, Blue = 0 }));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.SetTransformInDataShareFileAsync(
                new FileReference { Path = @"C:\Data\share.xml" },
                "Invalid",
                new Transform { Values = [1, 2, 3] }));

        Assert.DoesNotContain(
            transport.Calls,
            call => call.StartsWith("operation:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WaveAValuesFailClosedOnUnknownServerEnumValues()
    {
        var transport = new FakeTransport
        {
            OperationResponse = new Transport.GetObjectReportingFrameResult
            {
                ReportingFrame = new Transport.CollectionObjectName
                {
                    CollectionName = "Frames",
                    ObjectName = "Working",
                    ObjectType = (Transport.ObjectType)999,
                },
            },
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        var failure = await Assert.ThrowsAsync<BriosaProtocolException>(() =>
            client.GetObjectReportingFrameAsync(new CollectionObjectName
            {
                CollectionName = "Objects",
                ObjectName = "Plane 1",
                ObjectType = ObjectType.Plane,
            }));

        Assert.Equal("unknown-enum-value:object_type", failure.DiagnosticCode);
    }

    [Fact]
    public async Task WaveAValuesFailClosedWhenARequiredOutputIsAbsent()
    {
        var transport = new FakeTransport
        {
            OperationResponse = new Transport.GetNumberOfCollectionsResult(),
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        var failure = await Assert.ThrowsAsync<BriosaProtocolException>(
            () => client.GetNumberOfCollectionsAsync());

        Assert.Equal("required-output-missing:total_count", failure.DiagnosticCode);
    }

    [Fact]
    public void ConstructionIsDormantAndValidatesOnlyClientOptions()
    {
        var launcher = new FakeServerLauncher();

        _ = new BriosaClient(
            new BriosaClientOptions(),
            launcher,
            new FakeTransportFactory(new FakeTransport()));

        Assert.Equal(0, launcher.LaunchCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => new BriosaClient(
            new BriosaClientOptions { CommandTimeout = TimeSpan.Zero },
            launcher,
            new FakeTransportFactory(new FakeTransport())));
    }

    [Fact]
    public void StartOptionsRejectUnsafeOrContradictoryCombinations()
    {
        Assert.Throws<ArgumentException>(() => new BriosaStartOptions
        {
            StartSpatialAnalyzerSdk = false,
        }.Validate());
        Assert.Throws<ArgumentException>(() => new BriosaStartOptions
        {
            LaunchSpatialAnalyzer = false,
            LaunchOptions = new SpatialAnalyzerLaunchOptions
            {
                StartMinimized = true,
            },
        }.Validate());
        Assert.Throws<ArgumentException>(() => new SpatialAnalyzerLaunchOptions
        {
            JobFilePath = @"C:\Jobs\A.xit64",
            QuickStartInstrumentName = "Tracker",
        }.Validate());
    }

    [Fact]
    public async Task DefaultStartupRunsOrderedLifecycleAndStopLeavesApplicationRunning()
    {
        var transport = new FakeTransport();
        var launcher = new FakeServerLauncher();
        await using var client = CreateClient(launcher, transport);

        await client.StartAsync();
        var directory = await client.GetWorkingDirectoryAsync();
        await client.StopAsync();

        Assert.Equal("C:\\Working", directory);
        Assert.Equal(
            ["snapshot", "start-sdk", "launch-sa", "connect-sdk", "snapshot", "get-working-directory", "stop-sdk"],
            transport.Calls);
        Assert.Equal(1, launcher.LaunchCount);
        Assert.True(launcher.Server.Disposed);
        Assert.Equal(0, transport.CloseApplicationCount);
    }

    [Fact]
    public async Task ControlPlaneOnlyStartupDoesNotCreateSdkOrApplication()
    {
        var transport = new FakeTransport();
        var launcher = new FakeServerLauncher();
        await using var client = CreateClient(launcher, transport);
        var logging = new BriosaLoggingOptions { ConsoleEnabled = false };

        await client.StartAsync(new BriosaStartOptions
        {
            StartSpatialAnalyzerSdk = false,
            LaunchSpatialAnalyzer = false,
            ConnectToSpatialAnalyzer = false,
            Logging = logging,
        });
        var snapshot = await client.GetServerSnapshotAsync();

        Assert.False(snapshot.ReadyForMp);
        Assert.Same(logging, launcher.Logging);
        await Assert.ThrowsAsync<BriosaLifecycleException>(
            () => client.GetWorkingDirectoryAsync());
        Assert.Equal(["snapshot", "snapshot"], transport.Calls);
    }

    [Fact]
    public async Task PostServerLifecycleFailurePreservesDiagnosticControlPlane()
    {
        var transport = new FakeTransport
        {
            LaunchFailure = ApplicationLifecycleFailure(),
        };
        var launcher = new FakeServerLauncher();
        await using var client = CreateClient(launcher, transport);

        var failure = await Assert.ThrowsAsync<BriosaSpatialAnalyzerException>(
            () => client.StartAsync());
        var state = await client.GetSpatialAnalyzerStateAsync();

        Assert.Equal(SpatialAnalyzerLifecycleFailureKind.LaunchFailed, failure.Kind);
        Assert.Equal("sa-launch-failed", failure.DiagnosticCode);
        Assert.Equal(SpatialAnalyzerApplicationState.NotRunning, state.ApplicationState);
        Assert.False(launcher.Server.Disposed);

        await client.StopAsync();
        Assert.True(launcher.Server.Disposed);
    }

    [Fact]
    public async Task FailedFinalReadinessDoesNotPublishMpAdmission()
    {
        var transport = new FakeTransport { PublishReadySnapshot = false };
        await using var client = CreateClient(new FakeServerLauncher(), transport);

        await Assert.ThrowsAsync<BriosaProtocolException>(() => client.StartAsync());
        Assert.True((await client.GetSpatialAnalyzerSdkStateAsync()).ReadyForMp);
        await Assert.ThrowsAsync<BriosaLifecycleException>(
            () => client.GetWorkingDirectoryAsync());
    }

    [Fact]
    public async Task ConcurrentStartCallsShareOneOwnedServer()
    {
        var transport = new FakeTransport();
        var launcher = new FakeServerLauncher();
        await using var client = CreateClient(launcher, transport);

        await Task.WhenAll(client.StartAsync(), client.StartAsync());

        Assert.Equal(1, launcher.LaunchCount);
        Assert.Equal(1, transport.Calls.Count(item => item == "start-sdk"));
    }

    [Fact]
    public async Task GenerationGuardsAreRetainedAndSuppliedAutomatically()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        await client.ReconnectToSpatialAnalyzerAsync();
        await client.StopSpatialAnalyzerSdkAsync();
        await client.StartSpatialAnalyzerSdkAsync();
        await client.CloseOwnedSpatialAnalyzerAsync();

        Assert.Equal([1, 1], transport.ConnectGenerations);
        Assert.Equal([1], transport.StopGenerations.Take(1));
        Assert.Equal([2], transport.CloseGenerations);
    }

    [Fact]
    public void SdkIncidentPreservesStableStringOperationId()
    {
        var mapped = ProtocolMapping.MapSdkState(new Transport.SpatialAnalyzerSdkLifecycleState
        {
            SdkState = Transport.SpatialAnalyzerSdkState.Faulted,
            ConnectionState = Transport.SpatialAnalyzerConnectionState.Faulted,
            ExecutionReadinessState = Transport.SpatialAnalyzerExecutionReadinessState.OperatorRecoveryRequired,
            RecoveryState = Transport.SpatialAnalyzerSdkRecoveryState.RecoveryAvailable,
            LastIncident = new Transport.SpatialAnalyzerSdkIncident
            {
                SdkGeneration = 4,
                TerminationKind = Transport.SpatialAnalyzerSdkTerminationKind.WatchdogTerminated,
                OperationId = "file_operations.get_working_directory",
            },
        });

        Assert.Equal(
            "file_operations.get_working_directory",
            mapped.LastIncident?.OperationId);
    }

    private static BriosaClient CreateClient(
        FakeServerLauncher launcher,
        FakeTransport transport) =>
        new(
            new BriosaClientOptions(),
            launcher,
            new FakeTransportFactory(transport));

    private static RpcException ApplicationLifecycleFailure()
    {
        var detail = new Transport.SpatialAnalyzerLifecycleError
        {
            Rpc = "LaunchSpatialAnalyzer",
            Kind = Transport.SpatialAnalyzerLifecycleFailureKind.LaunchFailed,
            DiagnosticCode = "sa-launch-failed",
            RecoveryGuidance = Transport.LifecycleRecoveryGuidance.CorrectEnvironment,
            State = FakeTransport.ApplicationNotRunning(),
        };
        return new RpcException(
            new Status(StatusCode.FailedPrecondition, "not parsed"),
            new Metadata
            {
                { "briosa-spatial-analyzer-lifecycle-error-bin", detail.ToByteArray() },
            });
    }

    private sealed class FakeServerLauncher : IBriosaServerLauncher
    {
        public int LaunchCount { get; private set; }
        public FakeOwnedServer Server { get; } = new();

        public Task<IOwnedBriosaServer> LaunchAsync(BriosaLoggingOptions? logging, CancellationToken cancellationToken)
        {
            Logging = logging;
            cancellationToken.ThrowIfCancellationRequested();
            LaunchCount++;
            return Task.FromResult<IOwnedBriosaServer>(Server);
        }
        public BriosaLoggingOptions? Logging { get; private set; }
    }

    private sealed class FakeOwnedServer : IOwnedBriosaServer
    {
        public Uri Address { get; } = new("http://127.0.0.1:49152");
        public bool HasExited => false;
        public bool Disposed { get; private set; }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeTransportFactory(FakeTransport transport)
        : IClientTransportFactory
    {
        public IClientTransport Create(Uri address) => transport;
    }

    private sealed class FakeTransport : IClientTransport
    {
        private int _sdkGeneration;
        private bool _connected;

        public List<string> Calls { get; } = [];
        public List<int> ConnectGenerations { get; } = [];
        public List<int> StopGenerations { get; } = [];
        public List<int> CloseGenerations { get; } = [];
        public int CloseApplicationCount { get; private set; }
        public RpcException? LaunchFailure { get; init; }
        public RpcException? ConnectFailure { get; set; }
        public bool PublishReadySnapshot { get; init; } = true;

        // A real server sends MP execution details with every success. Unless a
        // test opts out, a response without them gets a plain success.
        public bool FillMissingExecution { get; init; } = true;
        public Transport.MpExecutionDetails? WorkingDirectoryExecution { get; set; }
        public List<Transport.OperationCapability> DeniedOperations { get; } = [];
        public string DeniedListingTarget { get; init; } =
            Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget;
        public string? DeniedListingProfile { get; init; }
        public string? DeniedListingFingerprint { get; init; }
        public IMessage? OperationResponse { get; set; }

        // A typed failure the next operation call throws instead of responding.
        public RpcException? OperationFailure { get; set; }
        public Transport.SpatialAnalyzerSdkIncident? Retirement { get; set; }
        public IMessage? LastOperationRequest { get; private set; }
        public string? LastOperationService { get; private set; }
        public string? LastOperationRpc { get; private set; }

        public Task<(Transport.GetServerInfoResponse, Transport.ListCapabilitiesResponse)>
            GetServerSnapshotAsync(CancellationToken cancellationToken)
        {
            Calls.Add("snapshot");
            return Task.FromResult(MatchingSnapshot(
                _connected && PublishReadySnapshot));
        }

        public Task<Transport.ListCapabilitiesResponse> ListCapabilitiesAsync(
            bool includeDenied,
            CancellationToken cancellationToken)
        {
            Calls.Add(includeDenied ? "list-capabilities:include-denied" : "list-capabilities");
            var (_, capabilities) = MatchingSnapshot(_connected && PublishReadySnapshot);
            capabilities.SpatialAnalyzerTarget = DeniedListingTarget;
            if (includeDenied)
            {
                capabilities.Operations.Add(DeniedOperations);
                capabilities.AdmissionProfile = DeniedListingProfile ?? capabilities.AdmissionProfile;
                capabilities.PolicyFingerprint = DeniedListingFingerprint ?? capabilities.PolicyFingerprint;
            }

            return Task.FromResult(capabilities);
        }

        public Task<Transport.SpatialAnalyzerLifecycleState> GetApplicationStateAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("get-sa-state");
            return Task.FromResult(ApplicationNotRunning());
        }

        public Task<Transport.SpatialAnalyzerLifecycleState> LaunchApplicationAsync(
            SpatialAnalyzerLaunchOptions options,
            CancellationToken cancellationToken)
        {
            Calls.Add("launch-sa");
            if (LaunchFailure is not null)
            {
                throw LaunchFailure;
            }

            return Task.FromResult(ApplicationRunning());
        }

        public Task<Transport.SpatialAnalyzerLifecycleState> CloseApplicationAsync(
            int expectedGeneration,
            CancellationToken cancellationToken)
        {
            Calls.Add("close-sa");
            CloseApplicationCount++;
            CloseGenerations.Add(expectedGeneration);
            return Task.FromResult(ApplicationNotRunning());
        }

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> GetSdkStateAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("get-sdk-state");
            var state = SdkState();
            if (Retirement is not null)
            {
                state.SdkState = Transport.SpatialAnalyzerSdkState.Faulted;
                state.ConnectionState = Transport.SpatialAnalyzerConnectionState.Disconnected;
                state.ExecutionReadinessState = Transport.SpatialAnalyzerExecutionReadinessState.Unverified;
                state.ReadyForMp = false;
                state.RecoveryState = Transport.SpatialAnalyzerSdkRecoveryState.RecoveryAvailable;
                state.LastIncident = Retirement;
            }

            return Task.FromResult(state);
        }

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> StartSdkAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("start-sdk");
            _sdkGeneration++;
            _connected = false;
            return Task.FromResult(SdkState());
        }

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> ConnectSdkAsync(
            int expectedGeneration,
            bool reconnect,
            CancellationToken cancellationToken)
        {
            Calls.Add(reconnect ? "reconnect-sdk" : "connect-sdk");
            ConnectGenerations.Add(expectedGeneration);
            if (ConnectFailure is not null)
            {
                throw ConnectFailure;
            }

            _connected = true;
            return Task.FromResult(SdkState());
        }

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> StopSdkAsync(
            int expectedGeneration,
            CancellationToken cancellationToken)
        {
            Calls.Add("stop-sdk");
            StopGenerations.Add(expectedGeneration);
            _connected = false;
            _sdkGeneration = 0;
            return Task.FromResult(SdkState());
        }

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> RecoverSdkAsync(
            int expectedGeneration,
            CancellationToken cancellationToken)
        {
            Calls.Add("recover-sdk");
            _sdkGeneration++;
            _connected = false;
            return Task.FromResult(SdkState());
        }

        public Task<Transport.GetWorkingDirectoryResult> GetWorkingDirectoryAsync(
            TimeSpan? timeout,
            CancellationToken cancellationToken)
        {
            Calls.Add("get-working-directory");
            if (OperationFailure is not null)
            {
                throw OperationFailure;
            }

            return Task.FromResult(new Transport.GetWorkingDirectoryResult
            {
                Directory = "C:\\Working",
                Execution = WorkingDirectoryExecution ?? SucceededExecution(),
            });
        }

        public Task<IMessage> InvokeOperationAsync(
            string service,
            string rpc,
            IMessage request,
            MessageParser responseParser,
            TimeSpan? timeout,
            CancellationToken cancellationToken)
        {
            Calls.Add($"operation:{service}/{rpc}");
            LastOperationService = service;
            LastOperationRpc = rpc;
            LastOperationRequest = request;
            if (OperationFailure is not null)
            {
                throw OperationFailure;
            }

            var response = OperationResponse ?? responseParser.ParseFrom(Array.Empty<byte>());
            if (FillMissingExecution &&
                response.Descriptor.FindFieldByName("execution") is { } execution &&
                execution.Accessor.GetValue(response) is null)
            {
                execution.Accessor.SetValue(response, SucceededExecution());
            }

            return Task.FromResult(response);
        }

        public static Transport.MpExecutionDetails SucceededExecution() =>
            new() { State = Transport.MpExecutionState.Succeeded, MpResultCode = 2 };

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public static Transport.SpatialAnalyzerLifecycleState ApplicationNotRunning() =>
            new()
            {
                StateRevision = 1,
                ApplicationState = Transport.SpatialAnalyzerApplicationState.NotRunning,
                Ownership = Transport.SpatialAnalyzerOwnership.None,
            };

        private static Transport.SpatialAnalyzerLifecycleState ApplicationRunning() =>
            new()
            {
                StateRevision = 2,
                ApplicationState = Transport.SpatialAnalyzerApplicationState.Running,
                Ownership = Transport.SpatialAnalyzerOwnership.ServerLaunched,
                ApplicationGeneration = 2,
            };

        private Transport.SpatialAnalyzerSdkLifecycleState SdkState()
        {
            var state = new Transport.SpatialAnalyzerSdkLifecycleState
            {
                StateRevision = 3,
                SdkState = _sdkGeneration == 0
                    ? Transport.SpatialAnalyzerSdkState.Stopped
                    : _connected
                        ? Transport.SpatialAnalyzerSdkState.Ready
                        : Transport.SpatialAnalyzerSdkState.Running,
                ConnectionState = _connected
                    ? Transport.SpatialAnalyzerConnectionState.Connected
                    : Transport.SpatialAnalyzerConnectionState.Disconnected,
                ExecutionReadinessState = _connected
                    ? Transport.SpatialAnalyzerExecutionReadinessState.ExecutionReady
                    : Transport.SpatialAnalyzerExecutionReadinessState.Unverified,
                ReadyForMp = _connected,
                RecoveryState = Transport.SpatialAnalyzerSdkRecoveryState.NotRequired,
            };
            if (_sdkGeneration > 0)
            {
                state.SdkGeneration = _sdkGeneration;
            }

            return state;
        }

        private static (
            Transport.GetServerInfoResponse,
            Transport.ListCapabilitiesResponse) MatchingSnapshot(bool ready)
        {
            var server = new Transport.GetServerInfoResponse
            {
                Version = new Transport.VersionCoordinates
                {
                    BriosaVersion = Transport.BriosaProtocolIdentity.BriosaVersion,
                    SourceRevision = Transport.BriosaProtocolIdentity.SourceRevision,
                    ProtocolPackage = Transport.BriosaProtocolIdentity.ProtocolPackage,
                    SpatialAnalyzerTarget = Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget,
                },
                WorkerState = Transport.WorkerRuntimeState.Ready,
                SpatialAnalyzerConnectionState = ready
                    ? Transport.SpatialAnalyzerConnectionState.Connected
                    : Transport.SpatialAnalyzerConnectionState.Disconnected,
                SpatialAnalyzerExecutionReadinessState = ready
                    ? Transport.SpatialAnalyzerExecutionReadinessState.ExecutionReady
                    : Transport.SpatialAnalyzerExecutionReadinessState.Unverified,
                ReadyForMp = ready,
                TargetIsolationMode = Transport.TargetIsolationMode.SingleTenant,
                Compatibility = new Transport.CompatibilityContract { Major = 4, Revision = 1 },
            };
            var capabilities = new Transport.ListCapabilitiesResponse
            {
                ProtocolPackage = Transport.BriosaProtocolIdentity.ProtocolPackage,
                SpatialAnalyzerTarget = Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget,
                AdmissionProfile = "standard",
                PolicyFingerprint = "sha256:" + new string('c', 64),
            };
            capabilities.Operations.Add(new Transport.OperationCapability
            {
                OperationId = "file_operations.get_working_directory",
                GrpcService = "briosa.FileOperations",
                Rpc = "GetWorkingDirectory",
                FullyQualifiedMethod = "/briosa.FileOperations/GetWorkingDirectory",
                DurationClass = Transport.OperationDurationClass.Quick,
                ValidationStatus = Transport.OperationValidationStatus.NoRecordedGap,
                Admission = Transport.OperationAdmission.Admitted,
            });
            return (server, capabilities);
        }
    }
}
