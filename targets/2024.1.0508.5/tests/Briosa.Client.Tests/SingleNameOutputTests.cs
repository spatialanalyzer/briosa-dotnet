#pragma warning disable CA2007 // Tests dispose their session on the xUnit context.

using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed class SingleNameOutputTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task SuccessfulAndPartialResultsKeepTheReturnedType(int code)
    {
        await using var session = await PeerSession.StartAsync();
        var observed = new List<MpCompletion>();
        var execution = Execution("value", code);
        var value = new Transport.CollectionObjectName
        {
            CollectionName = "Returned",
            ObjectName = "Actual",
            ObjectType = Transport.ObjectType.Any,
        };
        session.Peer.Reply = new PeerReply
        {
            Message = new Transport.GetCollectionObjectNameVariableResult { Value = value, Execution = execution },
        };
        var reference = await session.Client.GetCollectionObjectNameVariableAsync("Variable", observed.Add);
        Assert.Equal(("Returned", "Actual", ObjectType.Any), (reference.CollectionName, reference.ObjectName, reference.ObjectType));
        Assert.Equal(code, Assert.Single(observed).MpResultCode);
        Assert.Single(session.Peer.Operations);
    }

    [Theory]
    [InlineData("absent")]
    [InlineData("collection")]
    [InlineData("name")]
    [InlineData("zero")]
    [InlineData("unknown")]
    [InlineData("wrong-row")]
    [InlineData("failed-row")]
    [InlineData("dirty-row")]
    [InlineData("missing-row")]
    [InlineData("duplicate-row")]
    [InlineData("extra-row")]
    public async Task AVariableValueRequiresAnExplicitTypeAndItsOwnCleanRow(string fault)
    {
        await using var session = await PeerSession.StartAsync();
        var observed = new List<MpCompletion>();
        var value = new Transport.CollectionObjectName
        {
            CollectionName = "A",
            ObjectName = "B",
            ObjectType = Transport.ObjectType.Plane,
        };
        var execution = Execution("value", 4);
        var result = new Transport.GetCollectionObjectNameVariableResult { Value = value, Execution = execution };
        var rows = execution.OutputRetrievals;
        switch (fault)
        {
            case "absent": result.Value = null; break;
            case "collection": value.CollectionName = " "; break;
            case "name": value.ObjectName = ""; break;
            case "zero": value.ObjectType = Transport.ObjectType.Unspecified; break;
            case "unknown": value.ObjectType = (Transport.ObjectType)9999; break;
            case "wrong-row": rows[0].FieldName = "other"; break;
            case "failed-row": rows[0].State = Transport.OutputRetrievalState.Failed; break;
            case "dirty-row": rows[0].DiagnosticCode = ""; break;
            case "missing-row": rows.Clear(); break;
            case "duplicate-row": rows.Add(rows[0].Clone()); break;
            case "extra-row": rows.Add(Row("value.object_type")); break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }

        session.Peer.Reply = new PeerReply { Message = result };
        await Assert.ThrowsAsync<BriosaProtocolException>(
            () => session.Client.GetCollectionObjectNameVariableAsync("V", observed.Add));
        Assert.Equal(4, Assert.Single(observed).MpResultCode);
        Assert.Single(session.Peer.Operations);
    }

    [Theory]
    [InlineData("missing-type")]
    [InlineData("wrong-row")]
    [InlineData("blank-name")]
    [InlineData("absent")]
    [InlineData("valid")]
    [InlineData("any")]
    [InlineData("missing-instrument")]
    public async Task EventAndTrappingReadsKeepTheItemIdentity(string variant)
    {
        await using var session = await PeerSession.StartAsync();
        var input = new CollectionItemName { CollectionName = "A", ItemName = "Name" };
        var observed = new List<MpCompletion>();
        var item = new Transport.CollectionItemName
        {
            CollectionName = "B",
            ItemName = variant == "blank-name" ? "\t" : "Selected",
            ItemType = variant == "any" ? Transport.ItemType.Any : Transport.ItemType.Event,
        };
        if (variant == "missing-type") item.ClearItemType();
        var expected = variant == "any" ? ItemType.Any : ItemType.Event;
        session.Peer.Reply = new PeerReply
        {
            Message = new Transport.GetIthEventFromEventRefListResult
            {
                ResultantItem = variant == "absent" ? null : item,
                Execution = Execution(variant == "wrong-row" ? "other" : "resultant_item", 2),
            },
        };
        var first = session.Client.GetIthEventFromEventRefListAsync([input], onMpCompletion: observed.Add);
        if (variant is "valid" or "any" or "missing-instrument")
        {
            Assert.Equal(expected, (await first).ItemType);
        }
        else
        {
            await Assert.ThrowsAsync<BriosaProtocolException>(() => first);
        }

        var details = Execution("status.active", 4);
        details.OutputRetrievals.Add(Row(variant == "wrong-row" ? "focused_item" : "status.focused_item"));
        details.OutputRetrievals.Add(Row("status.instrument"));
        session.Peer.Reply = new PeerReply
        {
            Message = new Transport.GetCurrentTrappingStatusResult
            {
                Status = new Transport.CurrentTrappingStatus
                {
                    Active = true,
                    FocusedItem = variant == "absent" ? null : item,
                    Instrument = variant == "missing-instrument"
                        ? null
                        : new Transport.CollectionInstrumentId { CollectionName = "B", InstrumentId = 1 },
                },
                Execution = details,
            },
        };
        var second = session.Instruments.GetCurrentTrappingStatusAsync(observed.Add);
        if (variant is "valid" or "any")
        {
            var status = await second;
            Assert.Equal(expected, status.FocusedItem?.ItemType);
            Assert.NotNull(status.Instrument);
            Assert.Equal(1, status.Instrument.InstrumentId);
        }
        else
        {
            await Assert.ThrowsAsync<BriosaProtocolException>(() => second);
        }

        Assert.Equal([2, 4], observed.Select(completion => completion.MpResultCode));
        Assert.Equal(2, session.Peer.Operations.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnyFiltersTheSelectionButCannotIdentifyTheResult(bool concrete)
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = new PeerReply
        {
            Message = new Transport.MakeCollectionObjectNameRuntimeSelectResult
            {
                ResultantCollectionObjectName = new Transport.CollectionObjectName
                {
                    CollectionName = "A",
                    ObjectName = "Selected",
                    ObjectType = concrete ? Transport.ObjectType.Plane : Transport.ObjectType.Any,
                },
                Execution = Execution("resultant_collection_object_name", 2),
            },
        };
        var observed = new List<MpCompletion>();
        var pending = session.Client.ConstructionOperations.MakeCollectionObjectNameRuntimeSelectAsync(
            ObjectType.Any, onMpCompletion: observed.Add);
        if (concrete)
        {
            var selected = await pending;
            Assert.Equal(("A", "Selected", ObjectType.Plane), (selected.CollectionName, selected.ObjectName, selected.ObjectType));
        }
        else
        {
            await Assert.ThrowsAsync<BriosaProtocolException>(() => pending);
        }

        Assert.Equal(2, Assert.Single(observed).MpResultCode);
        var call = Assert.Single(session.Peer.Operations);
        var sent = Transport.MakeCollectionObjectNameRuntimeSelectRequest.Parser.ParseFrom(call.Message);
        Assert.Equal(Transport.ObjectType.Any, sent.ObjectType);
    }

    [Fact]
    public async Task AConcreteObjectCannotBeAny()
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = new PeerReply
        {
            Message = new Transport.GetObjectReportingFrameResult
            {
                ReportingFrame = new Transport.CollectionObjectName
                {
                    CollectionName = "A",
                    ObjectName = "B",
                    ObjectType = Transport.ObjectType.Any,
                },
                Execution = Execution("reporting_frame", 2),
            },
        };
        var observed = new List<MpCompletion>();
        await Assert.ThrowsAsync<BriosaProtocolException>(() => session.Client.GetObjectReportingFrameAsync(
            new CollectionObjectName { CollectionName = "A", ObjectName = "P", ObjectType = ObjectType.Plane },
            observed.Add));
        Assert.Equal(2, Assert.Single(observed).MpResultCode);
        Assert.Single(session.Peer.Operations);
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("second-name")]
    [InlineData("duplicate")]
    [InlineData("dirty-scalar")]
    public async Task PipeNamesAndTheirSiblingRowsAreCheckedIndependently(string change)
    {
        await using var session = await PeerSession.StartAsync();
        var execution = Execution("pipe_2_object_name", 4);
        foreach (var name in new[]
        {
            "pipe_2_inner_diameter", "pipe_2_outer_diameter", "pipe_2_cut_begin", "pipe_2_cut_end",
            "pipe_1_object_name", "pipe_1_inner_diameter", "pipe_1_outer_diameter", "pipe_1_cut_begin", "pipe_1_cut_end",
        })
        {
            execution.OutputRetrievals.Add(Row(name));
        }

        var result = new Transport.GetPipeRelationshipPropertiesResult
        {
            Pipe1ObjectName = new() { CollectionName = "A", ObjectName = "Inlet", ObjectType = Transport.ObjectType.Cylinder },
            Pipe1InnerDiameter = 1,
            Pipe1OuterDiameter = 2,
            Pipe1CutBegin = 3,
            Pipe1CutEnd = 4,
            Pipe2ObjectName = new() { CollectionName = "B", ObjectName = "Outlet", ObjectType = Transport.ObjectType.Cylinder },
            Pipe2InnerDiameter = 5,
            Pipe2OuterDiameter = 6,
            Pipe2CutBegin = 7,
            Pipe2CutEnd = 8,
            Execution = execution,
        };
        switch (change)
        {
            case "second-name": result.Pipe2ObjectName.ObjectType = Transport.ObjectType.Any; break;
            case "duplicate": execution.OutputRetrievals[0].FieldName = "pipe_1_object_name"; break;
            case "dirty-scalar": execution.OutputRetrievals[9].DiagnosticCode = "sdk-output-getter-rejected"; break;
        }

        session.Peer.Reply = new PeerReply { Message = result };
        var observed = new List<MpCompletion>();
        var pending = session.Client.GetPipeRelationshipPropertiesAsync(
            new CollectionItemName { CollectionName = "Source", ItemName = "Pipe relationship", ItemType = ItemType.Relationship },
            observed.Add);
        if (change == "valid")
        {
            var pair = await pending;
            Assert.Equal(("A", "Inlet", ObjectType.Cylinder),
                (pair.Pipe1ObjectName.CollectionName, pair.Pipe1ObjectName.ObjectName, pair.Pipe1ObjectName.ObjectType));
            Assert.Equal(("B", "Outlet", ObjectType.Cylinder),
                (pair.Pipe2ObjectName.CollectionName, pair.Pipe2ObjectName.ObjectName, pair.Pipe2ObjectName.ObjectType));
            Assert.Equal(8d, pair.Pipe2CutEnd);
        }
        else
        {
            await Assert.ThrowsAsync<BriosaProtocolException>(() => pending);
        }

        Assert.Equal(4, Assert.Single(observed).MpResultCode);
        Assert.Single(session.Peer.Operations);
    }

    private static Transport.OutputRetrievalDetails Row(string field) =>
        new() { FieldName = field, State = Transport.OutputRetrievalState.Retrieved };

    private static Transport.MpExecutionDetails Execution(string field, int code) => new()
    {
        State = code == 4 ? Transport.MpExecutionState.PartialSuccess : Transport.MpExecutionState.Succeeded,
        MpResultCode = code,
        OutputRetrievals = { Row(field) },
    };
}
