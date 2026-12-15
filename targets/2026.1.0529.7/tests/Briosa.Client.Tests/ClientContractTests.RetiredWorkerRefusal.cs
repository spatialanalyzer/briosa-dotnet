#pragma warning disable CA2000 // Test doubles are disposed through the client session under test.

using Google.Protobuf;
using Grpc.Core;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

// Server 0.14.0 refuses an MP call on a retired worker generation with one fixed
// combination (spatialanalyzer/briosa#563): Unavailable, WorkerUnavailable,
// sdk-recovery-required, NotStarted, WorkerReplacement and MayReplay. Those
// details describe the refused call only. The earlier call that retired the
// worker keeps its own unknown outcome and replay guidance, and the client
// sends neither call again and never recovers the SDK by itself. The failures
// below are built as the server's outcome mapper builds them.
public sealed partial class ClientContractTests
{
    private const int RetiredGeneration = 1;

    [Theory]
    [InlineData(
        Transport.OperationFailureKind.WorkerWatchdogTimeout,
        "worker-execution-watchdog-timeout",
        "The SpatialAnalyzer worker requires explicit recovery after a watchdog timeout.",
        Transport.SpatialAnalyzerSdkTerminationKind.WatchdogTerminated)]
    [InlineData(
        Transport.OperationFailureKind.WorkerFailure,
        "worker-exited-during-execution",
        "The SpatialAnalyzer worker failed and requires explicit recovery.",
        Transport.SpatialAnalyzerSdkTerminationKind.WorkerProcessExited)]
    public async Task ACallRefusedOnARetiredWorkerIsDecodedApartFromTheCallThatRetiredIt(
        Transport.OperationFailureKind retiringKind,
        string retiringDiagnostic,
        string retiringStatusText,
        Transport.SpatialAnalyzerSdkTerminationKind terminationKind)
    {
        const string RetiringOperation = "utility_operations.set_point_notes";
        const string RefusedOperation = "construction_operations.get_active_collection_name";
        // An unsafe operation whose outcome is unknown must be reconciled first.
        var retiringFailure = WorkerOperationFailure(
            RetiringOperation,
            retiringKind,
            retiringDiagnostic,
            Transport.ExecutionDisposition.StartedOutcomeUnknown,
            Transport.ReplayGuidance.ReconcileBeforeReplay,
            Transport.ReplaySafety.Unsafe,
            retiringStatusText);
        var inner = new FakeTransport();
        var transport = new RetiredWorkerTransport(
            inner,
            new Transport.SpatialAnalyzerSdkIncident
            {
                SdkGeneration = RetiredGeneration,
                TerminationKind = terminationKind,
                ExecutionDisposition = Transport.ExecutionDisposition.StartedOutcomeUnknown,
                OperationId = RetiringOperation,
                DiagnosticCode = retiringDiagnostic,
            },
            retiringFailure,
            RetiredWorkerRefusal(RefusedOperation, Transport.ReplaySafety.Safe),
            RetiredWorkerRefusal(RefusedOperation, Transport.ReplaySafety.Safe));
        await using var client = CreateClient(transport);
        await client.StartAsync();
        var startupCalls = inner.Calls.Count;
        var completions = new List<MpCompletion>();

        var retiring = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.SetPointNotesAsync(SamplePoint(), ["first"], onMpCompletion: completions.Add));
        var refused = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.GetActiveCollectionNameAsync(onMpCompletion: completions.Add));
        var refusedAgain = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.GetActiveCollectionNameAsync(onMpCompletion: completions.Add));

        AssertRetiredWorkerRefusal(refused, RefusedOperation, ReplaySafety.Safe);
        AssertRetiredWorkerRefusal(refusedAgain, RefusedOperation, ReplaySafety.Safe);
        // The refusal changed nothing about the call that retired the worker.
        Assert.Equal(RetiringOperation, retiring.OperationId);
        Assert.Equal(retiringKind.ToString(), retiring.Kind.ToString());
        Assert.Equal(retiringDiagnostic, retiring.DiagnosticCode);
        Assert.Equal(ExecutionDisposition.StartedOutcomeUnknown, retiring.ExecutionDisposition);
        Assert.Equal(RecoveryGuidance.WorkerReplacement, retiring.RecoveryGuidance);
        Assert.Equal(ReplayGuidance.ReconcileBeforeReplay, retiring.ReplayGuidance);
        Assert.Equal(ReplaySafety.Unsafe, retiring.ReplaySafety);
        Assert.Equal(StatusCode.Unavailable, Assert.IsType<RpcException>(retiring.InnerException).StatusCode);
        Assert.Null(retiring.MpExecution);
        Assert.Empty(completions);
        // One submission per call: no replay of either call, no state read and no recovery.
        Assert.Equal(
            [
                "operation:briosa.UtilityOperations/SetPointNotes",
                "operation:briosa.ConstructionOperations/GetActiveCollectionName",
                "operation:briosa.ConstructionOperations/GetActiveCollectionName",
            ],
            inner.Calls.Skip(startupCalls));

        // The lifecycle owner reads the state when it chooses to. The incident keeps
        // the unknown outcome of the retiring call, and recovery is still pending.
        var state = await client.GetSpatialAnalyzerSdkStateAsync();

        Assert.Equal(SpatialAnalyzerSdkState.Faulted, state.SdkState);
        Assert.Equal(SpatialAnalyzerSdkRecoveryState.RecoveryAvailable, state.RecoveryState);
        Assert.False(state.ReadyForMp);
        Assert.Equal(RetiredGeneration, state.SdkGeneration);
        Assert.Equal(RetiredGeneration, state.LastIncident?.SdkGeneration);
        Assert.Equal(ExecutionDisposition.StartedOutcomeUnknown, state.LastIncident?.ExecutionDisposition);
        Assert.Equal(RetiringOperation, state.LastIncident?.OperationId);
        Assert.Equal(["get-sdk-state"], inner.Calls.Skip(startupCalls + 3));
    }

    // The reproduction of spatialanalyzer/briosa#563 through Get Working Directory,
    // which has its own transport call. The retiring call is replay-safe, so the
    // server lets it be sent again; its disposition still says it may have run.
    [Fact]
    public async Task GetWorkingDirectoryRefusedOnARetiredWorkerKeepsBothOutcomesApart()
    {
        const string Operation = "file_operations.get_working_directory";
        var inner = new FakeTransport();
        var transport = new RetiredWorkerTransport(
            inner,
            new Transport.SpatialAnalyzerSdkIncident
            {
                SdkGeneration = RetiredGeneration,
                TerminationKind = Transport.SpatialAnalyzerSdkTerminationKind.WatchdogTerminated,
                ExecutionDisposition = Transport.ExecutionDisposition.StartedOutcomeUnknown,
                OperationId = Operation,
            },
            WorkerOperationFailure(
                Operation,
                Transport.OperationFailureKind.WorkerWatchdogTimeout,
                "worker-execution-watchdog-timeout",
                Transport.ExecutionDisposition.StartedOutcomeUnknown,
                Transport.ReplayGuidance.MayReplay,
                Transport.ReplaySafety.Safe,
                "The SpatialAnalyzer worker requires explicit recovery after a watchdog timeout."),
            RetiredWorkerRefusal(Operation, Transport.ReplaySafety.Safe));
        await using var client = CreateClient(transport);
        await client.StartAsync();
        var startupCalls = inner.Calls.Count;

        var retiring = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.GetWorkingDirectoryAsync());
        var refused = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.GetWorkingDirectoryAsync());

        AssertRetiredWorkerRefusal(refused, Operation, ReplaySafety.Safe);
        Assert.Equal(OperationFailureKind.WorkerWatchdogTimeout, retiring.Kind);
        Assert.Equal(ExecutionDisposition.StartedOutcomeUnknown, retiring.ExecutionDisposition);
        Assert.Equal(RecoveryGuidance.WorkerReplacement, retiring.RecoveryGuidance);
        Assert.Equal(ReplayGuidance.MayReplay, retiring.ReplayGuidance);
        Assert.Equal(
            ["get-working-directory", "get-working-directory"],
            inner.Calls.Skip(startupCalls));
    }

    private static void AssertRetiredWorkerRefusal(
        BriosaOperationException refused,
        string operationId,
        ReplaySafety replaySafety)
    {
        Assert.Equal(StatusCode.Unavailable, Assert.IsType<RpcException>(refused.InnerException).StatusCode);
        Assert.Equal(operationId, refused.OperationId);
        Assert.Equal(OperationFailureKind.WorkerUnavailable, refused.Kind);
        Assert.Equal("sdk-recovery-required", refused.DiagnosticCode);
        Assert.Equal(ExecutionDisposition.NotStarted, refused.ExecutionDisposition);
        Assert.Equal(RecoveryGuidance.WorkerReplacement, refused.RecoveryGuidance);
        Assert.Equal(ReplayGuidance.MayReplay, refused.ReplayGuidance);
        Assert.Equal(replaySafety, refused.ReplaySafety);
        Assert.Null(refused.MpExecution);
        Assert.Null(refused.PolicyDenial);
    }

    private static RpcException RetiredWorkerRefusal(string operationId, Transport.ReplaySafety replaySafety) =>
        WorkerOperationFailure(
            operationId,
            Transport.OperationFailureKind.WorkerUnavailable,
            "sdk-recovery-required",
            Transport.ExecutionDisposition.NotStarted,
            Transport.ReplayGuidance.MayReplay,
            replaySafety,
            "The SpatialAnalyzer worker was retired and requires explicit recovery before another call.");

    // Every failure here is Unavailable with WorkerReplacement on the retired
    // generation, as the server reports the retiring call and each refusal.
    private static RpcException WorkerOperationFailure(
        string operationId,
        Transport.OperationFailureKind kind,
        string diagnosticCode,
        Transport.ExecutionDisposition disposition,
        Transport.ReplayGuidance replayGuidance,
        Transport.ReplaySafety replaySafety,
        string statusText)
    {
        var detail = new Transport.OperationError
        {
            OperationId = operationId,
            Kind = kind,
            DiagnosticCode = diagnosticCode,
            ExecutionDisposition = disposition,
            RecoveryGuidance = Transport.RecoveryGuidance.WorkerReplacement,
            ReplayGuidance = replayGuidance,
            ReplaySafety = replaySafety,
            WorkerGeneration = RetiredGeneration,
        };
        return new RpcException(
            new Status(StatusCode.Unavailable, statusText),
            new Metadata { { "briosa-operation-error-bin", detail.ToByteArray() } });
    }

    private static BriosaClient CreateClient(RetiredWorkerTransport transport) =>
        new(
            new BriosaClientOptions(),
            new FakeServerLauncher(),
            new RetiredWorkerTransportFactory(transport));

    private sealed class RetiredWorkerTransportFactory(RetiredWorkerTransport transport)
        : IClientTransportFactory
    {
        public IClientTransport Create(Uri address) => transport;
    }

    // The fake server with a worker that the first MP call retires. Each MP call
    // gets the next scripted failure, and from then on the lifecycle state reads
    // as the server reports a retired generation. Nothing here recovers by itself.
    private sealed class RetiredWorkerTransport(
        FakeTransport inner,
        Transport.SpatialAnalyzerSdkIncident incident,
        params RpcException[] failures) : IClientTransport
    {
        private readonly Queue<RpcException> _failures = new(failures);
        private bool _retired;

        public Task<(Transport.GetServerInfoResponse ServerInfo, Transport.ListCapabilitiesResponse Capabilities)>
            GetServerSnapshotAsync(CancellationToken cancellationToken) =>
            inner.GetServerSnapshotAsync(cancellationToken);

        public Task<Transport.ListCapabilitiesResponse> ListCapabilitiesAsync(
            bool includeDenied,
            CancellationToken cancellationToken) =>
            inner.ListCapabilitiesAsync(includeDenied, cancellationToken);

        public Task<Transport.SpatialAnalyzerLifecycleState> GetApplicationStateAsync(
            CancellationToken cancellationToken) =>
            inner.GetApplicationStateAsync(cancellationToken);

        public Task<Transport.SpatialAnalyzerLifecycleState> LaunchApplicationAsync(
            SpatialAnalyzerLaunchOptions options,
            CancellationToken cancellationToken) =>
            inner.LaunchApplicationAsync(options, cancellationToken);

        public Task<Transport.SpatialAnalyzerLifecycleState> CloseApplicationAsync(
            int expectedGeneration,
            CancellationToken cancellationToken) =>
            inner.CloseApplicationAsync(expectedGeneration, cancellationToken);

        public async Task<Transport.SpatialAnalyzerSdkLifecycleState> GetSdkStateAsync(
            CancellationToken cancellationToken)
        {
            var state = await inner.GetSdkStateAsync(cancellationToken).ConfigureAwait(false);
            if (!_retired)
            {
                return state;
            }

            state.SdkState = Transport.SpatialAnalyzerSdkState.Faulted;
            state.ConnectionState = Transport.SpatialAnalyzerConnectionState.Disconnected;
            state.ExecutionReadinessState = Transport.SpatialAnalyzerExecutionReadinessState.Unverified;
            state.ReadyForMp = false;
            state.RecoveryState = Transport.SpatialAnalyzerSdkRecoveryState.RecoveryAvailable;
            state.LastIncident = incident;
            return state;
        }

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> StartSdkAsync(
            CancellationToken cancellationToken) =>
            inner.StartSdkAsync(cancellationToken);

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> ConnectSdkAsync(
            int expectedGeneration,
            bool reconnect,
            CancellationToken cancellationToken) =>
            inner.ConnectSdkAsync(expectedGeneration, reconnect, cancellationToken);

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> StopSdkAsync(
            int expectedGeneration,
            CancellationToken cancellationToken) =>
            inner.StopSdkAsync(expectedGeneration, cancellationToken);

        public Task<Transport.SpatialAnalyzerSdkLifecycleState> RecoverSdkAsync(
            int expectedGeneration,
            CancellationToken cancellationToken) =>
            inner.RecoverSdkAsync(expectedGeneration, cancellationToken);

        public Task<Transport.GetWorkingDirectoryResult> GetWorkingDirectoryAsync(
            TimeSpan? timeout,
            CancellationToken cancellationToken)
        {
            if (_failures.Count == 0)
            {
                return inner.GetWorkingDirectoryAsync(timeout, cancellationToken);
            }

            inner.Calls.Add("get-working-directory");
            _retired = true;
            throw _failures.Dequeue();
        }

        public Task<IMessage> InvokeOperationAsync(
            string service,
            string rpc,
            IMessage request,
            MessageParser responseParser,
            TimeSpan? timeout,
            CancellationToken cancellationToken)
        {
            if (_failures.Count == 0)
            {
                return inner.InvokeOperationAsync(service, rpc, request, responseParser, timeout, cancellationToken);
            }

            inner.Calls.Add($"operation:{service}/{rpc}");
            _retired = true;
            throw _failures.Dequeue();
        }

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
