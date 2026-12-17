#pragma warning disable CA2007 // Tests dispose their session on the xUnit context.

using System.Reflection;
using System.Text;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Grpc.Core;
using Transport = Briosa.Client.Transport;
using WireItem = Briosa.Client.Transport.CollectionItemName;

namespace Briosa.Client.Tests;

/// <summary>
/// The 91 inputs on 86 methods that contract 4.1 reads as items. Each test calls
/// the public method over the real gRPC transport and reads the bytes a loopback
/// peer receives. The tags, type numbers and requests are written by hand.
/// </summary>
public sealed partial class ItemReferenceInputTests
{
    // Method, parameter, 4.0 object tag, 4.1 item tag, item type number.
    // Inputs of one method are in parameter order.
    private static readonly (string Rpc, string Parameter, int ObjectTag, int ItemTag, int Type)[] Reviewed =
    [
        ("DeleteDimension", "dimensionName", 1, 2, 16),
        ("GetDimensionValue", "dimensionName", 1, 2, 16),
        ("DeleteEvent", "eventName", 1, 2, 18),
        ("RenameEvent", "originalEventName", 1, 4, 18),
        ("RenameEvent", "newEventName", 2, 5, 18),
        ("DeleteScaleBar", "scaleBarName", 1, 2, 34),
        ("GetScaleBarStats", "scaleBarName", 1, 2, 34),

        ("AddCalibrationApplianceNode", "calibrationApplianceNodeToAdd", 1, 2, 5),
        ("DeleteCalibrationApplianceNode", "calibrationApplianceNodeToDelete", 1, 2, 5),
        ("ClearCalibrationApplianceNodeTrapManagerRequests", "calibrationApplianceNode", 1, 2, 5),
        ("ConnectDisconnectCalibrationApplianceNode", "calibrationApplianceNode", 1, 3, 5),
        ("EnableDisableCalibrationApplianceNodeInstrumentAutoPoint", "calibrationApplianceNode", 1, 3, 5),
        ("EnableDisableCalibrationApplianceNodeTrapManager", "calibrationApplianceNode", 1, 3, 5),
        ("GetCalibrationApplianceNodeIntegerValue", "calibrationApplianceNode", 1, 3, 5),
        ("GetCalibrationApplianceNodeRealValue", "calibrationApplianceNode", 1, 3, 5),
        ("GetCalibrationApplianceNodeStatus", "calibrationApplianceNode", 1, 2, 5),
        ("SetCalibrationApplianceNodeCalibrationApplianceIpAddress", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeDisplayRobot", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeInstrument", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeInstrumentDwellTime", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeIntegerValue", "calibrationApplianceNode", 1, 4, 5),
        ("SetCalibrationApplianceNodeMeasurementFrame", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeMeasurementOffsetTransform", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeMeasurementPointGroup", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeMeasurementProfile", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeMeasurementTarget", "calibrationApplianceNode", 1, 3, 5),
        ("SetCalibrationApplianceNodeRealValue", "calibrationApplianceNode", 1, 4, 5),
        ("SetCalibrationApplianceNodeTrappingNodeId", "calibrationApplianceNode", 1, 3, 5),
        ("SkipCalibrationApplianceNodeMeasurement", "calibrationApplianceNode", 1, 2, 5),
        ("UpdateCalibrationApplianceNodeDisplayRobotJoints", "calibrationApplianceNode", 1, 3, 5),

        ("LocateInstrumentBestFitNominalGeometry", "geometryRelationships", 2, 16, 30),
        ("AddItemToSaReportAtLocation", "reportName", 1, 7, 32),
        ("AddItemToSaReportAtLocation", "itemName", 2, 8, 18),
        ("AppendItemsToSaReport", "reportName", 1, 5, 32),
        ("AppendItemsToSaReport", "itemsToReport", 2, 6, 18),
        ("CombineSaReports", "outputSaReportName", 2, 4, 32),
        ("DeleteChart", "chartName", 1, 2, 7),
        ("DeleteSaReport", "reportName", 1, 2, 32),
        ("DeleteSaReportTemplate", "reportTemplateName", 1, 2, 33),
        ("GenerateUpdateTemplatedReport", "reportTemplate", 1, 2, 33),
        ("MakeNewSaReport", "newSaReportName", 1, 3, 32),
        ("MakeNewSaReport", "saReportTemplate", 2, 4, 33),
        ("OutputSaReportToExcel", "reportName", 1, 4, 32),
        ("OutputSaReportToPdf", "reportName", 1, 4, 32),
        ("QuickReport", "itemName", 1, 4, 18),
        ("SetRelationshipReportOptions", "relationshipName", 1, 3, 30),
        ("ShowHideRelationshipWatch", "relationshipName", 1, 8, 30),
        ("ShowHideRelationshipWatch", "relationshipWatchWindowProperties", 3, 9, 39),

        ("GeomRelationshipReuseIgnoredInputPoints", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipAutoVectors", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipCardinalPoints", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipCriteria", "relationshipName", 1, 3, 30),
        ("GetGeomRelationshipMeasuredAvgPoint", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipMeasuredGeometry", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipNominalAvgPoint", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipNominalGeometry", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipPointList", "relationshipName", 1, 2, 30),
        ("GetGeomRelationshipProjectionPlane", "relationshipName", 1, 2, 30),
        ("GetPipeRelationshipCutStatus", "relationshipName", 1, 2, 30),
        ("GetPipeRelationshipProperties", "relationshipName", 1, 2, 30),
        ("GetPipeRelationshipWeights", "relationshipName", 1, 2, 30),
        ("GetRelationshipProjectionOptions", "relationshipName", 1, 2, 30),
        ("GetRelationshipReportingFrame", "relationshipName", 1, 2, 30),
        ("GetRelationshipSubSamplingOptions", "relationshipName", 1, 2, 30),
        ("GetRelationshipToleranceScalarType", "relationshipName", 1, 2, 30),
        ("GetRelationshipToleranceVectorType", "relationshipName", 1, 2, 30),
        ("GetRelationshipType", "relationshipName", 1, 2, 30),
        ("GetRelationshipWeighting", "relationshipName", 1, 2, 30),
        ("MakePipeFittingRelationship", "relationshipName", 1, 4, 30),
        ("MakePipeRelationshipCut", "relationshipName", 1, 8, 30),
        ("PipeRelationshipForceCutToFrame", "relationshipName", 1, 6, 30),
        ("SetGeomRelationshipAutoVectorsNominalAvn", "relationshipName", 1, 6, 30),
        ("SetGeomRelationshipCardinalPoints", "relationshipName", 1, 5, 30),
        ("SetGeomRelationshipCriteria", "relationshipName", 1, 7, 30),
        ("SetGeomRelationshipMeasuredGeometry", "relationshipName", 1, 3, 30),
        ("SetGeomRelationshipNominalGeometry", "relationshipName", 1, 4, 30),
        ("SetGeomRelationshipProjectionPlane", "relationshipName", 1, 4, 30),
        ("SetObjectToObjectDirectionRelationshipFitConstraints", "relationshipName", 1, 4, 30),
        ("SetPipeRelationshipSegmentProperties", "relationshipName", 1, 10, 30),
        ("SetRelationshipAutoVectorsFitAvf", "relationshipName", 1, 5, 30),
        ("SetRelationshipDesiredMeasCount", "relationshipName", 1, 3, 30),
        ("SetRelationshipFitConstraintsScalarType", "relationshipName", 1, 3, 30),
        ("SetRelationshipOrientationFitConstraintsVectorType", "relationshipName", 1, 3, 30),
        ("SetRelationshipPositionFitConstraintsVectorType", "relationshipName", 1, 3, 30),
        ("SetRelationshipProjectionOptions", "relationshipName", 1, 3, 30),
        ("SetRelationshipReportingFrame", "relationshipName", 1, 3, 30),
        ("SetRelationshipSubSamplingOptions", "relationshipName", 1, 6, 30),
        ("SetRelationshipToleranceScalarType", "relationshipName", 1, 3, 30),
        ("SetRelationshipToleranceVectorType", "relationshipName", 1, 3, 30),
        ("SetRelationshipVoxelCloudDisplay", "relationshipName", 1, 9, 30),
        ("SetRelationshipWeighting", "relationshipName", 1, 3, 30),
    ];

    public static TheoryData<string, string> Inputs()
    {
        var data = new TheoryData<string, string>();
        foreach (var input in Reviewed)
        {
            data.Add(input.Rpc, input.Parameter);
        }

        return data;
    }

    [Fact]
    public void TheReviewedListCoversEachInputOnce()
    {
        Assert.Equal(91, Reviewed.Select(input => (input.Rpc, input.Parameter)).Distinct().Count());
        Assert.Equal(91, Reviewed.Length);
        Assert.Equal(86, Calls.Count);
        Assert.Equal(Calls.Keys.Order(), Reviewed.Select(input => input.Rpc).Distinct().Order());
    }

    [Fact]
    public void TheItemTypesUsedHereKeepTheirNumbers()
    {
        Assert.Equal(
            [5, 7, 16, 18, 30, 32, 33, 34, 39],
            new[]
            {
                ItemType.CalibrationApplianceNode, ItemType.Chart, ItemType.Dimension, ItemType.Event,
                ItemType.Relationship, ItemType.SaReport, ItemType.SaReportTemplate, ItemType.ScaleBar, ItemType.Table,
            }.Select(type => (int)type));
        // The same number and the same name mean different things in the two enums.
        Assert.Equal(((int)ObjectType.Plane, (int)ItemType.Plane, (int)ItemType.Ellipse), (17, 26, 17));
        Assert.Equal(HasEnhancedCloud, Enum.IsDefined((ItemType)10));
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public async Task EachInputIsSentOnlyAsAnItem(string rpc, string parameter)
    {
        var call = Calls[rpc];
        var inputs = Reviewed.Where(input => input.Rpc == rpc).ToArray();
        var index = Array.FindIndex(inputs, input => input.Parameter == parameter);
        var (_, _, objectTag, itemTag, reviewedType) = inputs[index];
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = Success(call);

        // The type meant for this input has no object type. Then the numbers that
        // both enums use: 17 is object Plane and item Ellipse, 26 is object
        // VectorGroup and item Plane. Then Any, and no type at all.
        int?[] types = [reviewedType, 17, 26, 1, null];
        foreach (var type in types)
        {
            // Every role has its own name and type, so a swap cannot pass.
            var roles = inputs.Select((input, role) =>
                (Collection: $"C{role}", Name: input.Parameter, Type: role == index ? type : input.Type)).ToArray();

            await call.Send(session.Client, [.. roles.Select(role => Item(role.Collection, role.Name, role.Type))]);

            var sent = session.Peer.Operations[^1];
            Assert.Equal($"/briosa.{call.Service}/{rpc}", sent.Path);
            Assert.Equal(Bytes($"C{index}", inputs[index].Parameter, type), Assert.Single(sent.Payloads(itemTag)));
            Assert.DoesNotContain(objectTag, sent.FieldNumbers());

            // The complete request, including every other input of the method.
            var expected = call.Request([.. roles.Select(role =>
                WireItem.Parser.ParseFrom(Bytes(role.Collection, role.Name, role.Type)))]);
            Assert.Equal(expected, expected.Descriptor.Parser.ParseFrom(sent.Message));
        }

        Assert.Equal(types.Length, session.Peer.Operations.Count);

        // A number that is no item type is refused before anything is sent.
        int[] undefined = HasEnhancedCloud ? [0, -1, 43, 791] : [0, -1, 10, 43, 791];
        foreach (var type in undefined)
        {
            var roles = inputs.Select((input, role) => Item("C", "R", role == index ? type : input.Type)).ToArray();
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => call.Send(session.Client, roles));
        }

        Assert.Equal(types.Length, session.Peer.Operations.Count);
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void EachParameterKeepsItsNameAndPresence(string rpc, string parameter)
    {
        var method = Assert.Single(PublicMethods(), item => item.Name == rpc + "Async");
        var input = Assert.Single(method.GetParameters(), item => item.Name == parameter);
        var list = parameter is "geometryRelationships" or "itemsToReport";
        Assert.Equal(list ? typeof(IEnumerable<CollectionItemName>) : typeof(CollectionItemName), input.ParameterType);

        // Only the report template is optional.
        var optional = parameter == "saReportTemplate";
        Assert.Equal(optional, input.HasDefaultValue);
        Assert.Equal(
            optional ? NullabilityState.Nullable : NullabilityState.NotNull,
            new NullabilityInfoContext().Create(input).WriteState);
        if (optional)
        {
            Assert.Null(input.DefaultValue);
        }
    }

    [Fact]
    public async Task TheReportTemplateIsSentOnlyWhenGiven()
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = Success(Calls["MakeNewSaReport"]);
        var report = Item("C", "Report", 32);

        await session.Client.MakeNewSaReportAsync(report);
        await session.Client.MakeNewSaReportAsync(report, saReportTemplate: null);
        await session.Client.MakeNewSaReportAsync(report, Item("C", "Template", 33));

        Assert.Equal([[3], [3], [3, 4]], session.Peer.Operations.Select(call => call.FieldNumbers().ToArray()));
        Assert.All(session.Peer.Operations,
            call => Assert.Equal(Bytes("C", "Report", 32), Assert.Single(call.Payloads(3))));
        Assert.Equal(Bytes("C", "Template", 33), Assert.Single(session.Peer.Operations[2].Payloads(4)));
    }

    [Theory]
    [InlineData("LocateInstrumentBestFitNominalGeometry", 2, 16)]
    [InlineData("AppendItemsToSaReport", 2, 6)]
    public async Task AMixedListKeepsItsOrderTypesAndDuplicates(string rpc, int objectTag, int itemTag)
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = Success(Calls[rpc]);
        var reads = 0;

        await SendList(session.Client, rpc, Entries());

        Assert.Equal(1, reads);
        var sent = Assert.Single(session.Peer.Operations);
        Assert.Equal(
            [
                Bytes("A", "Fit", 30), Bytes("A", "Moved", 18), Bytes("B", "Datum A", 26), Bytes("B", "Oval", 17),
                Bytes("A", "Fit", 30), Bytes("B", "Unknown", null),
            ],
            sent.Payloads(itemTag));
        Assert.DoesNotContain(objectTag, sent.FieldNumbers());

        // The server refuses an empty list. The client sends it as given.
        await SendList(session.Client, rpc, []);
        Assert.DoesNotContain(itemTag, session.Peer.Operations[1].FieldNumbers());
        Assert.DoesNotContain(objectTag, session.Peer.Operations[1].FieldNumbers());

        // One bad entry after a good one, or no list, sends nothing.
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => SendList(session.Client, rpc, [Item("A", "Fit", 30), Item("A", "Bad", 43)]));
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => SendList(session.Client, rpc, [Item("A", "Fit", 30), null!]));
        await Assert.ThrowsAsync<ArgumentNullException>(() => SendList(session.Client, rpc, null!));
        Assert.Equal(2, session.Peer.Operations.Count);

        IEnumerable<CollectionItemName> Entries()
        {
            reads++;
            yield return Item("A", "Fit", 30);
            yield return Item("A", "Moved", 18);
            yield return Item("B", "Datum A", 26);
            yield return Item("B", "Oval", 17);
            yield return Item("A", "Fit", 30);
            yield return Item("B", "Unknown", null);
        }
    }

    // The reported case. An event from the list has no object type, so before 4.1
    // its type could not be passed on.
    [Fact]
    public async Task AReturnedEventCanBeRenamedReportedAndDeleted()
    {
        await using var session = await PeerSession.StartAsync();
        session.Peer.Reply = new PeerReply
        {
            Message = new Transport.GetIthEventFromEventRefListResult
            {
                ResultantItem = new WireItem
                {
                    CollectionName = "A",
                    ItemName = "Moved",
                    ItemType = Transport.ItemType.Event,
                },
                Execution = new Transport.MpExecutionDetails
                {
                    State = Transport.MpExecutionState.Succeeded,
                    MpResultCode = 2,
                    OutputRetrievals =
                    {
                        new Transport.OutputRetrievalDetails
                        {
                            FieldName = "resultant_item", State = Transport.OutputRetrievalState.Retrieved,
                        },
                    },
                },
            },
        };
        var found = await session.Client.GetIthEventFromEventRefListAsync([Item("A", "Moved", 18)]);
        var renamed = found with { ItemName = "Final" };

        session.Peer.Reply = Success(Calls["RenameEvent"]);
        await session.Client.RenameEventAsync(found, renamed);
        session.Peer.Reply = Success(Calls["AppendItemsToSaReport"]);
        await session.Client.AppendItemsToSaReportAsync(Item("R", "Report", 32), [renamed]);
        session.Peer.Reply = Success(Calls["DeleteEvent"]);
        await session.Client.DeleteEventAsync(renamed);

        var sent = session.Peer.Operations;
        Assert.Equal(4, sent.Count);
        Assert.Equal(Bytes("A", "Moved", 18), Assert.Single(sent[1].Payloads(4)));
        Assert.Equal(Bytes("A", "Final", 18), Assert.Single(sent[1].Payloads(5)));
        Assert.Equal(Bytes("A", "Final", 18), Assert.Single(sent[2].Payloads(6)));
        Assert.Equal(Bytes("A", "Final", 18), Assert.Single(sent[3].Payloads(2)));
    }

    // Inputs outside the reviewed list are unchanged, including the calibration
    // node data pair that sits next to reviewed node methods.
    [Fact]
    public async Task OtherInputsStillSendTheObjectReference()
    {
        await using var session = await PeerSession.StartAsync();
        var client = session.Client;
        var nodes = client.RobotCalibrationApplianceNodeOperations;
        var target = Object("R", ObjectType.Plane);
        (string Rpc, Func<Task> Send)[] calls =
        [
            ("GeomRelationshipIgnoreInputPoints", () => client.GeomRelationshipIgnoreInputPointsAsync(target)),
            ("GetRelationshipFitConstraintsScalarType",
                () => client.GetRelationshipFitConstraintsScalarTypeAsync(target)),
            ("SetGeomRelationshipNominalAvgPoint", () => client.SetGeomRelationshipNominalAvgPointAsync(
                target, true, new PointName { CollectionName = "C", GroupName = "G", TargetName = "T" })),
            ("GetCalibrationApplianceNodeData", () => nodes.GetCalibrationApplianceNodeDataAsync(target, 2)),
        ];
        foreach (var (rpc, send) in calls)
        {
            session.Peer.Reply = new PeerReply { Message = Populated(rpc + "Result") };
            await send();
            var sent = session.Peer.Operations[^1];
            Assert.EndsWith("/" + rpc, sent.Path, StringComparison.Ordinal);
            Assert.Equal(Bytes("Geometry", "R", 17), Assert.Single(sent.Payloads(1)));
        }

        Assert.Equal(calls.Length, session.Peer.Operations.Count);
        var setData = PublicMethods()
            .Where(method => method.Name == nameof(nodes.SetCalibrationApplianceNodeDataAsync)).ToArray();
        Assert.Equal(2, setData.Length);
        Assert.All(setData, method => Assert.Equal(typeof(CollectionObjectName), method.GetParameters()[0].ParameterType));
    }

    // The outcome stays typed and the client never sends a second request.
    [Fact]
    public async Task AFailedOrLostCallIsNotRepeated()
    {
        foreach (var (rpc, call) in Calls)
        {
            var items = Reviewed.Where(input => input.Rpc == rpc).Select(input => Item("C", "R", input.Type)).ToArray();
            await using var session = await PeerSession.StartAsync();
            session.Peer.Reply = new PeerReply
            {
                Status = StatusCode.DataLoss,
                Error = new Transport.OperationError
                {
                    OperationId = "peer",
                    Kind = Transport.OperationFailureKind.WorkerFailure,
                    DiagnosticCode = "peer-failure",
                    ExecutionDisposition = Transport.ExecutionDisposition.StartedOutcomeUnknown,
                    RecoveryGuidance = Transport.RecoveryGuidance.None,
                    ReplayGuidance = Transport.ReplayGuidance.ReconcileBeforeReplay,
                    ReplaySafety = Transport.ReplaySafety.Unsafe,
                },
            };

            var failure = await Assert.ThrowsAsync<BriosaOperationException>(() => call.Send(session.Client, items));

            Assert.Equal(ExecutionDisposition.StartedOutcomeUnknown, failure.ExecutionDisposition);
            Assert.Equal(ReplayGuidance.ReconcileBeforeReplay, failure.ReplayGuidance);
            Assert.Single(session.Peer.Operations);

            await using var lost = await PeerSession.StartAsync();
            lost.Peer.Reply = new PeerReply { LoseConnection = true };
            await Assert.ThrowsAsync<BriosaTransportException>(() => call.Send(lost.Client, items));
            Assert.Single(lost.Peer.Operations);
        }
    }

    private static Task SendList(BriosaClient client, string rpc, IEnumerable<CollectionItemName> items) =>
        rpc == "AppendItemsToSaReport"
            ? client.AppendItemsToSaReportAsync(Item("R", "Report", 32), items)
            : client.InstrumentOperations.LocateInstrumentBestFitNominalGeometryAsync(
                new CollectionInstrumentId { CollectionName = "Trackers", InstrumentId = 4 }, items);

    private static CollectionItemName Item(string collection, string name, int? type) =>
        new() { CollectionName = collection, ItemName = name, ItemType = (ItemType?)type };

    // The protobuf encoding by hand: fields 1 and 2 are strings, field 3 is the type.
    private static byte[] Bytes(string collection, string name, int? type) =>
    [
        10, (byte)collection.Length, .. Encoding.ASCII.GetBytes(collection),
        18, (byte)name.Length, .. Encoding.ASCII.GetBytes(name),
        .. type is { } number ? new byte[] { 24, (byte)number } : [],
    ];

    private static Transport.MpExecutionDetails Execution() =>
        new() { State = Transport.MpExecutionState.Succeeded, MpResultCode = 2 };

    private static PeerReply Success(Call call)
    {
        var request = call.Request([new WireItem(), new WireItem()]).Descriptor.Name;
        return new PeerReply { Message = Populated(request[..^"Request".Length] + "Result") };
    }

    private static IMessage Populated(string result)
    {
        var type = typeof(Transport.CollectionItemName).Assembly.GetType("Briosa.Client.Transport." + result, true)!;
        var descriptor = (MessageDescriptor)type.GetProperty("Descriptor")!.GetValue(null)!;
        return ClientContractTests.PopulatedMessage(descriptor, depth: 0);
    }

    private static IEnumerable<MethodInfo> PublicMethods() =>
        new[]
        {
            typeof(BriosaClient), typeof(BriosaConstructionOperations), typeof(BriosaGdtOperations),
            typeof(BriosaInstrumentOperations), typeof(BriosaRobotCalibrationApplianceNodeOperations),
            typeof(BriosaRobotOperations),
        }.SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly));
}
