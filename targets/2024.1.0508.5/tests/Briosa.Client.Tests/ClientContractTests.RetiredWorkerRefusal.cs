#pragma warning disable CA2000 // Test doubles are disposed through the client session under test.

using Google.Protobuf;
using Grpc.Core;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

// The call which retires the worker can have an unknown outcome. Later
// refusals must preserve independent recovery and replay instructions.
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
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var startupCalls = transport.Calls.Count;
        transport.OperationFailure = retiringFailure;
        var completions = new List<MpCompletion>();

        var retiring = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.SetPointNotesAsync(SamplePoint(), ["first"], onMpCompletion: completions.Add));
        transport.Retirement = new Transport.SpatialAnalyzerSdkIncident
        {
            SdkGeneration = RetiredGeneration,
            TerminationKind = terminationKind,
            ExecutionDisposition = Transport.ExecutionDisposition.StartedOutcomeUnknown,
            OperationId = RetiringOperation,
            DiagnosticCode = retiringDiagnostic,
        };
        transport.OperationFailure = RetiredWorkerRefusal(RefusedOperation, Transport.ReplaySafety.Safe);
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
            transport.Calls.Skip(startupCalls));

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
        Assert.Equal(["get-sdk-state"], transport.Calls.Skip(startupCalls + 3));
    }

    // Get Working Directory uses a dedicated transport call and is replay-safe.
    [Fact]
    public async Task GetWorkingDirectoryRefusedOnARetiredWorkerKeepsBothOutcomesApart()
    {
        const string Operation = "file_operations.get_working_directory";
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var startupCalls = transport.Calls.Count;
        transport.OperationFailure = WorkerOperationFailure(
            Operation,
            Transport.OperationFailureKind.WorkerWatchdogTimeout,
            "worker-execution-watchdog-timeout",
            Transport.ExecutionDisposition.StartedOutcomeUnknown,
            Transport.ReplayGuidance.MayReplay,
            Transport.ReplaySafety.Safe,
            "The SpatialAnalyzer worker requires explicit recovery after a watchdog timeout.");

        var retiring = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.GetWorkingDirectoryAsync());
        transport.OperationFailure = RetiredWorkerRefusal(Operation, Transport.ReplaySafety.Safe);
        var refused = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.GetWorkingDirectoryAsync());

        AssertRetiredWorkerRefusal(refused, Operation, ReplaySafety.Safe);
        Assert.Equal(OperationFailureKind.WorkerWatchdogTimeout, retiring.Kind);
        Assert.Equal(ExecutionDisposition.StartedOutcomeUnknown, retiring.ExecutionDisposition);
        Assert.Equal(RecoveryGuidance.WorkerReplacement, retiring.RecoveryGuidance);
        Assert.Equal(ReplayGuidance.MayReplay, retiring.ReplayGuidance);
        Assert.Equal(
            ["get-working-directory", "get-working-directory"],
            transport.Calls.Skip(startupCalls));
    }

    [Fact]
    public async Task AWorkerCleanupHoldStillRequiresOperatorIntervention()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var startupCalls = transport.Calls.Count;
        transport.OperationFailure = WorkerOperationFailure(
            "file_operations.get_working_directory",
            Transport.OperationFailureKind.WorkerUnavailable,
            "sdk-operator-action-required",
            Transport.ExecutionDisposition.NotStarted,
            Transport.ReplayGuidance.MayReplay,
            Transport.ReplaySafety.Safe,
            "Worker cleanup requires operator intervention before another call.",
            Transport.RecoveryGuidance.OperatorInterventionRequired);

        var refused = await Assert.ThrowsAsync<BriosaOperationException>(
            () => client.GetWorkingDirectoryAsync());

        Assert.Equal(OperationFailureKind.WorkerUnavailable, refused.Kind);
        Assert.Equal("sdk-operator-action-required", refused.DiagnosticCode);
        Assert.Equal(ExecutionDisposition.NotStarted, refused.ExecutionDisposition);
        Assert.Equal(RecoveryGuidance.OperatorInterventionRequired, refused.RecoveryGuidance);
        Assert.Equal(ReplayGuidance.MayReplay, refused.ReplayGuidance);
        Assert.Equal(["get-working-directory"], transport.Calls.Skip(startupCalls));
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

    private static RpcException WorkerOperationFailure(
        string operationId,
        Transport.OperationFailureKind kind,
        string diagnosticCode,
        Transport.ExecutionDisposition disposition,
        Transport.ReplayGuidance replayGuidance,
        Transport.ReplaySafety replaySafety,
        string statusText,
        Transport.RecoveryGuidance recovery = Transport.RecoveryGuidance.WorkerReplacement)
    {
        var detail = new Transport.OperationError
        {
            OperationId = operationId,
            Kind = kind,
            DiagnosticCode = diagnosticCode,
            ExecutionDisposition = disposition,
            RecoveryGuidance = recovery,
            ReplayGuidance = replayGuidance,
            ReplaySafety = replaySafety,
            WorkerGeneration = RetiredGeneration,
        };
        return new RpcException(
            new Status(StatusCode.Unavailable, statusText),
            new Metadata { { "briosa-operation-error-bin", detail.ToByteArray() } });
    }
}
