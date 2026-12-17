#pragma warning disable CA2000 // The client owns the test transport and server.
using Google.Protobuf;
using Grpc.Core;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed partial class ClientContractTests
{
    [Theory]
    [InlineData(false, 2)]
    [InlineData(false, 4)]
    [InlineData(true, 2)]
    [InlineData(true, 4)]
    public async Task ObserverRpcExceptionEscapesUnchangedAfterOneCall(bool workingDirectory, int code)
    {
        var execution = Execution(code == 2 ? Transport.MpExecutionState.Succeeded : Transport.MpExecutionState.PartialSuccess, code);
        var transport = new FakeTransport
        {
            WorkingDirectoryExecution = execution,
            OperationResponse = new Transport.GetActiveCollectionNameResult
            {
                CurrentlyActiveCollectionName = "Inspection",
                Execution = execution,
            },
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var observerFailure = new RpcException(new Status(StatusCode.Unavailable, "observer"));
        var completions = new List<MpCompletion>();

        void Observe(MpCompletion completion)
        {
            completions.Add(completion);
            throw observerFailure;
        }

        var failure = await Assert.ThrowsAsync<RpcException>(() => workingDirectory
            ? client.GetWorkingDirectoryAsync(onMpCompletion: Observe)
            : client.GetActiveCollectionNameAsync(onMpCompletion: Observe));

        Assert.Same(observerFailure, failure);
        Assert.Equal(code, Assert.Single(completions).MpResultCode);
        Assert.Single(transport.Calls, call => call == "get-working-directory" ||
            call.StartsWith("operation:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SdkFailureDescribesTheReportedApplicationInsteadOfTheCachedOne(bool reconnect, bool ambiguous)
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        // ApplicationNotFound is emitted by the server. ApplicationAmbiguous exercises
        // the distinct SDK trailer kind already defined by the protocol.
        var detail = new Transport.SpatialAnalyzerSdkLifecycleError
        {
            Rpc = reconnect ? "ReconnectToSpatialAnalyzer" : "ConnectToSpatialAnalyzer",
            Kind = ambiguous
                ? Transport.SpatialAnalyzerSdkLifecycleFailureKind.ApplicationAmbiguous
                : Transport.SpatialAnalyzerSdkLifecycleFailureKind.ApplicationNotFound,
            DiagnosticCode = ambiguous ? "spatial-analyzer-application-ambiguous" : "spatial-analyzer-application-not-found",
            RecoveryGuidance = Transport.LifecycleRecoveryGuidance.RetryAfterStateChange,
            State = await transport.GetSdkStateAsync(CancellationToken.None),
        };
        transport.ConnectFailure = new RpcException(
            new Status(ambiguous ? StatusCode.FailedPrecondition : StatusCode.NotFound, "not parsed"),
            new Metadata { { "briosa-spatial-analyzer-sdk-lifecycle-error-bin", detail.ToByteArray() } });

        var failure = await Assert.ThrowsAsync<BriosaSpatialAnalyzerException>(() => reconnect
            ? client.ReconnectToSpatialAnalyzerAsync()
            : client.ConnectToSpatialAnalyzerAsync());

        Assert.Equal(ambiguous ? SpatialAnalyzerLifecycleFailureKind.ApplicationAmbiguous :
            SpatialAnalyzerLifecycleFailureKind.ApplicationNotFound, failure.Kind);
        Assert.Equal(ambiguous ? SpatialAnalyzerApplicationState.Ambiguous :
            SpatialAnalyzerApplicationState.NotRunning, failure.State.ApplicationState);
        Assert.Equal(SpatialAnalyzerOwnership.None, failure.State.Ownership);
        Assert.Null(failure.State.ApplicationGeneration);
        Assert.Equal(detail.DiagnosticCode, failure.State.DiagnosticCode);
        Assert.Same(transport.ConnectFailure, failure.InnerException);
    }

    [Fact]
    public async Task NewReportTemplateCanBeOmittedOrSupplied()
    {
        var parameter = typeof(BriosaClient).GetMethod(nameof(BriosaClient.MakeNewSaReportAsync))!.GetParameters()[1];
        Assert.True(parameter.IsOptional);
        Assert.Null(parameter.DefaultValue);
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var report = new CollectionItemName { CollectionName = "C", ItemName = "Report", ItemType = ItemType.SaReport };
        var template = report with { ItemName = "Template", ItemType = ItemType.SaReportTemplate };

        Transport.MakeNewSaReportRequest Request() =>
            Transport.MakeNewSaReportRequest.Parser.ParseFrom(transport.LastOperationRequest!.ToByteArray());

        await client.MakeNewSaReportAsync(report);
        Assert.Null(Request().SaReportTemplateItem);
        await client.MakeNewSaReportAsync(report, saReportTemplate: null);
        Assert.Null(Request().SaReportTemplateItem);
        await client.MakeNewSaReportAsync(report, template);
        Assert.Equal("Template", Request().SaReportTemplateItem.ItemName);
        Assert.Equal("Report", Request().NewSaReportItem.ItemName);
        Assert.Equal(3, transport.Calls.Count(call => call.StartsWith("operation:", StringComparison.Ordinal)));
    }
}
