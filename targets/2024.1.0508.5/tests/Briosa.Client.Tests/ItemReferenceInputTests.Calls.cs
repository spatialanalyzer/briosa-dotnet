using Google.Protobuf;
using Transport = Briosa.Client.Transport;
using WireItem = Briosa.Client.Transport.CollectionItemName;

namespace Briosa.Client.Tests;

public sealed partial class ItemReferenceInputTests
{
    /// <summary>
    /// The call under test and the complete request it must produce. The items are in
    /// parameter order. Other inputs have distinct values, so a swap would show.
    /// </summary>
    private sealed record Call(
        string Service,
        Func<BriosaClient, CollectionItemName[], Task> Send,
        Func<WireItem[], IMessage> Request);

    private static Dictionary<string, Call> Calls { get; } = new(
        DimensionAndEventCalls.Concat(NodeCalls).Concat(ReportCalls)
            .Concat(RelationshipReadCalls).Concat(RelationshipWriteCalls).Concat(TargetCalls),
        StringComparer.Ordinal);

    private static Dictionary<string, Call> DimensionAndEventCalls => new()
    {
        ["DeleteDimension"] = new("DimensionOperations",
            (c, r) => c.DeleteDimensionAsync(r[0]),
            r => new Transport.DeleteDimensionRequest { DimensionItem = r[0] }),
        ["GetDimensionValue"] = new("DimensionOperations",
            (c, r) => c.GetDimensionValueAsync(r[0]),
            r => new Transport.GetDimensionValueRequest { DimensionItem = r[0] }),
        ["DeleteEvent"] = new("EventOperations",
            (c, r) => c.DeleteEventAsync(r[0]),
            r => new Transport.DeleteEventRequest { EventItem = r[0] }),
        ["RenameEvent"] = new("EventOperations",
            (c, r) => c.RenameEventAsync(r[0], r[1], true),
            r => new Transport.RenameEventRequest
            {
                OriginalEventItem = r[0],
                NewEventItem = r[1],
                OverwriteIfExists = true,
            }),
        ["DeleteScaleBar"] = new("ScaleBarOperations",
            (c, r) => c.DeleteScaleBarAsync(r[0]),
            r => new Transport.DeleteScaleBarRequest { ScaleBarItem = r[0] }),
        ["GetScaleBarStats"] = new("ScaleBarOperations",
            (c, r) => c.GetScaleBarStatsAsync(r[0]),
            r => new Transport.GetScaleBarStatsRequest { ScaleBarItem = r[0] }),
    };

    private static Dictionary<string, Call> NodeCalls => new()
    {
        ["AddCalibrationApplianceNode"] = Node(
            (n, r) => n.AddCalibrationApplianceNodeAsync(r[0]),
            r => new Transport.AddCalibrationApplianceNodeRequest { CalibrationApplianceNodeToAddItem = r[0] }),
        ["DeleteCalibrationApplianceNode"] = Node(
            (n, r) => n.DeleteCalibrationApplianceNodeAsync(r[0]),
            r => new Transport.DeleteCalibrationApplianceNodeRequest { CalibrationApplianceNodeToDeleteItem = r[0] }),
        ["ClearCalibrationApplianceNodeTrapManagerRequests"] = Node(
            (n, r) => n.ClearCalibrationApplianceNodeTrapManagerRequestsAsync(r[0]),
            r => new Transport.ClearCalibrationApplianceNodeTrapManagerRequestsRequest
            {
                CalibrationApplianceNodeItem = r[0],
            }),
        ["ConnectDisconnectCalibrationApplianceNode"] = Node(
            (n, r) => n.ConnectDisconnectCalibrationApplianceNodeAsync(r[0], false),
            r => new Transport.ConnectDisconnectCalibrationApplianceNodeRequest
            {
                CalibrationApplianceNodeItem = r[0],
                Connect = false,
            }),
        ["EnableDisableCalibrationApplianceNodeInstrumentAutoPoint"] = Node(
            (n, r) => n.EnableDisableCalibrationApplianceNodeInstrumentAutoPointAsync(r[0], false),
            r => new Transport.EnableDisableCalibrationApplianceNodeInstrumentAutoPointRequest
            {
                CalibrationApplianceNodeItem = r[0],
                EnableInstrumentAutoPoint = false,
            }),
        ["EnableDisableCalibrationApplianceNodeTrapManager"] = Node(
            (n, r) => n.EnableDisableCalibrationApplianceNodeTrapManagerAsync(r[0], false),
            r => new Transport.EnableDisableCalibrationApplianceNodeTrapManagerRequest
            {
                CalibrationApplianceNodeItem = r[0],
                Enable = false,
            }),
        ["GetCalibrationApplianceNodeIntegerValue"] = Node(
            (n, r) => n.GetCalibrationApplianceNodeIntegerValueAsync(r[0], 7),
            r => new Transport.GetCalibrationApplianceNodeIntegerValueRequest
            {
                CalibrationApplianceNodeItem = r[0],
                IndexOffset = 7,
            }),
        ["GetCalibrationApplianceNodeRealValue"] = Node(
            (n, r) => n.GetCalibrationApplianceNodeRealValueAsync(r[0], 8),
            r => new Transport.GetCalibrationApplianceNodeRealValueRequest
            {
                CalibrationApplianceNodeItem = r[0],
                IndexOffset = 8,
            }),
        ["GetCalibrationApplianceNodeStatus"] = Node(
            (n, r) => n.GetCalibrationApplianceNodeStatusAsync(r[0]),
            r => new Transport.GetCalibrationApplianceNodeStatusRequest { CalibrationApplianceNodeItem = r[0] }),
        ["SetCalibrationApplianceNodeCalibrationApplianceIpAddress"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeCalibrationApplianceIpAddressAsync(r[0], "192.0.2.5"),
            r => new Transport.SetCalibrationApplianceNodeCalibrationApplianceIpAddressRequest
            {
                CalibrationApplianceNodeItem = r[0],
                CalibrationApplianceIpAddress = "192.0.2.5",
            }),
        ["SetCalibrationApplianceNodeDisplayRobot"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeDisplayRobotAsync(
                r[0], new CollectionMachineId { CollectionName = "Robots", MachineId = 3 }),
            r => new Transport.SetCalibrationApplianceNodeDisplayRobotRequest
            {
                CalibrationApplianceNodeItem = r[0],
                MachineId = new Transport.CollectionMachineId { CollectionName = "Robots", MachineId = 3 },
            }),
        ["SetCalibrationApplianceNodeInstrument"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeInstrumentAsync(
                r[0], new CollectionInstrumentId { CollectionName = "Trackers", InstrumentId = 4 }),
            r => new Transport.SetCalibrationApplianceNodeInstrumentRequest
            {
                CalibrationApplianceNodeItem = r[0],
                Instrument = new Transport.CollectionInstrumentId { CollectionName = "Trackers", InstrumentId = 4 },
            }),
        ["SetCalibrationApplianceNodeInstrumentDwellTime"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeInstrumentDwellTimeAsync(r[0], 1.5),
            r => new Transport.SetCalibrationApplianceNodeInstrumentDwellTimeRequest
            {
                CalibrationApplianceNodeItem = r[0],
                MeasurementDwellTime = 1.5,
            }),
        ["SetCalibrationApplianceNodeIntegerValue"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeIntegerValueAsync(r[0], 5, 6),
            r => new Transport.SetCalibrationApplianceNodeIntegerValueRequest
            {
                CalibrationApplianceNodeItem = r[0],
                IndexOffset = 5,
                IntegerValue = 6,
            }),
        ["SetCalibrationApplianceNodeMeasurementFrame"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeMeasurementFrameAsync(r[0], Object("Base", ObjectType.Frame)),
            r => new Transport.SetCalibrationApplianceNodeMeasurementFrameRequest
            {
                CalibrationApplianceNodeItem = r[0],
                MeasurementReferenceFrame = WireObject("Base", Transport.ObjectType.Frame),
            }),
        ["SetCalibrationApplianceNodeMeasurementOffsetTransform"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeMeasurementOffsetTransformAsync(
                r[0], new Transform { Values = [1, 0, 0, 9, 0, 1, 0, 8, 0, 0, 1, 7, 0, 0, 0, 1] }),
            r => new Transport.SetCalibrationApplianceNodeMeasurementOffsetTransformRequest
            {
                CalibrationApplianceNodeItem = r[0],
                MeasurementOffsetTransform = new Transport.Transform
                {
                    Values = { 1, 0, 0, 9, 0, 1, 0, 8, 0, 0, 1, 7, 0, 0, 0, 1 },
                },
            }),
        ["SetCalibrationApplianceNodeMeasurementPointGroup"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeMeasurementPointGroupAsync(
                r[0], Object("Measured", ObjectType.PointGroup)),
            r => new Transport.SetCalibrationApplianceNodeMeasurementPointGroupRequest
            {
                CalibrationApplianceNodeItem = r[0],
                PointGroupName = WireObject("Measured", Transport.ObjectType.PointGroup),
            }),
        ["SetCalibrationApplianceNodeMeasurementProfile"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeMeasurementProfileAsync(r[0], "Precise"),
            r => new Transport.SetCalibrationApplianceNodeMeasurementProfileRequest
            {
                CalibrationApplianceNodeItem = r[0],
                MeasurementProfile = "Precise",
            }),
        ["SetCalibrationApplianceNodeMeasurementTarget"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeMeasurementTargetAsync(r[0], "T9"),
            r => new Transport.SetCalibrationApplianceNodeMeasurementTargetRequest
            {
                CalibrationApplianceNodeItem = r[0],
                MeasurementTarget = "T9",
            }),
        ["SetCalibrationApplianceNodeRealValue"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeRealValueAsync(r[0], 5, 6.5),
            r => new Transport.SetCalibrationApplianceNodeRealValueRequest
            {
                CalibrationApplianceNodeItem = r[0],
                IndexOffset = 5,
                RealValue = 6.5,
            }),
        ["SetCalibrationApplianceNodeTrappingNodeId"] = Node(
            (n, r) => n.SetCalibrationApplianceNodeTrappingNodeIdAsync(r[0], 12),
            r => new Transport.SetCalibrationApplianceNodeTrappingNodeIdRequest
            {
                CalibrationApplianceNodeItem = r[0],
                TrappingNodeId = 12,
            }),
        ["SkipCalibrationApplianceNodeMeasurement"] = Node(
            (n, r) => n.SkipCalibrationApplianceNodeMeasurementAsync(r[0]),
            r => new Transport.SkipCalibrationApplianceNodeMeasurementRequest { CalibrationApplianceNodeItem = r[0] }),
        ["UpdateCalibrationApplianceNodeDisplayRobotJoints"] = Node(
            (n, r) => n.UpdateCalibrationApplianceNodeDisplayRobotJointsAsync(r[0], false),
            r => new Transport.UpdateCalibrationApplianceNodeDisplayRobotJointsRequest
            {
                CalibrationApplianceNodeItem = r[0],
                EnableDisplayRobotJointUpdates = false,
            }),
    };

    private static Dictionary<string, Call> ReportCalls => new()
    {
        ["AddItemToSaReportAtLocation"] = new("ReportingOperations",
            (c, r) => c.AddItemToSaReportAtLocationAsync(r[0], r[1], 2, 3.5, 4.5, true),
            r => new Transport.AddItemToSaReportAtLocationRequest
            {
                ReportItem = r[0],
                Item = r[1],
                PageNumber = 2,
                HorizontalLocation = 3.5,
                VerticalLocation = 4.5,
                ShowReport = true,
            }),
        ["AppendItemsToSaReport"] = new("ReportingOperations",
            (c, r) => c.AppendItemsToSaReportAsync(r[0], r[1..], true, false),
            r => new Transport.AppendItemsToSaReportRequest
            {
                ReportItem = r[0],
                ReportItems = { r[1..] },
                ShowReport = true,
                BeginOnNewPage = false,
            }),
        ["CombineSaReports"] = new("ReportingOperations",
            (c, r) => c.CombineSaReportsAsync(
                [new CollectionItemName { CollectionName = "In", ItemName = "Source", ItemType = ItemType.SaReport }],
                r[0],
                true),
            r => new Transport.CombineSaReportsRequest
            {
                SaReportsToCombine =
                {
                    new WireItem { CollectionName = "In", ItemName = "Source", ItemType = Transport.ItemType.SaReport },
                },
                OutputSaReportItem = r[0],
                ShowReport = true,
            }),
        ["DeleteChart"] = new("ReportingOperations",
            (c, r) => c.DeleteChartAsync(r[0]),
            r => new Transport.DeleteChartRequest { ChartItem = r[0] }),
        ["DeleteSaReport"] = new("ReportingOperations",
            (c, r) => c.DeleteSaReportAsync(r[0]),
            r => new Transport.DeleteSaReportRequest { ReportItem = r[0] }),
        ["DeleteSaReportTemplate"] = new("ReportingOperations",
            (c, r) => c.DeleteSaReportTemplateAsync(r[0]),
            r => new Transport.DeleteSaReportTemplateRequest { ReportTemplateItem = r[0] }),
        ["GenerateUpdateTemplatedReport"] = new("ReportingOperations",
            (c, r) => c.GenerateUpdateTemplatedReportAsync(r[0]),
            r => new Transport.GenerateUpdateTemplatedReportRequest { ReportTemplateItem = r[0] }),
        ["MakeNewSaReport"] = new("ReportingOperations",
            (c, r) => c.MakeNewSaReportAsync(r[0], r[1]),
            r => new Transport.MakeNewSaReportRequest { NewSaReportItem = r[0], SaReportTemplateItem = r[1] }),
        ["OutputSaReportToExcel"] = new("ReportingOperations",
            (c, r) => c.OutputSaReportToExcelAsync(r[0], new FileReference { Path = "report.xlsx" }, true),
            r => new Transport.OutputSaReportToExcelRequest
            {
                ReportItem = r[0],
                FileName = new Transport.FileReference { Path = "report.xlsx", EmbeddedFile = false },
                ShowFile = true,
            }),
        ["OutputSaReportToPdf"] = new("ReportingOperations",
            (c, r) => c.OutputSaReportToPdfAsync(r[0], new FileReference { Path = "report.pdf" }, true),
            r => new Transport.OutputSaReportToPdfRequest
            {
                ReportItem = r[0],
                FileName = new Transport.FileReference { Path = "report.pdf", EmbeddedFile = false },
                ShowPdf = true,
            }),
        ["QuickReport"] = new("ReportingOperations",
            (c, r) => c.QuickReportAsync(r[0], "Quick", true),
            r => new Transport.QuickReportRequest { Item = r[0], ReportName = "Quick", OpenReport = true }),
        ["SetRelationshipReportOptions"] = new("ReportingOperations",
            (c, r) => c.SetRelationshipReportOptionsAsync(r[0], new PointDeltaReportOptions
            {
                CoordinateSystem = CoordinateSystemType.Polar,
                DetailsFormat = "Table",
                ShowPointB = false,
                ShowComponent2 = false,
                SortPointNames = true,
            }),
            r => new Transport.SetRelationshipReportOptionsRequest
            {
                RelationshipItem = r[0],
                ReportOptions = new Transport.PointDeltaReportOptions
                {
                    CoordinateSystem = Transport.CoordinateSystemType.Polar,
                    DetailsFormat = "Table",
                    ShowPointA = true,
                    ShowPointB = false,
                    ShowDelta = true,
                    ShowMagnitude = true,
                    ShowComponent1 = true,
                    ShowComponent2 = false,
                    ShowComponent3 = true,
                    SortPointNames = true,
                    ShowToleranceFields = true,
                    ColorizeInToleranceFields = true,
                },
            }),
        ["ShowHideRelationshipWatch"] = new("ViewControl",
            (c, r) => c.ShowHideRelationshipWatchAsync(r[0], true, r[1], 10, 20, 300, 400),
            r => new Transport.ShowHideRelationshipWatchRequest
            {
                RelationshipItem = r[0],
                ShowRelationshipWatch = true,
                RelationshipWatchWindowPropertiesItem = r[1],
                WindowTopLeftXPosition = 10,
                WindowTopLeftYPosition = 20,
                WindowWidth = 300,
                WindowHeight = 400,
            }),
        ["LocateInstrumentBestFitNominalGeometry"] = new("InstrumentOperations",
            (c, r) => c.InstrumentOperations.LocateInstrumentBestFitNominalGeometryAsync(
                new CollectionInstrumentId { CollectionName = "Trackers", InstrumentId = 4 },
                r,
                showInterface: true,
                rmsTolerance: 0.1,
                maximumAbsoluteTolerance: 0.2,
                allowScale: true,
                allowX: false,
                allowRy: false,
                generateEvent: true,
                csvReport: new FileReference { Path = "fit.csv" }),
            r => new Transport.LocateInstrumentBestFitNominalGeometryRequest
            {
                Instrument = new Transport.CollectionInstrumentId { CollectionName = "Trackers", InstrumentId = 4 },
                GeometryRelationshipItems = { r },
                ShowInterface = true,
                RmsTolerance = 0.1,
                MaximumAbsoluteTolerance = 0.2,
                AllowScale = true,
                AllowX = false,
                AllowY = true,
                AllowZ = true,
                AllowRx = true,
                AllowRy = false,
                AllowRz = true,
                LockDegreesOfFreedom = false,
                GenerateEvent = true,
                CsvReport = new Transport.FileReference { Path = "fit.csv", EmbeddedFile = false },
            }),
    };

    private static Dictionary<string, Call> RelationshipReadCalls => new()
    {
        ["GetGeomRelationshipAutoVectors"] = Relationship(
            (c, r) => c.GetGeomRelationshipAutoVectorsAsync(r[0]),
            r => new Transport.GetGeomRelationshipAutoVectorsRequest { RelationshipItem = r[0] }),
        ["GetGeomRelationshipCardinalPoints"] = Relationship(
            (c, r) => c.GetGeomRelationshipCardinalPointsAsync(r[0]),
            r => new Transport.GetGeomRelationshipCardinalPointsRequest { RelationshipItem = r[0] }),
        ["GetGeomRelationshipCriteria"] = Relationship(
            (c, r) => c.GetGeomRelationshipCriteriaAsync(r[0], "Flatness"),
            r => new Transport.GetGeomRelationshipCriteriaRequest { RelationshipItem = r[0], Criteria = "Flatness" }),
        ["GetGeomRelationshipMeasuredAvgPoint"] = Relationship(
            (c, r) => c.GetGeomRelationshipMeasuredAvgPointAsync(r[0]),
            r => new Transport.GetGeomRelationshipMeasuredAvgPointRequest { RelationshipItem = r[0] }),
        ["GetGeomRelationshipMeasuredGeometry"] = Relationship(
            (c, r) => c.GetGeomRelationshipMeasuredGeometryAsync(r[0]),
            r => new Transport.GetGeomRelationshipMeasuredGeometryRequest { RelationshipItem = r[0] }),
        ["GetGeomRelationshipNominalAvgPoint"] = Relationship(
            (c, r) => c.GetGeomRelationshipNominalAvgPointAsync(r[0]),
            r => new Transport.GetGeomRelationshipNominalAvgPointRequest { RelationshipItem = r[0] }),
        ["GetGeomRelationshipNominalGeometry"] = Relationship(
            (c, r) => c.GetGeomRelationshipNominalGeometryAsync(r[0]),
            r => new Transport.GetGeomRelationshipNominalGeometryRequest { RelationshipItem = r[0] }),
        ["GetGeomRelationshipPointList"] = Relationship(
            (c, r) => c.GetGeomRelationshipPointListAsync(r[0]),
            r => new Transport.GetGeomRelationshipPointListRequest { RelationshipItem = r[0] }),
        ["GetGeomRelationshipProjectionPlane"] = Relationship(
            (c, r) => c.GetGeomRelationshipProjectionPlaneAsync(r[0]),
            r => new Transport.GetGeomRelationshipProjectionPlaneRequest { RelationshipItem = r[0] }),
        ["GetPipeRelationshipCutStatus"] = Relationship(
            (c, r) => c.GetPipeRelationshipCutStatusAsync(r[0]),
            r => new Transport.GetPipeRelationshipCutStatusRequest { RelationshipItem = r[0] }),
        ["GetPipeRelationshipProperties"] = Relationship(
            (c, r) => c.GetPipeRelationshipPropertiesAsync(r[0]),
            r => new Transport.GetPipeRelationshipPropertiesRequest { RelationshipItem = r[0] }),
        ["GetPipeRelationshipWeights"] = Relationship(
            (c, r) => c.GetPipeRelationshipWeightsAsync(r[0]),
            r => new Transport.GetPipeRelationshipWeightsRequest { RelationshipItem = r[0] }),
        ["GetRelationshipProjectionOptions"] = Relationship(
            (c, r) => c.GetRelationshipProjectionOptionsAsync(r[0]),
            r => new Transport.GetRelationshipProjectionOptionsRequest { RelationshipItem = r[0] }),
        ["GetRelationshipReportingFrame"] = Relationship(
            (c, r) => c.GetRelationshipReportingFrameAsync(r[0]),
            r => new Transport.GetRelationshipReportingFrameRequest { RelationshipItem = r[0] }),
        ["GetRelationshipSubSamplingOptions"] = Relationship(
            (c, r) => c.GetRelationshipSubSamplingOptionsAsync(r[0]),
            r => new Transport.GetRelationshipSubSamplingOptionsRequest { RelationshipItem = r[0] }),
        ["GetRelationshipToleranceScalarType"] = Relationship(
            (c, r) => c.GetRelationshipToleranceScalarTypeAsync(r[0]),
            r => new Transport.GetRelationshipToleranceScalarTypeRequest { RelationshipItem = r[0] }),
        ["GetRelationshipToleranceVectorType"] = Relationship(
            (c, r) => c.GetRelationshipToleranceVectorTypeAsync(r[0]),
            r => new Transport.GetRelationshipToleranceVectorTypeRequest { RelationshipItem = r[0] }),
        ["GetRelationshipType"] = Relationship(
            (c, r) => c.GetRelationshipTypeAsync(r[0]),
            r => new Transport.GetRelationshipTypeRequest { RelationshipItem = r[0] }),
        ["GetRelationshipWeighting"] = Relationship(
            (c, r) => c.GetRelationshipWeightingAsync(r[0]),
            r => new Transport.GetRelationshipWeightingRequest { RelationshipItem = r[0] }),
    };

    private static Dictionary<string, Call> RelationshipWriteCalls => new()
    {
        ["GeomRelationshipReuseIgnoredInputPoints"] = Relationship(
            (c, r) => c.GeomRelationshipReuseIgnoredInputPointsAsync(r[0]),
            r => new Transport.GeomRelationshipReuseIgnoredInputPointsRequest { RelationshipItem = r[0] }),
        ["MakePipeFittingRelationship"] = Relationship(
            (c, r) => c.MakePipeFittingRelationshipAsync(
                r[0], Object("Pipe 1", ObjectType.Cylinder), Object("Pipe 2", ObjectType.Cone)),
            r => new Transport.MakePipeFittingRelationshipRequest
            {
                RelationshipItem = r[0],
                Pipe1ObjectName = WireObject("Pipe 1", Transport.ObjectType.Cylinder),
                Pipe2ObjectName = WireObject("Pipe 2", Transport.ObjectType.Cone),
            }),
        ["MakePipeRelationshipCut"] = Relationship(
            (c, r) => c.MakePipeRelationshipCutAsync(
                r[0], true, false, Object("Cut 1", ObjectType.Frame), false, true, Object("Cut 2", ObjectType.Plane)),
            r => new Transport.MakePipeRelationshipCutRequest
            {
                RelationshipItem = r[0],
                Pipe1MakeCut = true,
                Pipe1CreateFrame = false,
                Pipe1FrameName = WireObject("Cut 1", Transport.ObjectType.Frame),
                Pipe2MakeCut = false,
                Pipe2CreateFrame = true,
                Pipe2FrameName = WireObject("Cut 2", Transport.ObjectType.Plane),
            }),
        ["PipeRelationshipForceCutToFrame"] = Relationship(
            (c, r) => c.PipeRelationshipForceCutToFrameAsync(
                r[0], true, Object("Cut 1", ObjectType.Frame), false, Object("Cut 2", ObjectType.Plane)),
            r => new Transport.PipeRelationshipForceCutToFrameRequest
            {
                RelationshipItem = r[0],
                Pipe1ForceCutToFrame = true,
                Pipe1FrameName = WireObject("Cut 1", Transport.ObjectType.Frame),
                Pipe2ForceCutToFrame = false,
                Pipe2FrameName = WireObject("Cut 2", Transport.ObjectType.Plane),
            }),
        ["SetGeomRelationshipCardinalPoints"] = Relationship(
            (c, r) => c.SetGeomRelationshipCardinalPointsAsync(r[0], false, true, "Cardinal"),
            r => new Transport.SetGeomRelationshipCardinalPointsRequest
            {
                RelationshipItem = r[0],
                CreateCardinalPtsWhenFitting = false,
                PrefixCardinalPtsNameWithRelName = true,
                CardinalPtsGroupName = "Cardinal",
            }),
        ["SetGeomRelationshipCriteria"] = Relationship(
            (c, r) => c.SetGeomRelationshipCriteriaAsync(
                r[0],
                "Flatness",
                false,
                new ToleranceScalarOptions(new ScalarToleranceLimit(true, 2), new ScalarToleranceLimit(true, -3)),
                4.5,
                5.5),
            r => new Transport.SetGeomRelationshipCriteriaRequest
            {
                RelationshipItem = r[0],
                Criteria = "Flatness",
                ShowInReport = false,
                ToleranceOptions = new Transport.ToleranceScalarOptions { High = Scalar(2), Low = Scalar(-3) },
                OptimizationDeltaWeight = 4.5,
                OptimizationOutOfToleranceWeight = 5.5,
            }),
        ["SetGeomRelationshipMeasuredGeometry"] = Relationship(
            (c, r) => c.SetGeomRelationshipMeasuredGeometryAsync(r[0], Object("Measured", ObjectType.Plane)),
            r => new Transport.SetGeomRelationshipMeasuredGeometryRequest
            {
                RelationshipItem = r[0],
                MeasuredGeometry = WireObject("Measured", Transport.ObjectType.Plane),
            }),
        ["SetGeomRelationshipNominalGeometry"] = Relationship(
            (c, r) => c.SetGeomRelationshipNominalGeometryAsync(r[0], true, Object("Nominal", ObjectType.Sphere)),
            r => new Transport.SetGeomRelationshipNominalGeometryRequest
            {
                RelationshipItem = r[0],
                CompareToNominal = true,
                NominalGeometry = WireObject("Nominal", Transport.ObjectType.Sphere),
            }),
        ["SetGeomRelationshipProjectionPlane"] = Relationship(
            (c, r) => c.SetGeomRelationshipProjectionPlaneAsync(r[0], true, Object("Projection", ObjectType.Plane)),
            r => new Transport.SetGeomRelationshipProjectionPlaneRequest
            {
                RelationshipItem = r[0],
                ProjectToPlane = true,
                ProjectionPlaneName = WireObject("Projection", Transport.ObjectType.Plane),
            }),
        ["SetObjectToObjectDirectionRelationshipFitConstraints"] = Relationship(
            (c, r) => c.SetObjectToObjectDirectionRelationshipFitConstraintsAsync(
                r[0],
                new FitConstraintScalarOptions(new ScalarToleranceLimit(true, 1), new ScalarToleranceLimit(true, -2)),
                new FitConstraintScalarOptions(new ScalarToleranceLimit(true, 3), new ScalarToleranceLimit(true, -4))),
            r => new Transport.SetObjectToObjectDirectionRelationshipFitConstraintsRequest
            {
                RelationshipItem = r[0],
                AngleBetweenVectorsFitConstraints =
                    new Transport.FitConstraintScalarOptions { High = Scalar(1), Low = Scalar(-2) },
                MutualPerpendicularLengthFitConstraints =
                    new Transport.FitConstraintScalarOptions { High = Scalar(3), Low = Scalar(-4) },
            }),
        ["SetPipeRelationshipSegmentProperties"] = Relationship(
            (c, r) => c.SetPipeRelationshipSegmentPropertiesAsync(r[0], 1, 2, 3, 4, 5, 6, 7, 8),
            r => new Transport.SetPipeRelationshipSegmentPropertiesRequest
            {
                RelationshipItem = r[0],
                Pipe1InnerDiameter = 1,
                Pipe1OuterDiameter = 2,
                Pipe1CutBegin = 3,
                Pipe1CutEnd = 4,
                Pipe2InnerDiameter = 5,
                Pipe2OuterDiameter = 6,
                Pipe2CutBegin = 7,
                Pipe2CutEnd = 8,
            }),
        ["SetRelationshipDesiredMeasCount"] = Relationship(
            (c, r) => c.SetRelationshipDesiredMeasCountAsync(r[0], 25),
            r => new Transport.SetRelationshipDesiredMeasCountRequest
            {
                RelationshipItem = r[0],
                DesiredMeasurementCount = 25,
            }),
        ["SetRelationshipFitConstraintsScalarType"] = Relationship(
            (c, r) => c.SetRelationshipFitConstraintsScalarTypeAsync(
                r[0],
                new FitConstraintScalarOptions(new ScalarToleranceLimit(true, 6), new ScalarToleranceLimit(true, -7))),
            r => new Transport.SetRelationshipFitConstraintsScalarTypeRequest
            {
                RelationshipItem = r[0],
                FitConstraintOptions = new Transport.FitConstraintScalarOptions { High = Scalar(6), Low = Scalar(-7) },
            }),
        ["SetRelationshipOrientationFitConstraintsVectorType"] = Relationship(
            (c, r) => c.SetRelationshipOrientationFitConstraintsVectorTypeAsync(r[0], Limits(1)),
            r => new Transport.SetRelationshipOrientationFitConstraintsVectorTypeRequest
            {
                RelationshipItem = r[0],
                OrientationVectorConstraint = WireLimits(1),
            }),
        ["SetRelationshipPositionFitConstraintsVectorType"] = Relationship(
            (c, r) => c.SetRelationshipPositionFitConstraintsVectorTypeAsync(r[0], Limits(2)),
            r => new Transport.SetRelationshipPositionFitConstraintsVectorTypeRequest
            {
                RelationshipItem = r[0],
                PositionVectorConstraint = WireLimits(2),
            }),
        ["SetRelationshipProjectionOptions"] = Relationship(
            (c, r) => c.SetRelationshipProjectionOptionsAsync(r[0], new ProjectionOptions
            {
                IgnoreEdgeProjections = true,
                OverrideTargetOffsetsValue = 0.25,
                ExtraMaterialThicknessValue = 0.75,
            }),
            r => new Transport.SetRelationshipProjectionOptionsRequest
            {
                RelationshipItem = r[0],
                ProjectionOptions = new Transport.ProjectionOptions
                {
                    ProjectionType = "Object To Probe Vectors",
                    IgnoreEdgeProjections = true,
                    OverrideTargetOffsets = false,
                    OverrideTargetOffsetsValue = 0.25,
                    AddExtraMaterialThickness = false,
                    ExtraMaterialThicknessValue = 0.75,
                },
            }),
        ["SetRelationshipReportingFrame"] = Relationship(
            (c, r) => c.SetRelationshipReportingFrameAsync(r[0], Object("Reporting", ObjectType.Frame)),
            r => new Transport.SetRelationshipReportingFrameRequest
            {
                RelationshipItem = r[0],
                ReportingFrame = WireObject("Reporting", Transport.ObjectType.Frame),
            }),
        ["SetRelationshipSubSamplingOptions"] = Relationship(
            (c, r) => c.SetRelationshipSubSamplingOptionsAsync(r[0], true, 30, false, 40),
            r => new Transport.SetRelationshipSubSamplingOptionsRequest
            {
                RelationshipItem = r[0],
                UseEveryIthPoint = true,
                IValue = 30,
                UseNoMoreThanNPoints = false,
                NValue = 40,
            }),
        ["SetRelationshipToleranceScalarType"] = Relationship(
            (c, r) => c.SetRelationshipToleranceScalarTypeAsync(
                r[0],
                new ToleranceScalarOptions(new ScalarToleranceLimit(true, 8), new ScalarToleranceLimit(true, -9))),
            r => new Transport.SetRelationshipToleranceScalarTypeRequest
            {
                RelationshipItem = r[0],
                ToleranceOptions = new Transport.ToleranceScalarOptions { High = Scalar(8), Low = Scalar(-9) },
            }),
        ["SetRelationshipToleranceVectorType"] = Relationship(
            (c, r) => c.SetRelationshipToleranceVectorTypeAsync(r[0], Limits(3)),
            r => new Transport.SetRelationshipToleranceVectorTypeRequest
            {
                RelationshipItem = r[0],
                VectorTolerance = WireLimits(3),
            }),
        ["SetRelationshipVoxelCloudDisplay"] = Relationship(
            (c, r) => c.SetRelationshipVoxelCloudDisplayAsync(
                r[0],
                true,
                0.5,
                6,
                0.75,
                SurfaceAnalysisMode.Curvature,
                new ColorizationOptions { DrawTubes = true, VectorWidth = 3, HighTolerance = 0.125 },
                true),
            r => new Transport.SetRelationshipVoxelCloudDisplayRequest
            {
                RelationshipItem = r[0],
                EnableVoxelCloudDisplay = true,
                VoxelSize = 0.5,
                MinPtsCountPerVoxel = 6,
                VoxelRenderingDiameter = 0.75,
                SurfaceAnalysisMode = Transport.SurfaceAnalysisMode.Curvature,
                ColorizationOptions = new Transport.ColorizationOptions
                {
                    ColorRangeMethod = Transport.ColorRangeMethod.Continuous,
                    BaseHighColor = Transport.BaseColorType.Blue,
                    BaseMidColor = Transport.BaseMidColorType.Green,
                    BaseLowColor = Transport.BaseColorType.Red,
                    DrawTubes = true,
                    DrawArrowheads = true,
                    IndicateValues = false,
                    VectorMagnification = 100,
                    VectorWidth = 3,
                    DrawBlotches = false,
                    BlotchSize = 0.1,
                    ShowOutOfToleranceOnly = false,
                    ShowColorBarInView = false,
                    ShowColorBarPercentages = true,
                    ShowColorBarFractions = false,
                    HighSaturationLimit = 0.5,
                    LowSaturationLimit = -0.5,
                    HighTolerance = 0.125,
                    LowTolerance = -0.03,
                },
                ShowColorBarInView = true,
            }),
        ["SetRelationshipWeighting"] = Relationship(
            (c, r) => c.SetRelationshipWeightingAsync(r[0], 2.5),
            r => new Transport.SetRelationshipWeightingRequest { RelationshipItem = r[0], Weight = 2.5 }),
    };

    private static Call Node(
        Func<BriosaRobotCalibrationApplianceNodeOperations, CollectionItemName[], Task> send,
        Func<WireItem[], IMessage> request) =>
        new("RobotCalibrationApplianceNodeOperations",
            (client, items) => send(client.RobotCalibrationApplianceNodeOperations, items), request);

    private static Call Relationship(
        Func<BriosaClient, CollectionItemName[], Task> send,
        Func<WireItem[], IMessage> request) => new("RelationshipOperations", send, request);

    private static CollectionObjectName Object(string name, ObjectType type) =>
        new() { CollectionName = "Geometry", ObjectName = name, ObjectType = type };

    private static Transport.CollectionObjectName WireObject(string name, Transport.ObjectType type) =>
        new() { CollectionName = "Geometry", ObjectName = name, ObjectType = type };

    private static Transport.ScalarToleranceLimit Scalar(double value) => new() { Enabled = true, Value = value };

    private static ToleranceVectorOptions Limits(double scale) => new()
    {
        HighX = new ToleranceLimit(true, scale),
        HighMagnitude = new ToleranceLimit(true, scale * 10),
        LowZ = new ToleranceLimit(true, -scale),
    };

    private static Transport.ToleranceVectorOptions WireLimits(double scale)
    {
        static Transport.ToleranceLimit Limit(bool enabled, double value) => new() { Enabled = enabled, Value = value };
        return new Transport.ToleranceVectorOptions
        {
            HighX = Limit(true, scale),
            HighY = Limit(false, 0),
            HighZ = Limit(false, 0),
            HighMagnitude = Limit(true, scale * 10),
            LowX = Limit(false, 0),
            LowY = Limit(false, 0),
            LowZ = Limit(true, -scale),
            LowMagnitude = Limit(false, 0),
        };
    }
}
