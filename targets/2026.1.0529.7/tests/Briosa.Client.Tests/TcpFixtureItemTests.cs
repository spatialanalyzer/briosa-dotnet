#pragma warning disable CA2007 // Tests dispose their session on the xUnit context.

using System.Reflection;
using Google.Protobuf;
using Grpc.Core;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

/// <summary>
/// The four TCP fixture methods carry an item reference over the real gRPC
/// transport (contract 4.1). A loopback peer reads the bytes they send.
/// </summary>
public sealed class TcpFixtureItemTests
{
    private const string ItemRow = "resulting_tcp_fixture_item";

    private static readonly CollectionItemName Requested = new()
    {
        CollectionName = "Parts",
        ItemName = "Fixture",
        ItemType = ItemType.TcpFixture,
    };

    // Written by hand: "Parts" as field 1, "Fixture" as field 2, 40 as field 3.
    private static readonly byte[] RequestedBytes =
        [10, 5, 80, 97, 114, 116, 115, 18, 7, 70, 105, 120, 116, 117, 114, 101, 24, 40];

    private static readonly string[] Consumers =
        ["AddNominalPointToTcpFixture", "CalculateTcpFixtureUncertainties",
            "GetLastSolvedTcpFixtureUncertaintyCovarianceMatrix"];

    public static TheoryData<string> Methods() => new()
    {
        "ConstructTcpFixture",
        "AddNominalPointToTcpFixture",
        "CalculateTcpFixtureUncertainties",
        "GetLastSolvedTcpFixtureUncertaintyCovarianceMatrix",
    };

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task TheConstructedItemIsReturnedAndAcceptedByEachMethod(int code)
    {
        await using var session = await PeerSession.StartAsync();
        var completions = new List<MpCompletion>();
        session.Peer.Reply = Success("ConstructTcpFixture", code);

        var fixture = await session.Instruments.ConstructTcpFixtureAsync(Requested, 0.25, true, completions.Add);

        // The returned reference, not an echo of the requested one.
        Assert.Equal(
            new CollectionItemName { CollectionName = "Output", ItemName = "New", ItemType = ItemType.TcpFixture },
            fixture);
        Assert.Equal(code, Assert.Single(completions).MpResultCode);
        var construct = Assert.Single(session.Peer.Operations);
        Assert.Equal("/briosa.InstrumentOperations/ConstructTcpFixture", construct.Path);
        Assert.Equal([2, 3, 4], construct.FieldNumbers().Order());
        var constructed = Transport.ConstructTcpFixtureRequest.Parser.ParseFrom(construct.Message);
        Assert.Equal(RequestedBytes, constructed.RequestedTcpFixtureItem.ToByteArray());
        Assert.Equal(0.25, constructed.PointMatchThreshold);
        Assert.True(constructed.ReplaceExistingTcpFixture);

        session.Peer.Reply = Success("AddNominalPointToTcpFixture");
        await session.Instruments.AddNominalPointToTcpFixtureAsync(fixture, "P1", new Vector(1, 2, 3), varXx: 0.5);
        Assert.Equal([2, 3, 4, 5, 6, 7, 8, 9, 10], session.Peer.Operations[1].FieldNumbers().Order());
        var add = Transport.AddNominalPointToTcpFixtureRequest.Parser.ParseFrom(session.Peer.Operations[1].Message);
        Assert.Equal(("P1", 3d, 0.5), (add.NominalPointName, add.NominalPointLocation.Z, add.VarXx));

        session.Peer.Reply = Success("CalculateTcpFixtureUncertainties");
        var uncertainties = await session.Instruments.CalculateTcpFixtureUncertaintiesAsync(
            fixture, [Measurement], Transform.Identity);
        Assert.Equal([2, 3, 4], session.Peer.Operations[2].FieldNumbers().Order());
        var calculate = Transport.CalculateTcpFixtureUncertaintiesRequest.Parser.ParseFrom(
            session.Peer.Operations[2].Message);
        Assert.Equal("T1", Assert.Single(calculate.TcpMeasurements).TargetName);
        Assert.Equal(16, calculate.TcpInWorking.Values.Count);
        Assert.Equal(0.75, uncertainties.RmsError);

        session.Peer.Reply = Success("GetLastSolvedTcpFixtureUncertaintyCovarianceMatrix");
        var covariance = await session.Instruments.GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixAsync(fixture);
        Assert.Equal([2], session.Peer.Operations[3].FieldNumbers());
        var read = Transport.GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixRequest.Parser.ParseFrom(
            session.Peer.Operations[3].Message);
        Assert.Equal([6d, 6d, 6d, 6d, 6d, 6d], covariance.Row6.Values);

        // What construct returned is exactly what each later call sent.
        var returned = Item("Output", "New", Transport.ItemType.TcpFixture);
        Assert.Equal(40, (int)returned.ItemType);
        Assert.All(new[] { add.TcpFixtureItem, calculate.TcpFixtureItem, read.TcpFixtureItem },
            item => Assert.Equal(returned.ToByteArray(), item.ToByteArray()));
        Assert.Equal(4, session.Peer.Operations.Count);
    }

    // Object and item types share names but not numbers: Plane is object 17 and
    // item 26, and item 17 is Ellipse.
    [Fact]
    public async Task ItemTypesKeepTheirOwnNumbersInBothDirections()
    {
        Assert.Equal((17, 26), ((int)Transport.ObjectType.Plane, (int)Transport.ItemType.Plane));
        Assert.Equal(17, (int)Transport.ItemType.Ellipse);
        await using var session = await PeerSession.StartAsync();
        foreach (var type in Enum.GetValues<ItemType>())
        {
            var wireType = Enum.Parse<Transport.ItemType>(type.ToString());
            session.Peer.Reply = Construct(reply => reply.ResultingTcpFixtureItem.ItemType = wireType);

            var fixture = await session.Instruments.ConstructTcpFixtureAsync(Requested with { ItemType = type });

            Assert.Equal(type, fixture.ItemType);
            foreach (var method in Consumers)
            {
                session.Peer.Reply = Success(method);
                await InvokeAsync(session, method, fixture);
            }

            Assert.All(session.Peer.Operations.TakeLast(4), call => Assert.Equal(wireType, SentItem(call).ItemType));
        }
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task AnOmittedItemTypeIsLeftOutForTheServerToReadAsAny(string method)
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = Success(method);

        await InvokeAsync(session, method, Requested with { ItemType = null });

        var item = SentItem(Assert.Single(session.Peer.Operations));
        Assert.False(item.HasItemType);
        Assert.Equal(RequestedBytes[..^2], item.ToByteArray());
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task AnUndefinedItemTypeIsRefusedBeforeSending(string method)
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = Success(method);

        foreach (var type in new[] { 0, -1, 43, 791 })
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => InvokeAsync(session, method, Requested with { ItemType = (ItemType)type }));
        }

        Assert.Empty(session.Peer.Operations);
    }

    public static TheoryData<string, string> InvalidResults() => new()
    {
        { "legacy", "tcp-fixture-object-result-unexpected" },
        { "both", "tcp-fixture-object-result-unexpected" },
        { "neither", "required-output-missing:resulting_tcp_fixture_item" },
        { "no-type", "tcp-fixture-item-incomplete" },
        { "unspecified-type", "unknown-enum-value:item_type" },
        { "undefined-type", "unknown-enum-value:item_type" },
        { "no-collection", "required-domain-field-missing:collection_name" },
        { "no-name", "required-domain-field-missing:item_name" },
        { "blank-collection", "tcp-fixture-item-incomplete" },
        { "blank-name", "tcp-fixture-item-incomplete" },
        { "no-row", "tcp-fixture-outputs-invalid" },
        { "legacy-row", "tcp-fixture-outputs-invalid" },
        { "failed-row", "tcp-fixture-outputs-invalid" },
        { "diagnostic-row", "tcp-fixture-outputs-invalid" },
        { "extra-row", "tcp-fixture-outputs-invalid" },
    };

    // The step has completed, so the observer still runs, and nothing is repeated.
    [Theory]
    [MemberData(nameof(InvalidResults))]
    public async Task AnInvalidResultIsRejectedAfterCompletionWithoutReplay(string defect, string expected)
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = Construct(reply => Damage(reply, defect));
        var completions = new List<MpCompletion>();

        var failure = await Assert.ThrowsAsync<BriosaProtocolException>(
            () => session.Instruments.ConstructTcpFixtureAsync(Requested, onMpCompletion: completions.Add));

        Assert.Equal(expected, failure.DiagnosticCode);
        var completion = Assert.Single(completions);
        Assert.Equal((MpExecutionState.Succeeded, 2), (completion.State, completion.MpResultCode));
        Assert.Single(session.Peer.Operations);
    }

    [Theory]
    [InlineData(2, MpExecutionState.Succeeded)]
    [InlineData(4, MpExecutionState.PartialSuccess)]
    public async Task ACompletedConstructionFailureReportsTheStepOnTheExceptionOnly(int code, MpExecutionState state)
    {
        await using var session = await PeerSession.StartAsync();
        const string diagnostic = "sdk-output-collection-item-type-omitted";
        var execution = Execution(code);
        execution.OutputRetrievals.Add(new Transport.OutputRetrievalDetails
        {
            FieldName = ItemRow,
            State = Transport.OutputRetrievalState.Failed,
            DiagnosticCode = diagnostic,
        });
        session.Peer.Reply = new PeerReply
        {
            Status = StatusCode.DataLoss,
            Error = new Transport.OperationError
            {
                OperationId = "instrument_operations.construct_tcp_fixture",
                Kind = Transport.OperationFailureKind.OutputRetrievalFailure,
                DiagnosticCode = diagnostic,
                ExecutionDisposition = Transport.ExecutionDisposition.Completed,
                RecoveryGuidance = Transport.RecoveryGuidance.None,
                ReplayGuidance = Transport.ReplayGuidance.DoNotReplay,
                ReplaySafety = Transport.ReplaySafety.Unsafe,
                MpExecution = execution,
            },
        };
        var completions = new List<MpCompletion>();

        var error = await Assert.ThrowsAsync<BriosaOperationException>(
            () => session.Instruments.ConstructTcpFixtureAsync(Requested, onMpCompletion: completions.Add));

        Assert.Empty(completions);
        Assert.Single(session.Peer.Operations);
        Assert.Equal(ExecutionDisposition.Completed, error.ExecutionDisposition);
        Assert.Equal(ReplayGuidance.DoNotReplay, error.ReplayGuidance);
        Assert.Equal(ReplaySafety.Unsafe, error.ReplaySafety);
        var reported = Assert.IsType<MpExecutionDetails>(error.MpExecution);
        Assert.Equal(state, reported.State);
        Assert.Equal(code, reported.MpResultCode);
        var row = Assert.Single(reported.OutputRetrievals);
        Assert.Equal(ItemRow, row.FieldName);
        Assert.Equal(OutputRetrievalState.Failed, row.State);
        Assert.Equal(diagnostic, row.DiagnosticCode);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task ATypedFailureKeepsItsOutcomeWithoutReplay(string method)
    {
        foreach (var (kind, disposition, replay) in new[]
        {
            (Transport.OperationFailureKind.OutputRetrievalFailure, Transport.ExecutionDisposition.Completed,
                Transport.ReplayGuidance.DoNotReplay),
            (Transport.OperationFailureKind.WorkerFailure, Transport.ExecutionDisposition.StartedOutcomeUnknown,
                Transport.ReplayGuidance.ReconcileBeforeReplay),
        })
        {
            await using var session = await PeerSession.StartAsync();
            session.Peer.Reply = new PeerReply
            {
                Status = StatusCode.DataLoss,
                Error = new Transport.OperationError
                {
                    OperationId = "instrument_operations.tcp_fixture",
                    Kind = kind,
                    DiagnosticCode = "peer-failure",
                    ExecutionDisposition = disposition,
                    RecoveryGuidance = Transport.RecoveryGuidance.None,
                    ReplayGuidance = replay,
                    ReplaySafety = Transport.ReplaySafety.Unsafe,
                },
            };

            var failure = await Assert.ThrowsAsync<BriosaOperationException>(
                () => InvokeAsync(session, method, Requested));

            Assert.Equal(kind.ToString(), failure.Kind.ToString());
            Assert.Equal(disposition.ToString(), failure.ExecutionDisposition.ToString());
            Assert.Equal(replay.ToString(), failure.ReplayGuidance.ToString());
            Assert.Equal(ReplaySafety.Unsafe, failure.ReplaySafety);
            Assert.Single(session.Peer.Operations);
        }
    }

    // A lost reply leaves the outcome unknown. The client reports it and stops.
    [Theory]
    [MemberData(nameof(Methods))]
    public async Task ALostReplyIsNotReplayed(string method)
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = new PeerReply { LoseConnection = true };

        await Assert.ThrowsAsync<BriosaTransportException>(() => InvokeAsync(session, method, Requested));

        Assert.Single(session.Peer.Operations);
    }

    [Theory]
    [InlineData(3u, 1u)]
    [InlineData(4u, 0u)]
    [InlineData(5u, 1u)]
    public async Task AnIncompatibleRunningServerIsRefusedAtDiscovery(uint major, uint revision)
    {
        await using var peer = await PortableGrpcPeer.StartAsync(major, revision);
        await using var client = PeerSession.CreateClient(peer);

        var failure = await Assert.ThrowsAsync<BriosaCompatibilityException>(
            () => client.StartAsync(PeerSession.Options));

        Assert.Equal("server-contract-incompatible", failure.DiagnosticCode);
        Assert.Equal(["/briosa.DiscoveryService/GetServerInfo", "/briosa.DiscoveryService/ListCapabilities"], peer.Paths);
    }

    [Theory]
    [InlineData("ConstructTcpFixture", "requestedTcpFixture")]
    [InlineData("AddNominalPointToTcpFixture", "tcpFixture")]
    [InlineData("CalculateTcpFixtureUncertainties", "tcpFixture")]
    [InlineData("GetLastSolvedTcpFixtureUncertaintyCovarianceMatrix", "tcpFixture")]
    public void OnlyTheItemReferenceIsPublic(string method, string parameter)
    {
        var declared = Assert.Single(
            typeof(BriosaInstrumentOperations).GetMethods(BindingFlags.Public | BindingFlags.Instance),
            item => item.Name.StartsWith(method, StringComparison.Ordinal));
        var first = declared.GetParameters()[0];
        Assert.Equal((method + "Async", parameter), (declared.Name, first.Name));
        Assert.Equal(typeof(CollectionItemName), first.ParameterType);
        if (method == "ConstructTcpFixture")
        {
            Assert.Equal(typeof(Task<CollectionItemName>), declared.ReturnType);
        }
    }

    private static PointName Measurement => new() { CollectionName = "Parts", GroupName = "G", TargetName = "T1" };

    private static Transport.CollectionItemName Item(string collection, string name, Transport.ItemType type) =>
        new() { CollectionName = collection, ItemName = name, ItemType = type };

    private static Transport.MpExecutionDetails Execution(int code = 2) => new()
    {
        State = code == 4 ? Transport.MpExecutionState.PartialSuccess : Transport.MpExecutionState.Succeeded,
        MpResultCode = code,
    };

    private static PeerReply Construct(Action<Transport.ConstructTcpFixtureResult>? change = null, int code = 2)
    {
        var reply = new Transport.ConstructTcpFixtureResult
        {
            ResultingTcpFixtureItem = Item("Output", "New", Transport.ItemType.TcpFixture),
            Execution = Execution(code),
        };
        reply.Execution.OutputRetrievals.Add(Row(ItemRow));
        change?.Invoke(reply);
        return new PeerReply { Message = reply };
    }

    private static Transport.OutputRetrievalDetails Row(string field) =>
        new() { FieldName = field, State = Transport.OutputRetrievalState.Retrieved };

    private static Transport.DoubleVector6 Six(double value) =>
        new() { Values = { Enumerable.Repeat(value, 6) } };

    private static PeerReply Success(string method, int code = 2) => method switch
    {
        "ConstructTcpFixture" => Construct(code: code),
        "AddNominalPointToTcpFixture" => new PeerReply
        {
            Message = new Transport.AddNominalPointToTcpFixtureResult { Execution = Execution() },
        },
        "CalculateTcpFixtureUncertainties" => new PeerReply
        {
            Message = new Transport.CalculateTcpFixtureUncertaintiesResult
            {
                Uncertainties = new Transport.TcpFixtureUncertainties
                {
                    SolutionValid = true,
                    RefinedTcpInWorking = new Transport.Transform { Values = { Transform.Identity.Values } },
                    UncertaintiesInTcpFixtureFrame = Six(1),
                    UncertaintiesInWorkingFrame = Six(2),
                    RmsError = 0.75,
                },
                Execution = Execution(),
            },
        },
        "GetLastSolvedTcpFixtureUncertaintyCovarianceMatrix" => new PeerReply
        {
            Message = new Transport.GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixResult
            {
                CovarianceMatrix = new Transport.UncertaintyCovarianceMatrix
                {
                    Row1 = Six(1),
                    Row2 = Six(2),
                    Row3 = Six(3),
                    Row4 = Six(4),
                    Row5 = Six(5),
                    Row6 = Six(6),
                },
                Execution = Execution(),
            },
        },
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
    };

    private static void Damage(Transport.ConstructTcpFixtureResult reply, string defect)
    {
        var item = reply.ResultingTcpFixtureItem;
        var rows = reply.Execution.OutputRetrievals;
        var legacy = new Transport.CollectionObjectName
        {
            CollectionName = "Output",
            ObjectName = "New",
            ObjectType = Transport.ObjectType.Plane,
        };
        switch (defect)
        {
            case "legacy":
                reply.ResultingTcpFixtureItem = null;
                reply.ResultingTcpFixture = legacy;
                rows[0].FieldName = "resulting_tcp_fixture";
                break;
            case "both": reply.ResultingTcpFixture = legacy; break;
            case "neither": reply.ResultingTcpFixtureItem = null; break;
            case "no-type": item.ClearItemType(); break;
            case "unspecified-type": item.ItemType = Transport.ItemType.Unspecified; break;
            case "undefined-type": item.ItemType = (Transport.ItemType)791; break;
            case "no-collection": item.ClearCollectionName(); break;
            case "no-name": item.ClearItemName(); break;
            case "blank-collection": item.CollectionName = " "; break;
            case "blank-name": item.ItemName = ""; break;
            case "no-row": rows.Clear(); break;
            case "legacy-row": rows[0].FieldName = "resulting_tcp_fixture"; break;
            case "failed-row": rows[0].State = Transport.OutputRetrievalState.Failed; break;
            case "diagnostic-row": rows[0].DiagnosticCode = "unexpected"; break;
            case "extra-row": rows.Add(Row("resulting_tcp_fixture")); break;
            default: throw new ArgumentOutOfRangeException(nameof(defect));
        }
    }

    // Also proves that the object encoding is absent from each request.
    private static Transport.CollectionItemName SentItem(PeerCall call)
    {
        Assert.DoesNotContain(1, call.FieldNumbers());
        return call.Path.Split('/')[^1] switch
        {
            "ConstructTcpFixture" =>
                Transport.ConstructTcpFixtureRequest.Parser.ParseFrom(call.Message).RequestedTcpFixtureItem,
            "AddNominalPointToTcpFixture" =>
                Transport.AddNominalPointToTcpFixtureRequest.Parser.ParseFrom(call.Message).TcpFixtureItem,
            "CalculateTcpFixtureUncertainties" =>
                Transport.CalculateTcpFixtureUncertaintiesRequest.Parser.ParseFrom(call.Message).TcpFixtureItem,
            _ => Transport.GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixRequest.Parser
                .ParseFrom(call.Message).TcpFixtureItem,
        };
    }

    private static Task InvokeAsync(PeerSession session, string method, CollectionItemName fixture) => method switch
    {
        "ConstructTcpFixture" => session.Instruments.ConstructTcpFixtureAsync(fixture),
        "AddNominalPointToTcpFixture" =>
            session.Instruments.AddNominalPointToTcpFixtureAsync(fixture, "P1", new Vector(1, 2, 3)),
        "CalculateTcpFixtureUncertainties" =>
            session.Instruments.CalculateTcpFixtureUncertaintiesAsync(fixture, [Measurement], Transform.Identity),
        "GetLastSolvedTcpFixtureUncertaintyCovarianceMatrix" =>
            session.Instruments.GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixAsync(fixture),
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
    };
}
