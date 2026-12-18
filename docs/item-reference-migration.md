# Item references in Client 0.8.0

Relationships, events, dimensions, reports and similar entries are items in
SpatialAnalyzer, not objects. Client 0.7.0 and earlier take a
`CollectionObjectName` for 91 inputs that name one. `ObjectType` has no value
for these types, so the reference could not say what it named. Client 0.8.0
takes a `CollectionItemName` instead.

The change covers 86 methods and is the same for SpatialAnalyzer
2024.1.0508.5 and 2026.1.0529.7. Four TCP fixture methods change too, so
Client 0.8.0 changes 95 inputs on 90 methods and the reference that
`ConstructTcpFixtureAsync` returns. See
[TCP fixture references](tcp-fixture-item-migration.md).

## What changes

Only the type of the listed parameters changes. Method names, parameter names,
parameter order, defaults, results and all other inputs stay the same. No
overload takes the old type, so rebuild every caller. An application compiled
against 0.7.0 cannot call these methods without a rebuild.

| Parameter | Item type to use | Methods |
| --- | --- | --- |
| `relationshipName` | `Relationship` | [45 methods](#relationship-methods) |
| `geometryRelationships` (list) | `Relationship` | `InstrumentOperations.LocateInstrumentBestFitNominalGeometryAsync` |
| `calibrationApplianceNode` | `CalibrationApplianceNode` | [21 methods](#calibration-appliance-node-methods) |
| `calibrationApplianceNodeToAdd` | `CalibrationApplianceNode` | `AddCalibrationApplianceNodeAsync` |
| `calibrationApplianceNodeToDelete` | `CalibrationApplianceNode` | `DeleteCalibrationApplianceNodeAsync` |
| `eventName` | `Event` | `DeleteEventAsync` |
| `originalEventName`, `newEventName` | `Event` | `RenameEventAsync` |
| `dimensionName` | `Dimension` | `DeleteDimensionAsync`, `GetDimensionValueAsync` |
| `scaleBarName` | `ScaleBar` | `DeleteScaleBarAsync`, `GetScaleBarStatsAsync` |
| `chartName` | `Chart` | `DeleteChartAsync` |
| `reportName` | `SaReport` | `AddItemToSaReportAtLocationAsync`, `AppendItemsToSaReportAsync`, `DeleteSaReportAsync`, `OutputSaReportToExcelAsync`, `OutputSaReportToPdfAsync` |
| `newSaReportName` | `SaReport` | `MakeNewSaReportAsync` |
| `outputSaReportName` | `SaReport` | `CombineSaReportsAsync` |
| `saReportTemplate` (optional) | `SaReportTemplate` | `MakeNewSaReportAsync` |
| `reportTemplateName` | `SaReportTemplate` | `DeleteSaReportTemplateAsync` |
| `reportTemplate` | `SaReportTemplate` | `GenerateUpdateTemplatedReportAsync` |
| `itemName` | The type of the item | `AddItemToSaReportAtLocationAsync`, `QuickReportAsync` |
| `itemsToReport` (list) | The type of each item | `AppendItemsToSaReportAsync` |
| `relationshipWatchWindowProperties` | `Any` | `ShowHideRelationshipWatchAsync` |

For `ShowHideRelationshipWatchAsync`, use `ItemType.Relationship` for
`relationshipName`. Neither target defines an item type for the watch
window. For `relationshipWatchWindowProperties`, use `ItemType.Any` or
omit the type. The server sends `Any` in both cases.

## Update the calls

Replace `ObjectName` with `ItemName` and choose the item type by name:

```csharp
// Client 0.7.0
await briosa.SetRelationshipWeightingAsync(
    new CollectionObjectName
    {
        CollectionName = "Inspection",
        ObjectName = "Fit",
        ObjectType = ObjectType.Any,
    },
    weight: 2.0);

// Client 0.8.0
await briosa.SetRelationshipWeightingAsync(
    new CollectionItemName
    {
        CollectionName = "Inspection",
        ItemName = "Fit",
        ItemType = ItemType.Relationship,
    },
    weight: 2.0);
```

A reference that another method returns can be passed on as it is:

```csharp
CollectionItemName found = await briosa.GetIthEventFromEventRefListAsync(events);
CollectionItemName renamed = found with { ItemName = "Final alignment" };
await briosa.RenameEventAsync(found, renamed);
```

One report list can mix items and geometry. The client sends the entries in
order and keeps duplicates:

```csharp
await briosa.AppendItemsToSaReportAsync(
    report,
    [
        new CollectionItemName { CollectionName = "A", ItemName = "Fit", ItemType = ItemType.Relationship },
        new CollectionItemName { CollectionName = "A", ItemName = "Moved", ItemType = ItemType.Event },
        new CollectionItemName { CollectionName = "A", ItemName = "Datum A", ItemType = ItemType.Plane },
    ]);
```

## Never cast the type

The two enums use the same numbers for different things:

| Number | `ObjectType` | `ItemType` |
| --- | --- | --- |
| 17 | `Plane` | `Ellipse` |
| 26 | `VectorGroup` | `Plane` |

A cast compiles and can name the wrong type without an error. Every
`ObjectType` name also exists in `ItemType` on the same SpatialAnalyzer
release, so convert by name. SA 2024 has no `EnhancedCloud` in either enum.

If you leave `ItemType` unset, the server uses `Any`. A value outside the
enum, including zero, throws `ArgumentOutOfRangeException` before anything
is sent.

## What stays an object reference

Geometry inputs of the same methods keep `CollectionObjectName`. Examples are
the pipe objects and cut frames, measured and nominal geometry, projection
planes, reporting frames, and the measurement frame and point group of a
calibration appliance node.

Other methods that take a relationship, report, table or node as a
`CollectionObjectName` are unchanged, because those inputs have not been
confirmed as items. They include:

- `GetCalibrationApplianceNodeDataAsync` and `SetCalibrationApplianceNodeDataAsync`
- `GeomRelationshipIgnoreInputPointsAsync` and `SetGeomRelationshipNominalAvgPointAsync`
- `GetRelationshipFitConstraintsScalarTypeAsync` and `SetPipeRelationshipWeightsAsync`
- `DefineReportTemplateAsync` and the custom table methods

The signature shows which type each method takes.

## Server requirement

Client 0.8.0 requires compatibility 4.1 or a later revision of 4. It sends
only the item fields, which a 4.0 server cannot read, so it rejects Server
0.14.0-dev.2 during installation selection and again at discovery. Keep
Client 0.7.0 for that server.

The previous development checkpoint `0.14.0-dev.3` also advertises
revision 1 but contains only the four TCP fixture changes. Use the
complete `0.14.0-dev.4` protocol or a server built from the final
revision 1 sources. Do not mix the two checkpoints.

## What has been checked

Portable tests call all 86 methods over gRPC against a local test peer. For
each of the 91 inputs they compare the bytes sent with a request written by
hand, and check that the object field is absent. They do not run
SpatialAnalyzer. No licensed check of these changed inputs has run from this
client on either release.

## Relationship methods

`BriosaClient` has all 45:

- `GeomRelationshipReuseIgnoredInputPointsAsync`
- `GetGeomRelationshipAutoVectorsAsync`
- `GetGeomRelationshipCardinalPointsAsync`
- `GetGeomRelationshipCriteriaAsync`
- `GetGeomRelationshipMeasuredAvgPointAsync`
- `GetGeomRelationshipMeasuredGeometryAsync`
- `GetGeomRelationshipNominalAvgPointAsync`
- `GetGeomRelationshipNominalGeometryAsync`
- `GetGeomRelationshipPointListAsync`
- `GetGeomRelationshipProjectionPlaneAsync`
- `GetPipeRelationshipCutStatusAsync`
- `GetPipeRelationshipPropertiesAsync`
- `GetPipeRelationshipWeightsAsync`
- `GetRelationshipProjectionOptionsAsync`
- `GetRelationshipReportingFrameAsync`
- `GetRelationshipSubSamplingOptionsAsync`
- `GetRelationshipToleranceScalarTypeAsync`
- `GetRelationshipToleranceVectorTypeAsync`
- `GetRelationshipTypeAsync`
- `GetRelationshipWeightingAsync`
- `MakePipeFittingRelationshipAsync`
- `MakePipeRelationshipCutAsync`
- `PipeRelationshipForceCutToFrameAsync`
- `SetGeomRelationshipAutoVectorsNominalAvnAsync`
- `SetGeomRelationshipCardinalPointsAsync`
- `SetGeomRelationshipCriteriaAsync`
- `SetGeomRelationshipMeasuredGeometryAsync`
- `SetGeomRelationshipNominalGeometryAsync`
- `SetGeomRelationshipProjectionPlaneAsync`
- `SetObjectToObjectDirectionRelationshipFitConstraintsAsync`
- `SetPipeRelationshipSegmentPropertiesAsync`
- `SetRelationshipAutoVectorsFitAvfAsync`
- `SetRelationshipDesiredMeasCountAsync`
- `SetRelationshipFitConstraintsScalarTypeAsync`
- `SetRelationshipOrientationFitConstraintsVectorTypeAsync`
- `SetRelationshipPositionFitConstraintsVectorTypeAsync`
- `SetRelationshipProjectionOptionsAsync`
- `SetRelationshipReportOptionsAsync`
- `SetRelationshipReportingFrameAsync`
- `SetRelationshipSubSamplingOptionsAsync`
- `SetRelationshipToleranceScalarTypeAsync`
- `SetRelationshipToleranceVectorTypeAsync`
- `SetRelationshipVoxelCloudDisplayAsync`
- `SetRelationshipWeightingAsync`
- `ShowHideRelationshipWatchAsync`

## Calibration appliance node methods

`RobotCalibrationApplianceNodeOperations` has all 21:

- `ClearCalibrationApplianceNodeTrapManagerRequestsAsync`
- `ConnectDisconnectCalibrationApplianceNodeAsync`
- `EnableDisableCalibrationApplianceNodeInstrumentAutoPointAsync`
- `EnableDisableCalibrationApplianceNodeTrapManagerAsync`
- `GetCalibrationApplianceNodeIntegerValueAsync`
- `GetCalibrationApplianceNodeRealValueAsync`
- `GetCalibrationApplianceNodeStatusAsync`
- `SetCalibrationApplianceNodeCalibrationApplianceIpAddressAsync`
- `SetCalibrationApplianceNodeDisplayRobotAsync`
- `SetCalibrationApplianceNodeInstrumentAsync`
- `SetCalibrationApplianceNodeInstrumentDwellTimeAsync`
- `SetCalibrationApplianceNodeIntegerValueAsync`
- `SetCalibrationApplianceNodeMeasurementFrameAsync`
- `SetCalibrationApplianceNodeMeasurementOffsetTransformAsync`
- `SetCalibrationApplianceNodeMeasurementPointGroupAsync`
- `SetCalibrationApplianceNodeMeasurementProfileAsync`
- `SetCalibrationApplianceNodeMeasurementTargetAsync`
- `SetCalibrationApplianceNodeRealValueAsync`
- `SetCalibrationApplianceNodeTrappingNodeIdAsync`
- `SkipCalibrationApplianceNodeMeasurementAsync`
- `UpdateCalibrationApplianceNodeDisplayRobotJointsAsync`
