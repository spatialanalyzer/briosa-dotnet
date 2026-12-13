using System.Runtime.ExceptionServices;
using Grpc.Core;

namespace Briosa;

/// <summary>
/// Owns one local Briosa server session and provides typed lifecycle and MP
/// operations for its exact SpatialAnalyzer target.
/// </summary>
public sealed partial class BriosaClient : IAsyncDisposable
{
    private static readonly TimeSpan ServerProbeDelay = TimeSpan.FromMilliseconds(50);

    private readonly BriosaClientOptions _options;
    private readonly IBriosaServerLauncher _serverLauncher;
    private readonly IClientTransportFactory _transportFactory;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ClientSession? _session;
    private Task? _startTask;
    private Task? _stopTask;
    private bool _disposed;

    /// <summary>Creates a dormant client. No process is started by construction.</summary>
    public BriosaClient(BriosaClientOptions? options = null)
        : this(
            options ?? new BriosaClientOptions(),
            new BriosaServerLauncher(),
            new GrpcClientTransportFactory())
    {
    }

    internal BriosaClient(
        BriosaClientOptions options,
        IBriosaServerLauncher serverLauncher,
        IClientTransportFactory transportFactory,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(serverLauncher);
        ArgumentNullException.ThrowIfNull(transportFactory);
        options.Validate();
        _options = options;
        _serverLauncher = serverLauncher;
        _transportFactory = transportFactory;
        _timeProvider = timeProvider ?? TimeProvider.System;
        ConstructionOperations = new BriosaConstructionOperations(this);
        GdtOperations = new BriosaGdtOperations(this);
        InstrumentOperations = new BriosaInstrumentOperations(this);
        RobotCalibrationApplianceNodeOperations =
            new BriosaRobotCalibrationApplianceNodeOperations(this);
        RobotOperations = new BriosaRobotOperations(this);
    }

    /// <summary>Provides grouped construction MP operations.</summary>
    public BriosaConstructionOperations ConstructionOperations { get; }

    /// <summary>Provides grouped GD&amp;T MP operations.</summary>
    public BriosaGdtOperations GdtOperations { get; }

    /// <summary>Provides grouped instrument MP operations.</summary>
    public BriosaInstrumentOperations InstrumentOperations { get; }

    /// <summary>Provides grouped robot calibration appliance node MP operations.</summary>
    public BriosaRobotCalibrationApplianceNodeOperations
        RobotCalibrationApplianceNodeOperations
    { get; }

    /// <summary>Provides grouped robot MP operations.</summary>
    public BriosaRobotOperations RobotOperations { get; }

    /// <summary>Starts the ordinary ready-for-MP local session.</summary>
    public Task StartAsync(CancellationToken cancellationToken = default) =>
        StartAsync(BriosaStartOptions.Default, cancellationToken);

    /// <summary>Starts a local session and performs the selected lifecycle phases.</summary>
    public async Task StartAsync(
        BriosaStartOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        Task startTask;
        options = options with { ServerSelection = options.ServerSelection.Snapshot() };
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (_session?.StartupCompleted == true)
            {
                return;
            }

            if (_startTask is not null)
            {
                startTask = _startTask;
            }
            else if (_session is not null)
            {
                throw new BriosaLifecycleException("startup-partially-completed");
            }
            else if (_stopTask is not null)
            {
                throw new BriosaLifecycleException("client-stop-in-progress");
            }
            else
            {
                startTask = StartCoreAsync(options);
                _startTask = startTask;
                _ = startTask.ContinueWith(
                    static task => _ = task.Exception,
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted |
                        TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
        finally
        {
            _gate.Release();
        }

        await startTask.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Returns an identity-validated snapshot of the owned server.</summary>
    public Task<BriosaServerSnapshot> GetServerSnapshotAsync(
        CancellationToken cancellationToken = default) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                try
                {
                    var response = await session.Transport
                        .GetServerSnapshotAsync(token)
                        .ConfigureAwait(false);
                    var snapshot = ProtocolMapping.MapSnapshot(
                        response.ServerInfo,
                        response.Capabilities);
                    session.UpdateSnapshot(snapshot);
                    return snapshot;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(exception, token);
                }
            },
            cancellationToken);

    /// <summary>
    /// Lists the operations that the server's active policy denies, each with the
    /// precedence step that denied it, together with the admission profile and
    /// the policy fingerprint the listing was taken under. This is a diagnostic
    /// listing: it never changes the admitted operations of
    /// <see cref="GetServerSnapshotAsync"/>, and a denied operation stays denied
    /// by the server when called.
    /// </summary>
    public Task<BriosaDeniedOperationListing> GetDeniedOperationsAsync(
        CancellationToken cancellationToken = default) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                try
                {
                    var capabilities = await session.Transport
                        .ListCapabilitiesAsync(includeDenied: true, token)
                        .ConfigureAwait(false);
                    BriosaProtocolCompatibility.ValidateCapabilities(capabilities);
                    return ProtocolMapping.MapDeniedCapabilities(capabilities);
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(exception, token);
                }
            },
            cancellationToken);

    /// <summary>Reads current SpatialAnalyzer application and ownership state.</summary>
    public Task<SpatialAnalyzerLifecycleState> GetSpatialAnalyzerStateAsync(
        CancellationToken cancellationToken = default) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                try
                {
                    var state = ProtocolMapping.MapApplicationState(
                        await session.Transport.GetApplicationStateAsync(token)
                            .ConfigureAwait(false));
                    session.ApplicationState = state;
                    return state;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(exception, token);
                }
            },
            cancellationToken);

    /// <summary>Launches a new exact-target SpatialAnalyzer application.</summary>
    public Task<SpatialAnalyzerLifecycleState> LaunchSpatialAnalyzerAsync(
        CancellationToken cancellationToken = default) =>
        LaunchSpatialAnalyzerAsync(new SpatialAnalyzerLaunchOptions(), cancellationToken);

    /// <summary>Launches SpatialAnalyzer with approved, structured launch inputs.</summary>
    public Task<SpatialAnalyzerLifecycleState> LaunchSpatialAnalyzerAsync(
        SpatialAnalyzerLaunchOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        return RunLifecycleAsync(
            async (session, token) =>
            {
                try
                {
                    var state = ProtocolMapping.MapApplicationState(
                        await session.Transport.LaunchApplicationAsync(options, token)
                            .ConfigureAwait(false));
                    session.ApplicationState = state;
                    return state;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(exception, token);
                }
            },
            cancellationToken);
    }

    /// <summary>Closes only the SpatialAnalyzer application owned by this server.</summary>
    public Task<SpatialAnalyzerLifecycleState> CloseOwnedSpatialAnalyzerAsync(
        CancellationToken cancellationToken = default) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                var current = await EnsureApplicationStateAsync(session, token)
                    .ConfigureAwait(false);
                var generation = RequireGeneration(
                    current.ApplicationGeneration,
                    "application-generation-unavailable");
                try
                {
                    var state = ProtocolMapping.MapApplicationState(
                        await session.Transport.CloseApplicationAsync(generation, token)
                            .ConfigureAwait(false));
                    session.ApplicationState = state;
                    return state;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(exception, token, current);
                }
            },
            cancellationToken);

    /// <summary>Reads SDK process, connection, readiness, and recovery state.</summary>
    public Task<SpatialAnalyzerSdkLifecycleState> GetSpatialAnalyzerSdkStateAsync(
        CancellationToken cancellationToken = default) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                try
                {
                    var state = ProtocolMapping.MapSdkState(
                        await session.Transport.GetSdkStateAsync(token)
                            .ConfigureAwait(false));
                    session.UpdateSdkState(state);
                    return state;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(
                        exception,
                        token,
                        session.ApplicationState);
                }
            },
            cancellationToken);

    /// <summary>Starts a new disconnected SDK generation.</summary>
    public Task<SpatialAnalyzerSdkLifecycleState> StartSpatialAnalyzerSdkAsync(
        CancellationToken cancellationToken = default) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                try
                {
                    var state = ProtocolMapping.MapSdkState(
                        await session.Transport.StartSdkAsync(token)
                            .ConfigureAwait(false));
                    session.UpdateSdkState(state);
                    return state;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(
                        exception,
                        token,
                        session.ApplicationState);
                }
            },
            cancellationToken);

    /// <summary>Connects the current SDK generation and proves MP readiness.</summary>
    public Task<SpatialAnalyzerSdkLifecycleState> ConnectToSpatialAnalyzerAsync(
        CancellationToken cancellationToken = default) =>
        ConnectSdkAsync(reconnect: false, cancellationToken);

    /// <summary>Retries connection and readiness on the current healthy SDK generation.</summary>
    public Task<SpatialAnalyzerSdkLifecycleState> ReconnectToSpatialAnalyzerAsync(
        CancellationToken cancellationToken = default) =>
        ConnectSdkAsync(reconnect: true, cancellationToken);

    /// <summary>Stops the current SDK generation without closing SpatialAnalyzer.</summary>
    public Task<SpatialAnalyzerSdkLifecycleState> StopSpatialAnalyzerSdkAsync(
        CancellationToken cancellationToken = default) =>
        RunSdkGenerationTransitionAsync(
            static (transport, generation, token) =>
                transport.StopSdkAsync(generation, token),
            cancellationToken);

    /// <summary>Replaces a faulted SDK generation without replaying MP work.</summary>
    public Task<SpatialAnalyzerSdkLifecycleState> RecoverSpatialAnalyzerSdkAsync(
        CancellationToken cancellationToken = default) =>
        RunSdkGenerationTransitionAsync(
            static (transport, generation, token) =>
                transport.RecoverSdkAsync(generation, token),
            cancellationToken);

    /// <summary>Executes Get Working Directory once. The client never retries it.</summary>
    /// <param name="onMpCompletion">Receives how the MP command completed when the call succeeds.</param>
    /// <param name="cancellationToken">Cancels the client wait for the operation.</param>
    public async Task<string> GetWorkingDirectoryAsync(
        Action<MpCompletion>? onMpCompletion = null,
        CancellationToken cancellationToken = default)
    {
        ClientSession session;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (_startTask is not null)
            {
                throw new BriosaLifecycleException("client-start-in-progress");
            }

            session = RequireStartedSession();
            if (!session.TryEnterCommand())
            {
                throw new BriosaLifecycleException("mp-command-admission-closed");
            }
        }
        finally
        {
            _gate.Release();
        }

        try
        {
            var response = await session.Transport.GetWorkingDirectoryAsync(
                    _options.CommandTimeout,
                    cancellationToken)
                .ConfigureAwait(false);
            var completion = ProtocolMapping.MapMpCompletion(response);
            onMpCompletion?.Invoke(completion);
            return response.HasDirectory
                ? response.Directory
                : throw new BriosaProtocolException("working-directory-missing");
        }
        catch (RpcException exception)
        {
            throw ProtocolMapping.MapRpcException(
                exception,
                cancellationToken,
                session.ApplicationState);
        }
        finally
        {
            session.ExitCommand();
        }
    }

    /// <summary>Ends this client-owned server session. SpatialAnalyzer remains running.</summary>
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        Task stopTask;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            stopTask = _stopTask ??= StopCoreAsync(_startTask);
        }
        finally
        {
            _gate.Release();
        }

        await stopTask.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Task stopTask;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            stopTask = _stopTask ??= StopCoreAsync(_startTask);
        }
        finally
        {
            _gate.Release();
        }

        await stopTask.ConfigureAwait(false);
        _gate.Dispose();
    }

    private async Task StartCoreAsync(BriosaStartOptions options)
    {
        // Until the client's session owns them, the server and transport that this
        // startup created belong to this method, which releases them on any exit.
        IOwnedBriosaServer? server = null;
        IClientTransport? transport = null;
        ClientSession? session = null;
        StartupBudget? budget = null;
        var completed = false;
        var startTaskCleared = false;

        try
        {
            // One monotonic start instant and one overall budget for every phase.
            budget = new StartupBudget(options, _timeProvider);
            var token = budget.Token;
            server = await _serverLauncher.LaunchAsync(options, token).ConfigureAwait(false);
            transport = _transportFactory.Create(server.Address);
            var snapshot = await WaitForServerAsync(server, transport, token)
                .ConfigureAwait(false);
            // The first validated snapshot: an omitted StartupTimeout adopts the
            // server's published startup allowance once, here and never again.
            // With published bounds, the budget is decided against the clock from
            // here on: before ownership passes, before each lifecycle submission
            // (the transport's BeforeSubmit check, after the request is built), and
            // before readiness is accepted and the startup published. Without them,
            // as from Server 0.10.0, only the budget's timer ends the startup.
            budget.Adopt(snapshot.LifecycleBounds, options);
            budget.EnsureWithinBudget();
            var candidate = new ClientSession(server, transport, snapshot)
            {
                // With published bounds, only a published startup admits MP
                // commands, so a refresh after a failed start never reopens them.
                AdmissionRequiresPublishedStartup = budget.Enforced,
            };

            await _gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();
                // With published bounds, a startup whose budget has ended never
                // takes ownership, even if its cancelled wait was granted the gate;
                // the finally below stops the server it launched. Without them, as
                // in client 0.5.0, a granted wait takes ownership, and the session
                // stops the server.
                budget.EnsureWithinBudget();
                _session = candidate;
            }
            finally
            {
                _gate.Release();
            }

            // The session owns the server and transport now; StopAsync and
            // DisposeAsync release them.
            session = candidate;
            server = null;
            transport = null;
            if (budget.Enforced)
            {
                session.Transport.BeforeSubmit = budget.EnsureWithinBudget;
            }

            if (options.StartSpatialAnalyzerSdk)
            {
                session.UpdateSdkState(ProtocolMapping.MapSdkState(
                    await session.Transport.StartSdkAsync(token)
                        .ConfigureAwait(false)));
            }

            if (options.LaunchSpatialAnalyzer)
            {
                session.ApplicationState = ProtocolMapping.MapApplicationState(
                    await session.Transport.LaunchApplicationAsync(options.LaunchOptions, token)
                        .ConfigureAwait(false));
            }

            BriosaServerSnapshot? refreshedSnapshot = null;
            if (options.ConnectToSpatialAnalyzer)
            {
                var sdk = await EnsureSdkStateAsync(session, token).ConfigureAwait(false);
                var generation = RequireGeneration(
                    sdk.SdkGeneration,
                    "sdk-generation-unavailable");
                session.UpdateSdkState(ProtocolMapping.MapSdkState(
                    await session.Transport.ConnectSdkAsync(
                            generation,
                            reconnect: false,
                            token)
                        .ConfigureAwait(false)));
                var refreshed = await session.Transport.GetServerSnapshotAsync(token)
                    .ConfigureAwait(false);
                // Map and validate the refresh first, then decide: the time mapping
                // takes counts against the budget, and a mapping error after the
                // deadline becomes the timeout's cause.
                refreshedSnapshot = ProtocolMapping.MapSnapshot(
                    refreshed.ServerInfo,
                    refreshed.Capabilities);
            }

            if (budget.Enforced)
            {
                // With published bounds, the last budget check, committing the
                // refreshed state, publishing readiness and ending the pending start
                // happen together under the client's gate, so nothing that can wait
                // sits between the last check and the moment the startup becomes
                // usable. A timeout leaves the startup unpublished and MP admission
                // closed.
                await _gate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    var timerFailure = budget.StopTimer();
                    budget.EnsureWithinBudget();
                    CommitRefreshedSnapshot(session, refreshedSnapshot);
                    timerFailure?.Throw();
                    session.PublishStartup();
                    session.Transport.BeforeSubmit = null;
                    _startTask = null;
                    startTaskCleared = true;
                }
                finally
                {
                    _gate.Release();
                }
            }
            else
            {
                // Without published bounds, as from Server 0.10.0, the sequence of
                // client 0.5.0: commit, publish, then end the pending start below.
                CommitRefreshedSnapshot(session, refreshedSnapshot);
                session.PublishStartup();
            }

            completed = true;
        }
        catch (RpcException exception) when (budget is { Source.IsCancellationRequested: true })
        {
            // gRPC reports the expired budget as a cancelled call. Only the budget
            // cancels this token; a caller's own cancellation stops StartAsync waiting.
            throw new BriosaStartupException("startup-timeout", exception);
        }
        catch (Exception exception) when (
            exception is RpcException or BriosaException or ArgumentNullException &&
            exception is not BriosaStartupException &&
            budget is not null && budget.HasExpired())
        {
            // With published bounds, a phase that fails or returns a malformed reply
            // after the deadline, before the timer callback runs, reports the
            // timeout, with that failure as its cause. That includes a reply whose
            // state is missing, which mapping rejects with ArgumentNullException.
            // Before the deadline, and without published bounds, the failure keeps
            // its own error.
            throw new BriosaStartupException("startup-timeout", exception);
        }
        catch (RpcException exception) when (session is not null)
        {
            throw ProtocolMapping.MapRpcException(
                exception,
                budget!.Token,
                session.ApplicationState);
        }
        catch (OperationCanceledException exception) when (budget is { Source.IsCancellationRequested: true })
        {
            throw new BriosaStartupException("startup-timeout", exception);
        }
        finally
        {
            // The budget check belongs to this startup only.
            if (session is not null)
            {
                session.Transport.BeforeSubmit = null;
            }

            // Whatever ended the startup before the session took ownership, such
            // as a timeout or disposal while waiting to publish the session, the
            // server process this startup launched does not outlive it. Each
            // release is attempted even when another one throws, and the startup's
            // own failure stays the one its callers see.
            var teardownFailure = await DisposeAllAsync(transport, server).ConfigureAwait(false);
            try
            {
                if (!startTaskCleared)
                {
                    await _gate.WaitAsync().ConfigureAwait(false);
                    try
                    {
                        _startTask = null;
                    }
                    finally
                    {
                        _gate.Release();
                    }
                }
            }
            finally
            {
                // On the path without bounds the startup token, as in 0.5.0,
                // stays armed through the gate wait that ends the pending start.
                try
                {
                    budget?.Dispose();
                }
#pragma warning disable CA1031 // A startup failure takes precedence over a budget disposal failure.
                catch (Exception exception)
#pragma warning restore CA1031
                {
                    teardownFailure ??= ExceptionDispatchInfo.Capture(exception);
                }
            }

            // The startup's own failure stays the one its callers see; a teardown
            // failure is reported only if it is the sole failure.
            if (completed)
            {
                teardownFailure?.Throw();
            }
        }
    }

    // Commits the snapshot refreshed after Connect, if there is one, and requires
    // the readiness it reports, as client 0.5.0 did.
    private static void CommitRefreshedSnapshot(
        ClientSession session,
        BriosaServerSnapshot? refreshedSnapshot)
    {
        if (refreshedSnapshot is null)
        {
            return;
        }

        session.UpdateSnapshot(refreshedSnapshot);
        if (!session.Snapshot.ReadyForMp || session.SdkState?.ReadyForMp != true)
        {
            throw new BriosaProtocolException("startup-readiness-not-established");
        }
    }

    // Disposes each resource in order, attempting every one even when an earlier
    // one throws, and returns the first failure.
    private static async Task<ExceptionDispatchInfo?> DisposeAllAsync(
        params IAsyncDisposable?[] resources)
    {
        ExceptionDispatchInfo? failure = null;
        foreach (var resource in resources)
        {
            if (resource is null)
            {
                continue;
            }

            try
            {
                await resource.DisposeAsync().ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Every resource is released whatever an earlier one threw.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                failure ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        return failure;
    }

    private static async Task<BriosaServerSnapshot> WaitForServerAsync(
        IOwnedBriosaServer server,
        IClientTransport transport,
        CancellationToken cancellationToken)
    {
        // Another listener can hold the port open after our process has failed
        // to bind. Interrupt either discovery RPC without cancelling the budget.
        using var discovery = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var exit = server.WaitForExitAsync(discovery.Token);
        if (exit is null)
        {
            return await ProbeServerAsync(server, transport, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            var probe = ProbeServerAsync(server, transport, discovery.Token);
            if (await Task.WhenAny(probe, exit).ConfigureAwait(false) == exit)
            {
                await discovery.CancelAsync().ConfigureAwait(false);
            }

            var snapshot = await probe.ConfigureAwait(false);
            return server.HasExited ? throw ServerExited(server) : snapshot;
        }
        catch (Exception exception) when (
            exception is OperationCanceledException or RpcException or BriosaTransportException &&
            !cancellationToken.IsCancellationRequested && server.HasExited)
        {
            throw ServerExited(server);
        }
        finally
        {
            await discovery.CancelAsync().ConfigureAwait(false);
            await exit.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private static BriosaStartupException ServerExited(IOwnedBriosaServer server) =>
        new(server.ExitCode switch
        {
            2 => "server-configuration-invalid",
            3 => "server-endpoint-bind-failed",
            _ => "server-process-exited"
        });

    private static async Task<BriosaServerSnapshot> ProbeServerAsync(
        IOwnedBriosaServer server,
        IClientTransport transport,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (server.HasExited)
            {
                throw ServerExited(server);
            }

            try
            {
                var response = await transport.GetServerSnapshotAsync(cancellationToken)
                    .ConfigureAwait(false);
                if (server.HasExited)
                {
                    throw ServerExited(server);
                }

                BriosaProtocolCompatibility.ValidateInstallation(response.ServerInfo, server.Installation);
                return ProtocolMapping.MapSnapshot(
                    response.ServerInfo,
                    response.Capabilities);
            }
            catch (RpcException exception) when (
                exception.StatusCode == StatusCode.Unavailable)
            {
                await Task.Delay(ServerProbeDelay, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (RpcException exception)
            {
                throw ProtocolMapping.MapRpcException(exception, cancellationToken);
            }
        }
    }

    private Task<SpatialAnalyzerSdkLifecycleState> ConnectSdkAsync(
        bool reconnect,
        CancellationToken cancellationToken) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                var current = await EnsureSdkStateAsync(session, token)
                    .ConfigureAwait(false);
                var generation = RequireGeneration(
                    current.SdkGeneration,
                    "sdk-generation-unavailable");
                try
                {
                    var state = ProtocolMapping.MapSdkState(
                        await session.Transport.ConnectSdkAsync(
                                generation,
                                reconnect,
                                token)
                            .ConfigureAwait(false));
                    session.UpdateSdkState(state);
                    return state;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(
                        exception,
                        token,
                        session.ApplicationState);
                }
            },
            cancellationToken);

    private Task<SpatialAnalyzerSdkLifecycleState> RunSdkGenerationTransitionAsync(
        Func<IClientTransport, int, CancellationToken, Task<Briosa.Client.Transport.SpatialAnalyzerSdkLifecycleState>> transition,
        CancellationToken cancellationToken) =>
        RunLifecycleAsync(
            async (session, token) =>
            {
                var current = await EnsureSdkStateAsync(session, token)
                    .ConfigureAwait(false);
                var generation = RequireGeneration(
                    current.SdkGeneration,
                    "sdk-generation-unavailable");
                try
                {
                    var state = ProtocolMapping.MapSdkState(
                        await transition(session.Transport, generation, token)
                            .ConfigureAwait(false));
                    session.UpdateSdkState(state);
                    return state;
                }
                catch (RpcException exception)
                {
                    throw ProtocolMapping.MapRpcException(
                        exception,
                        token,
                        session.ApplicationState);
                }
            },
            cancellationToken);

    private async Task<T> RunLifecycleAsync<T>(
        Func<ClientSession, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (_startTask is not null)
            {
                throw new BriosaLifecycleException("client-start-in-progress");
            }

            if (_stopTask is not null)
            {
                throw new BriosaLifecycleException("client-stop-in-progress");
            }

            return await operation(RequireStartedSession(), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task<SpatialAnalyzerLifecycleState> EnsureApplicationStateAsync(
        ClientSession session,
        CancellationToken cancellationToken)
    {
        if (session.ApplicationState is not null)
        {
            return session.ApplicationState;
        }

        var state = ProtocolMapping.MapApplicationState(
            await session.Transport.GetApplicationStateAsync(cancellationToken)
                .ConfigureAwait(false));
        session.ApplicationState = state;
        return state;
    }

    private static async Task<SpatialAnalyzerSdkLifecycleState> EnsureSdkStateAsync(
        ClientSession session,
        CancellationToken cancellationToken)
    {
        if (session.SdkState is not null)
        {
            return session.SdkState;
        }

        var state = ProtocolMapping.MapSdkState(
            await session.Transport.GetSdkStateAsync(cancellationToken)
                .ConfigureAwait(false));
        session.UpdateSdkState(state);
        return state;
    }

    private async Task StopCoreAsync(Task? pendingStart)
    {
        ClientSession? session = null;
        try
        {
            if (pendingStart is not null)
            {
                try
                {
                    await pendingStart.ConfigureAwait(false);
                }
#pragma warning disable CA1031 // The startup's fault belongs to its own callers.
                catch (Exception)
#pragma warning restore CA1031
                {
                    // The startup's own callers see its failure, whatever its type,
                    // on the startup's task. This stop still detaches and closes the
                    // session that startup left, so a fault never leaves the server
                    // running and unreachable.
                }
            }

            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                session = _session;
                _session = null;
                session?.CloseCommandAdmission();
            }
            finally
            {
                _gate.Release();
            }

            if (session is null)
            {
                return;
            }

            ExceptionDispatchInfo? closeFailure;
            try
            {
                await session.WaitForCommandsAsync().ConfigureAwait(false);
                await StopSdkBestEffortAsync(session).ConfigureAwait(false);
            }
            finally
            {
                // The transport and the server are closed whatever the shutdown
                // above threw, and the server even when the transport close throws.
                // A shutdown failure stays the one reported; otherwise a close
                // failure is reported once every close has been attempted.
                closeFailure = await DisposeAllAsync(session.Transport, session.Server)
                    .ConfigureAwait(false);
            }

            closeFailure?.Throw();
        }
        finally
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                _stopTask = null;
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    private static async Task StopSdkBestEffortAsync(ClientSession session)
    {
        try
        {
            var state = await EnsureSdkStateAsync(session, CancellationToken.None)
                .ConfigureAwait(false);
            if (state.SdkGeneration is { } generation &&
                state.SdkState != SpatialAnalyzerSdkState.Stopped)
            {
                await session.Transport.StopSdkAsync(generation, CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (
            exception is BriosaException or RpcException or ObjectDisposedException)
        {
        }
    }

    private ClientSession RequireStartedSession() =>
        _session ?? throw new BriosaLifecycleException("client-not-started");

    private static int RequireGeneration(int? generation, string diagnosticCode) =>
        generation is > 0
            ? generation.Value
            : throw new BriosaLifecycleException(diagnosticCode);

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private sealed class ClientSession(
        IOwnedBriosaServer server,
        IClientTransport transport,
        BriosaServerSnapshot snapshot)
    {
        private readonly object _commandSync = new();
        private readonly TaskCompletionSource _commandsDrained = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _commandAdmissionOpen;
        private int _activeCommands;

        public IOwnedBriosaServer Server { get; } = server;
        public IClientTransport Transport { get; } = transport;
        public BriosaServerSnapshot Snapshot { get; set; } = snapshot;
        public SpatialAnalyzerLifecycleState? ApplicationState { get; set; }
        public SpatialAnalyzerSdkLifecycleState? SdkState { get; private set; }
        public bool StartupCompleted { get; private set; }

        // Set when the first validated snapshot published lifecycle bounds: MP
        // commands are then admitted only once the startup is published, so a
        // state refresh after a failed start never reopens them. Without bounds,
        // as in client 0.5.0, readiness alone decides.
        public bool AdmissionRequiresPublishedStartup { get; init; }

        public void UpdateSdkState(SpatialAnalyzerSdkLifecycleState state)
        {
            SdkState = state;
            lock (_commandSync)
            {
                RefreshCommandAdmission();
            }
        }

        public void UpdateSnapshot(BriosaServerSnapshot snapshot)
        {
            Snapshot = snapshot;
            lock (_commandSync)
            {
                RefreshCommandAdmission();
            }
        }

        public void PublishStartup()
        {
            StartupCompleted = true;
            lock (_commandSync)
            {
                RefreshCommandAdmission();
            }
        }

        private void RefreshCommandAdmission() =>
            _commandAdmissionOpen =
                (StartupCompleted || !AdmissionRequiresPublishedStartup) &&
                Snapshot.ReadyForMp && SdkState?.ReadyForMp == true;

        public bool TryEnterCommand()
        {
            lock (_commandSync)
            {
                if (!_commandAdmissionOpen)
                {
                    return false;
                }

                _activeCommands++;
                return true;
            }
        }

        public void ExitCommand()
        {
            lock (_commandSync)
            {
                _activeCommands--;
                if (_activeCommands == 0 && !_commandAdmissionOpen)
                {
                    _commandsDrained.TrySetResult();
                }
            }
        }

        public void CloseCommandAdmission()
        {
            lock (_commandSync)
            {
                _commandAdmissionOpen = false;
                if (_activeCommands == 0)
                {
                    _commandsDrained.TrySetResult();
                }
            }
        }

        public Task WaitForCommandsAsync()
        {
            lock (_commandSync)
            {
                return _activeCommands == 0
                    ? Task.CompletedTask
                    : _commandsDrained.Task;
            }
        }
    }
}
