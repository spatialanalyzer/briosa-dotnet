#pragma warning disable CA2000 // The client owns its disposable test doubles.

using Google.Protobuf;
using Grpc.Core;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed partial class ClientContractTests
{
    [Fact]
    public async Task RelationshipReadKeepsTheStrictPositionalDefault()
    {
        var transport = new FakeTransport { OperationResponse = RelationshipReply() };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        RelationshipAssociatedData result = await client.GetRelationshipAssociatedDataAsync(RelationshipInput, default);

        Assert.Equal("Plane", result.RelationshipType);
        Assert.Empty(result.PointGroups);
        Assert.False(ReadRelationshipRequest(transport).HasAllowPartialResults);
    }

    [Fact]
    public async Task RelationshipReadOptInIsPerCallAndPreservesPointOrderAndRefusals()
    {
        var transport = new FakeTransport { OperationResponse = RefusedListsReply() };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var completions = new List<MpCompletion>();

        RelationshipAssociatedDataWithRetrievals result = await client.GetRelationshipAssociatedDataWithRetrievalsAsync(
            RelationshipInput, true, completions.Add, CancellationToken.None);

        var optedIn = ReadRelationshipRequest(transport);
        Assert.True(optedIn.HasAllowPartialResults);
        Assert.True(optedIn.AllowPartialResults);
        Assert.Equal("Plane", result.RelationshipType);
        Assert.Equal([InputPoint, InputPoint with { TargetName = "A" }, InputPoint], result.IndividualPoints);
        Assert.Null(result.PointGroups);
        Assert.Null(result.PointClouds);
        Assert.Null(result.Objects);
        Assert.Equal(["relationship_type", "individual_points", "point_groups", "point_clouds", "objects"],
            result.OutputRetrievals.Select(row => row.FieldName));
        Assert.All(result.OutputRetrievals.Take(2), row =>
        {
            Assert.Equal(OutputRetrievalState.Retrieved, row.State);
            Assert.Null(row.DiagnosticCode);
        });
        Assert.All(result.OutputRetrievals.Skip(2), row =>
        {
            Assert.Equal(OutputRetrievalState.Failed, row.State);
            Assert.Equal("sdk-output-getter-refused", row.DiagnosticCode);
        });
        var completion = Assert.Single(completions);
        Assert.Equal(MpExecutionState.Succeeded, completion.State);
        Assert.Equal(2, completion.MpResultCode);
        Assert.Single(transport.Calls, IsOperationCall);

        // A later call on this same client must reject the same unsolicited reply.
        await Assert.ThrowsAsync<BriosaProtocolException>(
            () => client.GetRelationshipAssociatedDataAsync(RelationshipInput));
        var strict = ReadRelationshipRequest(transport);
        Assert.False(strict.HasAllowPartialResults);
        Assert.Equal(optedIn.RelationshipName, strict.RelationshipName);

        await Assert.ThrowsAsync<BriosaProtocolException>(
            () => client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, allowPartialResults: false));
        var disabled = ReadRelationshipRequest(transport);
        Assert.True(disabled.HasAllowPartialResults);
        Assert.False(disabled.AllowPartialResults);
        Assert.Equal(strict.RelationshipName, disabled.RelationshipName);
        Assert.Equal(3, transport.Calls.Count(IsOperationCall));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(2, false)]
    [InlineData(4, true)]
    [InlineData(4, false)]
    public async Task RelationshipReadReturnsDeliveredListsAndObservesMpCompletion(int code, bool allowPartialResults)
    {
        var reply = RelationshipReply();
        if (code == 4)
        {
            reply.Execution.State = Transport.MpExecutionState.PartialSuccess;
            reply.Execution.MpResultCode = code;
            reply.AssociatedData.PointClouds.Add(Cloud());
        }

        var transport = new FakeTransport { OperationResponse = reply };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var completions = new List<MpCompletion>();
        Func<CollectionItemName, Action<MpCompletion>?, CancellationToken, Task<RelationshipAssociatedData>> read =
            client.GetRelationshipAssociatedDataAsync;
        var strict = await read(RelationshipInput, completions.Add, CancellationToken.None);
        Assert.False(ReadRelationshipRequest(transport).HasAllowPartialResults);
        var result = await client.GetRelationshipAssociatedDataWithRetrievalsAsync(
            RelationshipInput, allowPartialResults, completions.Add);

        Assert.Empty(result.IndividualPoints);
        Assert.Empty(result.PointGroups!);
        Assert.Empty(result.Objects!);
        Assert.NotNull(result.PointClouds);
        Assert.Equal(strict.PointClouds, result.PointClouds);
        if (code == 4)
        {
            Assert.Equal(InputCloud, Assert.Single(result.PointClouds));
        }
        else
        {
            Assert.Empty(result.PointClouds);
        }

        Assert.Equal(5, result.OutputRetrievals.Count);
        Assert.All(result.OutputRetrievals, row =>
        {
            Assert.Equal(OutputRetrievalState.Retrieved, row.State);
            Assert.Null(row.DiagnosticCode);
        });
        Assert.Equal(2, completions.Count);
        Assert.All(completions, completion =>
        {
            Assert.Equal(code == 4 ? MpExecutionState.PartialSuccess : MpExecutionState.Succeeded, completion.State);
            Assert.Equal(code, completion.MpResultCode);
        });
    }

    [Fact]
    public async Task RelationshipReadHonorsCancellationBeforeDispatch()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var token = new CancellationToken(canceled: true);
        var completions = new List<MpCompletion>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetRelationshipAssociatedDataAsync(RelationshipInput, completions.Add, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, true, completions.Add, token));

        Assert.Empty(completions);
        Assert.DoesNotContain(transport.Calls, IsOperationCall);
    }

    [Fact]
    public async Task RelationshipReadPropagatesTheObserverExceptionWithoutReplay()
    {
        var transport = new FakeTransport { OperationResponse = RefusedListsReply() };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var failure = new RpcException(new Status(StatusCode.Unavailable, "observer"));

        var thrown = await Assert.ThrowsAsync<RpcException>(() =>
            client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, true, _ => throw failure));

        Assert.Same(failure, thrown);
        Assert.Single(transport.Calls, IsOperationCall);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RelationshipReadPreservesTypedRefusalWithoutFallback(bool? allowPartialResults)
    {
        const string diagnostic = "sdk-output-retrieval-failed";
        var error = new Transport.OperationError
        {
            OperationId = "relationship_operations.get_relationship_associated_data",
            Kind = Transport.OperationFailureKind.OutputRetrievalFailure,
            DiagnosticCode = diagnostic,
            ExecutionDisposition = Transport.ExecutionDisposition.Completed,
            RecoveryGuidance = Transport.RecoveryGuidance.None,
            ReplayGuidance = Transport.ReplayGuidance.DoNotReplay,
            ReplaySafety = Transport.ReplaySafety.Safe,
            MpExecution = RefusedListsReply().Execution,
        };
        foreach (var row in error.MpExecution.OutputRetrievals.Skip(2))
        {
            row.DiagnosticCode = diagnostic;
        }

        var transport = new FakeTransport
        {
            OperationFailure = new RpcException(
                new Status(StatusCode.DataLoss, "ignored"),
                new Metadata { { "briosa-operation-error-bin", error.ToByteArray() } }),
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var completions = new List<MpCompletion>();

        var failure = await Assert.ThrowsAsync<BriosaOperationException>(() => allowPartialResults is { } enabled
            ? client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, enabled, completions.Add)
            : client.GetRelationshipAssociatedDataAsync(RelationshipInput, completions.Add));

        Assert.Equal(OperationFailureKind.OutputRetrievalFailure, failure.Kind);
        Assert.Equal(diagnostic, failure.DiagnosticCode);
        Assert.Equal(ExecutionDisposition.Completed, failure.ExecutionDisposition);
        Assert.Equal(ReplayGuidance.DoNotReplay, failure.ReplayGuidance);
        Assert.Equal(2, failure.MpExecution?.MpResultCode);
        Assert.Equal(diagnostic, failure.MpExecution!.OutputRetrievals[4].DiagnosticCode);
        Assert.Empty(completions);
        Assert.Single(transport.Calls, IsOperationCall);
        Assert.Equal(allowPartialResults == true, ReadRelationshipRequest(transport).AllowPartialResults);
    }

    [Theory]
    [InlineData(2, "")]
    [InlineData(2, " ")]
    [InlineData(4, "")]
    [InlineData(4, " ")]
    public async Task RelationshipReadKeepsBlankValuesWhenAllGettersDelivered(int code, string value)
    {
        var reply = RelationshipReply();
        if (code == 4)
        {
            reply.Execution.State = Transport.MpExecutionState.PartialSuccess;
            reply.Execution.MpResultCode = code;
        }

        reply.AssociatedData.RelationshipType = value;
        reply.AssociatedData.IndividualPoints.Add(new Transport.PointName
        {
            CollectionName = "C",
            GroupName = "G",
            TargetName = value,
        });
        var transport = new FakeTransport
        {
            OperationResponse = Transport.GetRelationshipAssociatedDataResult.Parser.ParseFrom(reply.ToByteArray())
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        var strict = await client.GetRelationshipAssociatedDataAsync(RelationshipInput);
        var optedIn = await client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, true);
        Assert.Equal(value, strict.RelationshipType);
        Assert.Equal(value, Assert.Single(strict.IndividualPoints).TargetName);
        Assert.Equal(value, optedIn.RelationshipType);
        Assert.Equal(value, Assert.Single(optedIn.IndividualPoints).TargetName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RelationshipReadRejectsMalformedEvidenceEvenAfterValidCompletion(bool refused)
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var completions = new List<MpCompletion>();

        await Reject(reply => reply.AssociatedData = null);
        await Reject(reply => reply.Execution.OutputRetrievals.Clear());
        await Reject(reply => reply.Execution.OutputRetrievals.RemoveAt(4));
        await Reject(reply => reply.Execution.OutputRetrievals.Add(reply.Execution.OutputRetrievals[0]));
        await Reject(reply => reply.Execution.OutputRetrievals[3].FieldName = "point_groups");
        await Reject(reply =>
        {
            var rows = reply.Execution.OutputRetrievals;
            (rows[3], rows[4]) = (rows[4], rows[3]);
        });
        await Reject(reply => reply.Execution.OutputRetrievals[0].State = Transport.OutputRetrievalState.Failed);
        await Reject(reply => reply.Execution.OutputRetrievals[1].State = Transport.OutputRetrievalState.Unspecified);
        await Reject(reply => reply.Execution.OutputRetrievals[0].DiagnosticCode = "");
        await Reject(reply => reply.Execution.OutputRetrievals[1].DiagnosticCode = "unexpected");
        await Reject(reply => reply.Execution.OutputRetrievals[4].State = (Transport.OutputRetrievalState)99);
        await Reject(reply => reply.Execution.OutputRetrievals[2].State = Transport.OutputRetrievalState.NotAttempted);
        await Reject(reply => reply.Execution.OutputRetrievals[3].DiagnosticCode = "sdk-output-retrieval-failed");
        if (refused)
        {
            await Reject(reply => reply.AssociatedData.RelationshipType = " ");
            await Reject(reply => reply.Execution.OutputRetrievals[4].ClearDiagnosticCode());
            await Reject(reply => reply.Execution.OutputRetrievals[2] = RelationshipExecution().OutputRetrievals[2]);
            await Reject(reply => reply.AssociatedData.IndividualPoints.Clear());
            await Reject(reply => reply.AssociatedData.IndividualPoints[1].TargetName = " ");
            await Reject(reply => reply.AssociatedData.IndividualPoints[1].ClearTargetName());
            await Reject(reply => reply.AssociatedData.PointGroups.Add(Cloud()));
            await Reject(reply => reply.AssociatedData.PointClouds.Add(Cloud()));
            await Reject(reply => reply.AssociatedData.Objects.Add(Cloud()));
            await Reject(reply =>
            {
                reply.Execution.MpResultCode = 4;
                reply.Execution.State = Transport.MpExecutionState.PartialSuccess;
            });
        }

        async Task Reject(Action<Transport.GetRelationshipAssociatedDataResult> mutate)
        {
            var reply = refused ? RefusedListsReply() : RelationshipReply();
            mutate(reply);
            transport.OperationResponse = Transport.GetRelationshipAssociatedDataResult.Parser.ParseFrom(reply.ToByteArray());
            completions.Clear();
            await Assert.ThrowsAsync<BriosaProtocolException>(() =>
                client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, true, completions.Add)).ConfigureAwait(false);
            Assert.Equal(reply.Execution.MpResultCode, Assert.Single(completions).MpResultCode);
            await Assert.ThrowsAsync<BriosaProtocolException>(() =>
                client.GetRelationshipAssociatedDataAsync(RelationshipInput)).ConfigureAwait(false);
        }
    }

    [Fact]
    public async Task RelationshipReadRejectsMissingOrConflictingExecutionBeforeObservation()
    {
        var transport = new FakeTransport { FillMissingExecution = false };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var completions = new List<MpCompletion>();
        var reply = RefusedListsReply();
        transport.OperationResponse = reply;
        reply.Execution.MpResultCode = 4;
        await Assert.ThrowsAsync<BriosaProtocolException>(() =>
            client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, true, completions.Add));
        reply.Execution.ClearMpResultCode();
        await Assert.ThrowsAsync<BriosaProtocolException>(() =>
            client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, true, completions.Add));
        reply.Execution = null;
        await Assert.ThrowsAsync<BriosaProtocolException>(() =>
            client.GetRelationshipAssociatedDataWithRetrievalsAsync(RelationshipInput, true, completions.Add));
        Assert.Empty(completions);
    }

    private static bool IsOperationCall(string call) => call.StartsWith("operation:", StringComparison.Ordinal);

    private static Transport.CollectionObjectName Cloud() => new()
    {
        CollectionName = "C",
        ObjectName = "Cloud",
        ObjectType = Transport.ObjectType.Cloud,
    };

    private static Transport.GetRelationshipAssociatedDataResult RefusedListsReply()
    {
        var reply = RelationshipReply();
        foreach (var target in new[] { "P", "A", "P" })
        {
            reply.AssociatedData.IndividualPoints.Add(new Transport.PointName
            {
                CollectionName = "C",
                GroupName = "G",
                TargetName = target,
            });
        }

        foreach (var row in reply.Execution.OutputRetrievals.Skip(2))
        {
            row.State = Transport.OutputRetrievalState.Failed;
            row.DiagnosticCode = "sdk-output-getter-refused";
        }

        return Transport.GetRelationshipAssociatedDataResult.Parser.ParseFrom(reply.ToByteArray());
    }

    private static Transport.GetRelationshipAssociatedDataRequest ReadRelationshipRequest(FakeTransport transport)
    {
        Assert.Equal("briosa.RelationshipOperations", transport.LastOperationService);
        Assert.Equal("GetRelationshipAssociatedData", transport.LastOperationRpc);
        var sent = Assert.IsType<Transport.GetRelationshipAssociatedDataRequest>(transport.LastOperationRequest);
        var request = Transport.GetRelationshipAssociatedDataRequest.Parser.ParseFrom(sent.ToByteArray());
        Assert.Equal("R", request.RelationshipName.ItemName);
        return request;
    }

    private static Transport.MpExecutionDetails RelationshipExecution()
    {
        var execution = FakeTransport.SucceededExecution();
        foreach (var field in new[] { "relationship_type", "individual_points", "point_groups", "point_clouds", "objects" })
        {
            execution.OutputRetrievals.Add(new Transport.OutputRetrievalDetails
            {
                FieldName = field,
                State = Transport.OutputRetrievalState.Retrieved,
            });
        }

        return execution;
    }

    private static Transport.GetRelationshipAssociatedDataResult RelationshipReply() => new()
    {
        AssociatedData = new Transport.RelationshipAssociatedData { RelationshipType = "Plane" },
        Execution = RelationshipExecution(),
    };
}
