# Briosa .NET client

`Briosa.2024.1.0508.5` is the asynchronous .NET client for the open-source
[Briosa](https://github.com/spatialanalyzer/briosa) SpatialAnalyzer bridge.
It provides an idiomatic lifecycle API and handwritten MP methods alongside
generated gRPC types.

The package does not include SpatialAnalyzer, the SA SDK, or a license. The
current package targets SpatialAnalyzer `2024.1.0508.5` exactly and .NET 10 on
Windows x64. Its full protocol identity is pinned in
[`protocol.lock.json`](https://github.com/spatialanalyzer/briosa-dotnet/blob/0474e2ba70ebc6a61749c8214d6ef573f8df0a79/targets/2024.1.0508.5/protocol.lock.json).

## Moving to Client 0.8.0

Client 0.8.0 changes the signatures of 90 methods. Their names stay the
same. Rebuild every application that calls these methods after updating
its arguments and the type of the TCP fixture result.

On 86 methods, 91 inputs that name a relationship, event, dimension, scale
bar, chart, SA report, report template, watch window or calibration
appliance node now take a `CollectionItemName`. They include the
`itemsToReport` list of `AppendItemsToSaReportAsync`, the
`geometryRelationships` list of `LocateInstrumentBestFitNominalGeometryAsync`
and the optional `saReportTemplate` of `MakeNewSaReportAsync`. The
`itemsToReport` list of `DefineReportTemplateAsync` has the same name and
still takes `CollectionObjectName` entries. Its `reportTemplateName` also
remains a `CollectionObjectName`. Check each method signature before
changing a reference. Parameter names, defaults and all other inputs are
unchanged. Choose the `ItemType` by name
and never cast an `ObjectType`, because the numbers differ. See
[Item references](https://github.com/spatialanalyzer/briosa-dotnet/blob/main/docs/item-reference-migration.md) for every method and the code change.

Four TCP fixture methods change too, for 95 changed inputs in all.
`ConstructTcpFixtureAsync` takes and returns a `CollectionItemName`.
`AddNominalPointToTcpFixtureAsync`, `CalculateTcpFixtureUncertaintiesAsync`
and `GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixAsync` take one. Use
`ItemType.TcpFixture`. See
[TCP fixture references](https://github.com/spatialanalyzer/briosa-dotnet/blob/main/docs/tcp-fixture-item-migration.md) for the code change
and for what to do if a call fails after the command runs.

A single object or item that a method returns must include a nonblank
collection and name, a type defined for this target and consistent
retrieval details. If a successful reply breaks this rule, the method
throws `BriosaProtocolException`. A valid completion reaches
`onMpCompletion` first, if you pass one. The server reported that the
command ran, and the client does not repeat it. See
[results and nullability](https://github.com/spatialanalyzer/briosa-dotnet/blob/main/targets/2024.1.0508.5/docs/design/v1-public-api-contract.md#results-and-nullability).

The server can also reject a TCP fixture result after the MP command
succeeds. This happens when SpatialAnalyzer returns the fixture without
its type. It also happens when Client 0.7.0 calls
`ConstructTcpFixtureAsync` on a server that declares 4.1 and the result is
a TCP fixture, which an object reference cannot name. The method then
throws `BriosaOperationException` and does not call `onMpCompletion`. The
exception reports `ExecutionDisposition.Completed` and
`ReplayGuidance.DoNotReplay`, so the command may already have changed the
job. Inspect the job instead of calling the method again, even after you
upgrade or roll back the client or server. Other failures can report
other values, so check `ExecutionDisposition` and `ReplayGuidance` before
you act.

Client 0.8.0 requires a server for the same exact SpatialAnalyzer release
that declares compatibility 4.1 or a later revision of 4. It checks during
installation selection and again at live discovery. It rejects a server
that declares 4.0, such as Server 0.14.0-dev.2, and Server 0.13.1 and
earlier. Keep Client 0.7.0 for a server that declares 4.0. Portable tests
cover every changed input. No licensed check of these changes has run from
this client on either target.

## Moving to Client 0.7.0

**Server 0.14.0** is the matching release for Client 0.7.0. The client
requires the same exact SpatialAnalyzer release and compatibility
major 4, revision 0 or later. If you use **Server 0.13.1, keep Client 0.6.0**.
You can install both server versions side by side. Each client selects
a compatible server.

### Rebuild machine references

Set both members of every `CollectionMachineId`. For example, if machine
zero is the one you intend to address, write
`new CollectionMachineId { CollectionName = "Robots", MachineId = 0 }`.
Use the actual collection and ID from your job.

`MachineId` is a required `int`. Omitting it in a new initializer causes
`CS9035`. The default `System.Text.Json` reader throws `JsonException`
when the property is missing. A caller already compiled against 0.6.0
can still send zero for an omitted ID. Rebuild callers and check stored
input before upgrading. Do the same for objects built by reflection,
where the compiler cannot check the initializer.

Supply a nonblank collection name and an explicit ID on every instrument
and machine reference, including entries in a list. Set all three vector
coordinates, all six distances, three modes and two flags in proximity
settings, and the scale in a world transform. An explicit zero, `false`
or unit scale counts as supplied. Omit an optional outer argument only
when the operation permits it.

### Choose how to handle a failed read

`GetRelationshipAssociatedDataAsync` still requires all five outputs.
`GetRelationshipAssociatedDataWithRetrievalsAsync` accepts a per-call
`allowPartialResults` flag. A refused list is `null` and has a failed
retrieval row. A retrieved list can be empty. Only the documented
points-only result can succeed with missing lists.

A call refused on a retired worker can report `sdk-recovery-required`,
`NotStarted`, `WorkerReplacement` and `MayReplay`. These describe the
refused call alone. A previous call may have started with an unknown
outcome. Follow its own replay guidance. Check SDK state before requesting
recovery and respect an operator hold. The client never repeats either call.

## Package Identity

The NuGet package and assembly are both named `Briosa.2024.1.0508.5`.

### Install Client 0.8.0

To install Client 0.8.0 from NuGet.org, run this in your application project.

```powershell
dotnet add package Briosa.2024.1.0508.5 --version 0.8.0
```

Client 0.8.0 targets the corrected Server 0.14.0 build for SpatialAnalyzer
`2024.1.0508.5`. It requires compatibility 4.1 or a later revision of 4.
For development use the full `0.14.0-dev.4` checkpoint or its successor.
The intermediate `0.14.0-dev.3` reports 4.1 but lacks 91 of the item inputs.

If you tested a local build, check which package your project resolved.
NuGet can reuse a cached package with the same name and version. Give
local builds a unique suffix as shown below. If you pin a prerelease
server such as `0.14.0-dev.4`, set `AllowPrerelease = true` in
`BriosaServerSelection`.

Client 0.7.0 targets Server 0.14.0 and accepts compatibility 4.0. Use it
with a server that declares 4.0, such as Server 0.14.0-dev.2. For Server
0.13.1, use Client 0.6.0. See the
[0.6.0 migration notes](#breaking-changes-in-060) when moving from 0.5.2.

### Test a local build

Record your project's current package reference and server selection so you
can restore them after the trial. Pack Client 0.8.0 from
`targets/2024.1.0508.5/` with a unique suffix.

```powershell
dotnet pack src/Briosa.Client/Briosa.Client.csproj -c Release -o artifacts/local-package --version-suffix local.1
```

Then add the package folder to your project's package sources, next to the feeds
that supply its dependencies. Add a `briosa-local` entry to the `nuget.config`
in your project's folder, or create the file with this content. Without a
`<clear />`, it keeps the feeds of your other NuGet configuration files, such as
nuget.org:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="briosa-local" value="C:\path\to\briosa-dotnet\targets\2024.1.0508.5\artifacts\local-package" />
  </packageSources>
</configuration>
```

Finally, add that version from your project. Don't pass the folder with
`--source` instead: that replaces your feeds for the restore, so any package
that isn't already cached fails with `NU1101`.

```powershell
dotnet add package Briosa.2024.1.0508.5 --version 0.8.0-local.1
```

Use a new suffix, such as `local.2`, for each rebuild.

After testing, restore the package reference and server selection you
recorded. For example, if you started with Client 0.7.0 and a server on
contract 4.0, restore the 0.7.0 reference.

```powershell
dotnet add package Briosa.2024.1.0508.5 --version 0.7.0
```

If your project originally used the published Client 0.8.0 with a server
on contract 4.1, restore that version instead.

```powershell
dotnet add package Briosa.2024.1.0508.5 --version 0.8.0
```

If you added the package only for the trial, remove the reference.

```powershell
dotnet remove package Briosa.2024.1.0508.5
```

Then remove the `briosa-local` entry, or the file if you created it, and run
`dotnet restore`. A local package reference can keep working from the cache
even after you remove the feed. On another machine it can fail to restore or
cause `NU1603` if NuGet substitutes 0.8.0 for the missing local build.

Exact SpatialAnalyzer targets use separate package and assembly identities,
while application code continues to use the stable `Briosa` namespace. An
application that must reference several target packages can isolate
their otherwise matching public names with .NET assembly aliases; there is no
universal runtime target selector. Both reviewed SA targets are maintained
independently in this repository.

## Breaking changes in 0.6.0

Client 0.6.0 changes two method signatures, the defaults of five optional
arguments and how a `Vector` is built. Rebuild every application and
library that calls `CreatePictureCalloutAsync` or
`LrApdisActivateMcmCalibrationAsync`. Client 0.5.2 is the previous release.

### Changed signatures

Client 0.5.2 declared the two methods this way.

```csharp
public Task CreatePictureCalloutAsync(
    CollectionItemName destinationCalloutView,
    CollectionItemName pictureName,
    double viewXPosition = 0.4,
    double viewYPosition = 0.6,
    int scaleImagePercent = 100,
    CollectionItemName? objectForCalloutAnchorPoint = null,
    Action<MpCompletion>? onMpCompletion = null,
    CancellationToken cancellationToken = default)

public Task<string> LrApdisActivateMcmCalibrationAsync(
    CollectionInstrumentId instrument,
    string calibrationName = "",
    int calibrationId = -1,
    Action<MpCompletion>? onMpCompletion = null,
    CancellationToken cancellationToken = default)
```

Client 0.6.0 declares them this way.

```csharp
public Task CreatePictureCalloutAsync(
    CollectionItemName destinationCalloutView,
    CollectionItemName pictureName,
    double viewXPosition = 0.4,
    double viewYPosition = 0.6,
    int? scaleImagePercent = null,
    CollectionItemName? objectForCalloutAnchorPoint = null,
    Action<MpCompletion>? onMpCompletion = null,
    CancellationToken cancellationToken = default)

public Task<string> LrApdisActivateMcmCalibrationAsync(
    CollectionInstrumentId instrument,
    string? calibrationName = null,
    int? calibrationId = null,
    Action<MpCompletion>? onMpCompletion = null,
    CancellationToken cancellationToken = default)
```

`scaleImagePercent` and `calibrationId` change from `int` to `int?` in
place. A binary compiled against either 0.5.2 signature can throw
`MissingMethodException` when it runs with Client 0.6.0, even when its call
passes an integer. Recompiling against Client 0.6.0 binds the call to the
new signature. If you assign either method to a delegate, change the
delegate's corresponding parameter to `int?` or forward the call through a
lambda. A call through a custom delegate uses the optional defaults
declared by that delegate. To omit the fields, also change the delegate's
defaults for the affected arguments to `null`.

### Changed defaults

After you recompile a direct call, omitting an argument in this table
leaves its field out of the request. Passing `null` has the same effect.
Client 0.5.2 sent the value shown. Pass that value explicitly to keep
sending it.

| Method | Argument | Sent on omission by 0.5.2 |
| --- | --- | --- |
| `ConstructPointGroupsFromVectorGroupsAsync` | `optionalGroupNameSuffix` | `""` |
| `ConstructPointsAtIntersectionOfPrincipalObjectAxesAndSurfacesAsync` | `pointSuffix` | `""` |
| `CreatePictureCalloutAsync` | `scaleImagePercent` | `100` |
| `LrApdisActivateMcmCalibrationAsync` | `calibrationName` | `""` |
| `LrApdisActivateMcmCalibrationAsync` | `calibrationId` | `-1` |

An explicit value is sent as supplied, including `""`, `0` and `-1`. The
calibration name and ID are independent. A call that passes only a name now
omits the ID. Pass `calibrationId: -1` with the name to send the pair that
Client 0.5.2 sent.

For the two integer arguments, the C# literal `default` now omits the
field. Pass `0` or `default(int)` to send zero.

The two suffix methods keep their compiled signatures, so a binary compiled
against 0.5.2 still runs. Where it omitted a suffix, it keeps sending the
empty string embedded at compile time until you recompile it.

### Vector coordinates

`Vector` requires `X`, `Y` and `Z`. Both `new Vector(0, 1, 2)` and
`new Vector { X = 0, Y = 1, Z = 2 }` supply all three. A bare
`new Vector()`, a bare target-typed `new()` and a partial initializer no
longer compile. `Vector` no longer satisfies a `where T : new()`
constraint. Change such a factory to accept a `Func<T>` and pass one that
builds a complete `Vector`.

Include every coordinate in JSON, including zeros. With the default .NET 10
`System.Text.Json` settings, reading a `Vector` with a missing coordinate
throws `JsonException`. The check happens when the JSON is read, so an
application compiled against 0.5.2 that runs with Client 0.6.0 gets the
same exception without being rebuilt.

### Server versions for omitted inputs

Client 0.6.0 requires Server 0.10.0 or later, as Client 0.5.2 does, and
pins the same protocol checkpoint `0.10.1-dev.1`. Server 0.10.0 and later
accept each of the five arguments above when it is omitted and leave the
matching MP argument unset. Omitted relationship lists need Server 0.13.1.
See [Relationship lists in 0.5.2](#relationship-lists-in-052). Geometry
extraction with bounding points exists in the SA 2026 package only.

### What has been checked

The client's own tests read the request built for each case. With omission
and with `null`, all five fields were absent. Each explicit value tested
was present as supplied, including `""`, `0`, `-1` and `100`. These tests
run without SpatialAnalyzer and show what the client sends.

Licensed checks called the server directly on SpatialAnalyzer
`2024.1.0508.5`. Both suffix operations returned MP code 2, which reports
success, with the suffix argument left unset and with `""` supplied.
Group names matched after removing their source prefixes. Point names
matched in different groups. Neither comparison establishes identical full
names. The checks did not cover nonempty suffixes.

The picture scale and both calibration selectors are unverified on this
target. No licensed check has compared an omitted picture scale with an
explicit 100 percent. No calibration check has run, and one needs Nikon
Metrology Laser Radar hardware. Pass `scaleImagePercent: 100`, or the
calibration name and ID your application sent before, when you need the
request that Client 0.5.2 produced.

### Optional inputs awaiting licensed verification

- The picture callout scale needs a disposable view containing a picture.
  Compare omission and an explicit 100 percent on separate new callouts.
  Record the observed scales. This check has not run.
- Both LR APDIS calibration selectors remain at risk. No hardware check has
  run. On a separately authorized Nikon Metrology Laser Radar test station,
  have the operator record the current calibration and identify a known
  test calibration. In a scratch job, call `LrApdisActivateMcmCalibrationAsync`
  with just the name, just the ID, then neither selector. After each call,
  compare the returned name with the application's active calibration.
  Stop on an unexpected result and have the operator restore and verify the
  original calibration before leaving the station.

## Changes in 0.5.2

You can call `MakeNewSaReportAsync` without a template. If you omit
`saReportTemplate` or pass `null`, the client leaves the field unset.
[Relationship list omissions](#relationship-lists-in-052) require Server 0.13.1.

If an `onMpCompletion` observer throws, its exception reaches you unchanged.
The server has already returned the command result. Check the outcome before deciding whether
to repeat it. Application lookup failures now report the current condition
without an earlier application's owner or generation.

The client recognizes configuration errors (exit 2) and endpoint bind errors
(exit 3) during startup. Servers 0.10.0 through 0.13.0 use exit 2 only for invalid
observability settings. Server 0.13.1 adds the broader configuration checks
and exit 3. An occupied port on Server 0.13.0 can still give
`server-process-exited`.

## Usage

```csharp
using Briosa;

await using var briosa = new BriosaClient();
await briosa.StartAsync();

string workingDirectory = await briosa.GetWorkingDirectoryAsync();
```

Construction is dormant. By default, `StartAsync()`:

1. Locates and launches the matching local Briosa server on an owned loopback
   endpoint.
2. Starts a disconnected SA SDK generation.
3. Launches a fresh SpatialAnalyzer application.
4. Connects the SDK and verifies exact identity and MP readiness.

`BriosaStartOptions` can select a control-plane-only startup or connect to an
eligible application that is already running. The application and SDK also have
distinct state, launch, connect, stop, and recovery methods. `StopAsync()` and
`DisposeAsync()` stop the owned server and SDK but never close SpatialAnalyzer.

`BriosaStartOptions.StartupTimeout` bounds the whole `StartAsync()`. A value you
set is always the budget, including an explicit two minutes. Left unset, the
budget is two minutes, which covers the server's default worst case of about
100 seconds for a start that launches SpatialAnalyzer, with a 20-second margin.
With Server 0.10.1 and later, an unset budget then follows the server's own
configuration: at the first discovery of the server, the client takes the
startup allowance that the server publishes for the selected phases and makes
the budget the longer of two minutes and that allowance plus 20 seconds, counted
from the start of the call. It only ever grows, and a start whose two minutes
have already run out is not extended
([shared rule](https://github.com/spatialanalyzer/briosa/blob/main/docs/architecture/client-library-behavioral-contract.md#startup-budget-from-published-lifecycle-bounds)).
Once the server has published that allowance, the client also checks the
budget, set or not, against the clock before each startup request, so no step
starts after the deadline; a step that fails after it reports `startup-timeout`
with that failure as `InnerException`. A start that failed then keeps MP
commands refused until the client is stopped and started again.
With Server 0.10.0, which publishes no allowance, the budget stays two minutes:
if you raise that server's `Briosa:Worker:StartupTimeout`,
`Briosa:Worker:ReadinessProbeTimeout`, or
`Briosa:SpatialAnalyzer:ApplicationStartupTimeout`, raise the client budget too;
the [public API contract](https://github.com/spatialanalyzer/briosa-dotnet/blob/main/targets/2024.1.0508.5/docs/design/v1-public-api-contract.md#startup-and-lifecycle-time-budgets)
shows how to size it. Lifecycle methods add no deadline of their own. If the
budget expires or you cancel while the server is starting or connecting the
SDK, read the SDK state before retrying: the server finishes a step it has
already accepted, so the SDK can still become ready
([spatialanalyzer/briosa#315](https://github.com/spatialanalyzer/briosa/pull/315)).
A second lifecycle call meanwhile fails with
`sdk-lifecycle-transition-in-progress`: refresh state and retry later. A start
that fails before the client owns the server it launched stops that server
itself; once the client owns it, a later `StopAsync()` or `DisposeAsync()` stops
it. Each close is attempted once. If the server close is the only failure to
report, the caller receives that error. A later stop or disposal does not retry
it.

After `StartAsync` rejects a `StartupTimeout` of 4,294,967,295 whole
milliseconds or more, a later start with valid options can run and
`DisposeAsync` no longer rethrows that error. A stop or disposal waiting for a
faulted start still attempts both closes.

The client retains lifecycle generations and supplies RPC guards automatically.
Typed lifecycle failures, compatibility failures, ambiguous MP completion, and
replay guidance remain distinct. The client never automatically replays an MP
operation. `BriosaOperationException.MpExecution` carries the MP state, result
code, and output retrievals of a failure that relates to the MP command, and
`OperationFailureKind.SdkCallFaulted` reports an SDK call that threw, with its
phase in `ExecutionDisposition`.

`GetServerSnapshotAsync()` reports the server's admission profile and policy
fingerprint, and each admitted operation's risk flags, duration class,
validation status, and admission. `GetDeniedOperationsAsync()` returns the
operations the policy denies, with the reason, and the admission profile and
policy fingerprint the listing was taken under; it never makes them callable.

With Server 0.10.1 and later, discovery and policy denials say more. Against
Server 0.10.0, which sends none of this, each value below is `null` or
`Unknown`, and everything else behaves as in client 0.5.0:

- `BriosaServerSnapshot.LifecycleBounds`: the server's lifecycle wait
  allowances, each an optional `TimeSpan` (`null` when the server sent none or
  zero, never unbounded), and the host's graceful shutdown bound as
  `Unavailable`, `Finite`, or `Unbounded`.
- `BriosaServerSnapshot.ConfiguredInteractionMode`: the SpatialAnalyzer
  interaction mode the server is configured to set after each Connect. It is the
  server's configuration, not the mode SpatialAnalyzer is using now.
- `BriosaOperationCapability.RequestOptions`: each operation's reviewed request
  options, the request fields that turn on operator UI or leave work running,
  with what the policy decides for each one alone. `null` means the server did
  not describe them; an empty list means none apply. The client never checks a
  request against them; the server decides each call.
- `PolicyDenial` on `BriosaOperationException`, on a denied
  `BriosaOperationCapability`, and on an `OperationRequestOption`: which policy
  step denied (`PolicyDenialRule`), the denied risk flag, the admission profile,
  or the request field the server attributed the denial to. It never changes the
  failure's `Kind` or the capability's `Admission`, and the exception carries it
  only when its `Kind` is `PolicyDenied`. A value this client does not
  recognize, including a flag name, maps to an `Unknown` member and never fails
  discovery.

The new members take no part in the equality or hash code of
`BriosaServerSnapshot` and `BriosaOperationCapability`, and `ToString()` shows
them only when the server sent them, so both records compare, hash and print as
in client 0.5.0. Reflection-based serializers, and other code that enumerates
their members, do see the new members, so a reader that rejects unknown members
needs updating. Code that enumerates public members also sees
`BriosaOperationException.PolicyDenial` and the added properties on
`Briosa.Client.Transport.GetServerInfoResponse`, `OperationCapability` and
`OperationError`.

Client 0.7.0 distinguishes caller
restrictions in `BriosaOperationException.PolicyDenial`. For `CallerProfile`,
read `CallerAdmissionProfile`. For `CallerFlag`, read `CallerDeniedFlag`
(`Unknown` for an unrecognized flag). Both are `null` when absent.
`RequestOptionField` names the option involved, if any. `AdmissionProfile`
and `DeniedFlag` describe server policy, as does discovery. The client
does not send a caller restriction.

See the [Briosa documentation](https://briosa.dev/api/dotnet)
for the client API overview. The target-specific source and locked protocol define
this package's exact API.

### Inputs the server requires

The compiler checks required parameters and `required` members. The server
also checks combinations of inputs and list contents. Its requirements can
vary by server version. Where you want the identity transform, pass
`Transform.Identity`. The
[Client 0.5.0 migration guide](https://github.com/spatialanalyzer/briosa-dotnet/blob/main/docs/client-0.5-migration.md) lists every
input that became required in 0.5.0.

The server requires a nonempty list for each argument in this table.

| Method | Required lists |
| --- | --- |
| `LocateInstrumentGroupToSurfaceQuickFitAsync` | `otherObjectsToTransform` |
| `FeatureInspectionAutoFilterAsync` | `pointNames`, `groupNames`, `cloudNames`, and `featureCheckNameList` |
| `AutoFilterPointsGroupsCloudsToSurfaceFacesAsync` | `points`, `groups`, and `clouds` |
| `CreatePointsToObjectsMapAsync` | `points` and `groups` |
| `SetPointsToPointsRelationshipAssociatedDataAsync` | `nominalPoints` and `actualPoints` |

An empty required list is still sent, and the server rejects it with a
`BriosaOperationException` whose `Kind` is `Validation` and whose
`ExecutionDisposition` is `NotStarted`, so nothing runs in SpatialAnalyzer.
Passing `null` for a required list either raises `ArgumentNullException`
locally or leaves the list out for the server to reject.

`LocateInstrumentsUsmnAsync` keeps both of its optional inputs. An omitted or
empty `excludedGroups` list is sent empty, and the server then runs USMN without
that setting. An omitted `nominalsGroup` is left out, and an empty name is sent
blank, which SpatialAnalyzer documents as no nominals group.

### Relationship lists in 0.5.2

Client 0.7.0 can omit these lists with Server 0.14.0, and Client 0.8.0 with
any server it accepts. Clients 0.5.2 and 0.6.0 can do so with Server
0.13.1. Earlier servers require every list.

To update only the point groups on a relationship, call
`await client.SetRelationshipAssociatedDataAsync(relationship, pointGroups: [group]);`.
Supply at least one of `individualPoints`, `pointGroups`, `pointClouds`
and `objects`. Omit a list or pass `null` to leave it out of the request.
An empty sequence is sent and rejected even when `ignoreEmptyArguments`
is `true` (the default). Existing positional calls keep their argument order.

See the [shared client behavior](https://github.com/spatialanalyzer/briosa/blob/main/docs/architecture/client-library-behavioral-contract.md#reviewed-fixed-defaults)
for the rules on required inputs.

### Reading relationship data with unavailable lists

Server 0.14.0 reports `FixturePending` in `ValidationStatus` for this operation
while the opt-in case awaits licensed validation. A filter that keeps only
operations with no recorded gap omits the strict read too. The status does
not change admission.

`GetRelationshipAssociatedDataAsync(relationship)` remains strict. To inspect
all five output rows, use `GetRelationshipAssociatedDataWithRetrievalsAsync`,
added in Client 0.7.0. Pass `allowPartialResults: false`
to require every output or opt in for one call as shown here.

```csharp
RelationshipAssociatedDataWithRetrievals data =
    await client.GetRelationshipAssociatedDataWithRetrievalsAsync(
        relationship, allowPartialResults: true, cancellationToken: cancellationToken);

foreach (var row in data.OutputRetrievals)
{
    Console.WriteLine($"{row.FieldName} {row.State} {row.DiagnosticCode}");
}

if (data.PointGroups is { } groups)
{
    Console.WriteLine($"Retrieved {groups.Count} groups");
}
```

On Server 0.14.0, an opted-in MP code 2 read can
return the type and individual points when all three other getters refuse
their lists. In that case `PointGroups`, `PointClouds` and `Objects` are `null`.
Their rows report `Failed` with `sdk-output-getter-refused`. A retrieved empty
list is an empty collection. The completion observer still reports `Succeeded`
and code 2. MP code 4 still requires all outputs.

A strict read of that case throws `BriosaOperationException` with kind
`OutputRetrievalFailure`. The client rejects older servers during
selection or discovery. It never retries or falls back to another read.
See the [shared client contract](https://github.com/spatialanalyzer/briosa/blob/52fa80ae90d438445c5a9d9b1d7e988d4055ec97/docs/architecture/client-library-behavioral-contract.md#opting-in-to-incomplete-relationship-data).

### Partial success

For most methods, MP code 4 (PARTIAL SUCCESS) means the command did its work but
not its full intended effect. The method never retries it, and it returns its
outputs when all of them are retrieved. Four methods, listed below, report
code 4 as a failure instead. Pass the optional `onMpCompletion` observer to see
how a call completed:

```csharp
MpCompletion? completion = null;
string directory = await briosa.GetWorkingDirectoryAsync(
    onMpCompletion: value => completion = value);
bool partial = completion?.State == MpExecutionState.PartialSuccess;
```

If an output can't be retrieved after code 4, the method throws
`BriosaOperationException`, and the observer doesn't run. The exception's `Kind`
depends on what went wrong:

- `OutputRetrievalFailure` when an output's SDK getter returned no usable value,
  or when the worker couldn't deliver the result, for example because an output
  was too large;
- `SdkCallFaulted` when an output's SDK getter threw.

With either kind, the exception's `MpExecution` still has `State`
`PartialSuccess` and `MpResultCode` 4. Its `OutputRetrievals` are the per-output
states the server reports. They don't always identify the getter that failed:
when the worker can't deliver a result, every output can be marked failed.

For these four methods, code 4 throws `BriosaOperationException` whose `Kind` is
`MpFailure`, with code 4 in its `MpExecution`, and the observer doesn't run:

- `ConstructPointFromSurveyTargetCenterAsync` and `SetReportOptionsForObjectAsync`,
  because the SA 2024 documentation says code 4 leaves their work undone;
- `OpenSaFileAsync` and `OpenTemplateFileAsync`, by maintainer decision
  ([spatialanalyzer/briosa#351](https://github.com/spatialanalyzer/briosa/issues/351)):
  the SA 2024 documentation doesn't list code 4 for them, and a false success
  that discards the open job would be worse than a false failure.

If `onMpCompletion` throws, its exception reaches the caller unchanged, even
when it is a gRPC exception. The MP command has already completed on
SpatialAnalyzer. The client never retries it and returns no operation result.

The observer comes just before the `CancellationToken`, so pass the token by
name when you leave the observer out. See the
[Client 0.5.0 migration guide](https://github.com/spatialanalyzer/briosa-dotnet/blob/main/docs/client-0.5-migration.md) for the
other 0.5.0 changes.

## Server selection

Applications select a server independently of their protocol generation pin.
On Windows x64, discovery reads Registry64 installation hints, committed
canonical stores, explicit search roots, and supported local layouts. It validates
receipts and manifests, filters for the exact SA target and a compatible server
release, and selects the highest compatible stable release. No internet access is
needed.

Client 0.8.0 pins `0.14.0-dev.4`. It requires compatibility 4.1 or a later
revision of 4, including live discovery. Client 0.7.0 targets Server 0.14.0,
pins `0.14.0-dev.2` and requires 4.0 or a higher revision of 4. The exact
target and the running server must agree with the selected installation.
Older servers fail before launch, even with an explicit pin.

The published 0.5.x and 0.6.0 packages work with Servers 0.10.0 through
0.13.1 on this target. They cannot select Server 0.14.0. Client 0.6.0
uses protocol checkpoint `0.10.1-dev.1`.

Server 0.13.1 is available for this target and works with Clients 0.5.0
through 0.6.0. It accepts a relationship update that omits unused lists. It
reports an invalid configuration with exit 2 and an endpoint it cannot bind
with exit 3. Its protocol messages and fields are unchanged from Server
0.13.0. See the
[Server 0.13.1 release notes](https://github.com/spatialanalyzer/briosa/releases/tag/v0.13.1).

No client release accompanies Server
0.11.0, Server 0.12.0, or Server 0.13.0, and no client package changed. Server
0.13.0 (published 2026-12-08) leaves the public protocol unchanged from Server
0.12.0. Server 0.13.0 adds `Briosa.Cli.exe` to the SpatialAnalyzer 2024.1.0508.5
Windows package. Tests of the 2024 CLI used both a fake server and the packaged
Briosa Server with a fake worker and a simulated SpatialAnalyzer application.
Licensed CLI testing on that target is still pending. On both
targets, Server 0.13.0 builds its protocol descriptors at start-up; this took
about one second longer in an unsigned SA 2026.1.0529.7 before-and-after
measurement on one machine (with signed-package start-up medians of about two
seconds recorded for each target separately in the release notes), well within
the clients' default start-up limit of 120 s. The Server 0.13.0 release run
tested the published clients against the new server with a fake worker; see the
[Server 0.13.0 release notes](https://github.com/spatialanalyzer/briosa/releases/tag/v0.13.0).

Starting with Server 0.12.0 (published 2026-12-04), on both targets the server
reads the connected SpatialAnalyzer version after establishing that the
activated SDK matches the target. If the reading matches, you can leave the
connected SpatialAnalyzer fields in Control Center **Connection setup** empty.
If the server reads a different release, it refuses Connect even when a
matching value was saved. If it cannot recognize the version text, it requires
an independently verified matching version and an evidence reference. Server
0.10.x and 0.11.x require that connected-version evidence before reporting
ready.

Automatic selection first removes incompatible installations. An explicit
version requires an exact match and an executable path limits discovery
to that installation. Both must meet the same compatibility requirements.
For Server 0.9.x, keep published Client 0.4.0.

Starting with Server 0.10.1, a server patch release changes the third number and
keeps working with clients that supported the preceding release on that server
line. A server minor release changes the second number. It can add features
while keeping the same clients, as Server 0.11.0, Server 0.12.0, and Server
0.13.0 do, or it can require a client upgrade. Each release's notes state which
client versions work with it; see the
[server version convention and compatibility table](https://github.com/spatialanalyzer/briosa/blob/main/docs/versioning.md).
Protocol and source pins remain exact build inputs; startup verifies the running
server against its selected installation.

The three robot methods Get Robot Machine Parameter, Start Robot Machine
Interface, and Stop Robot Machine Interface now take a collection/instrument
identity for the MP argument named Machine ID. Supply an instrument ID rather
than a machine ID; other robot methods retain their existing types.

A full server queue returns an overload error with NotStarted, no recovery
action, and MayReplay guidance. The client preserves these separate facts and
never retries automatically. The 64 KiB inbound limit may also produce a
transport size error without typed detail. See the
[authoritative migration guide](https://github.com/spatialanalyzer/briosa/blob/main/docs/development/runtime-redesign-migration.md)
and the [Server 0.10.0 change record](https://github.com/spatialanalyzer/briosa/blob/main/docs/development/contract-major-3.md).

A missing or incompatible explicit choice fails without selecting another
installation. The choice is fixed for the session, including worker recovery.
Prereleases require explicit opt-in. Conflicting manifests for the same release
precedence produce an ambiguity error; identical copies prefer machine, user,
then portable scope and a stable path order. Elevated automatic discovery admits
only protected machine installations.

An `ExecutablePath` pin always has `portable` scope, even if the executable
belongs to a user or machine installation. Include `portable` in `AllowedScopes`
or pin the store installation by `InstallationId` to keep its registered scope.

Elevated automatic discovery reports `server-installation-unprotected` for
each machine installation excluded by the protection check. If that check
alone excluded every candidate, startup reports the same code. A damaged
installation counts as `server-installation-invalid`. An empty store yields
`server-distribution-not-found`.

When the SDK reports `ApplicationNotFound` or `ApplicationAmbiguous`,
`BriosaSpatialAnalyzerException.State` describes the reported condition
(`NotRunning` or `Ambiguous`) with no owner or application generation.

The optional selection settings include an executable path or installation ID,
an exact version, minimum version (inclusive), maximum version (exclusive),
excluded versions, search roots, allowed scopes, and an SA executable path.
Search roots name package stores with a committed `products` directory.
Read-only discovery returns candidates, the selected identity, and rejection codes
without starting Briosa, the SDK, or SA. Detailed paths belong to explicitly
requested diagnostics; installer **Verify/Repair** provides full payload checks.

`BRIOSA_SERVER_PATH` is ignored by default in client 0.2. Use a direct selection
option in new applications. Existing scripts can opt in to the legacy environment
override; an invalid override fails without fallback. Direct selectors take
precedence. Published 0.1.0/0.1.1 packages retain their original behavior.

Custom stores can be registered through the Installer's **Register existing
installations** action or `packages register` command. Alternatively provide a
search root or executable path per application. No machine-wide active server is
selected. Installing several SA releases does not establish concurrent execution:
the server still verifies the activated SDK and connected SA independently.

The [shared selection contract](https://github.com/spatialanalyzer/briosa/blob/main/docs/architecture/installation-selection-and-compatibility.md)
owns these rules and the [compatibility matrix](https://github.com/spatialanalyzer/briosa/blob/main/compatibility/matrix.json)
distinguishes tested pairs from declared forward compatibility.

This example selects Server 0.14.0 once that release is installed. For a
prerelease server, use its full version and set `AllowPrerelease = true`.

```csharp
var selection = new BriosaServerSelection { Version = "0.14.0" };
var report = BriosaInstallations.Discover(selection); // no process launch
await briosa.StartAsync(new BriosaStartOptions { ServerSelection = selection });

```

Use `ExecutablePath`, `InstallationId`, `MinimumVersion`, `MaximumVersionExclusive`,
`ExcludedVersions`, `SearchRoots`, `AllowedScopes`, `AllowPrerelease`,
`SpatialAnalyzerExecutablePath`, and `UseLegacyEnvironmentOverride` as needed.

## Build and test

Run these commands from `targets/2024.1.0508.5/`; each target builds and
packages independently.

```powershell
dotnet restore Briosa.DotNet.slnx --locked-mode
dotnet build Briosa.DotNet.slnx -c Release --no-restore
dotnet test Briosa.DotNet.slnx -c Release --no-build --no-restore
./eng/Test-Conformance.ps1 -ArtifactPath C:\path\to\briosa-client-conformance-0.9.2-sa-2024.1.0508.5-win-x64.zip -ExpectIncompatible
./eng/Test-Conformance.ps1 -ArtifactPath C:\path\to\briosa-client-conformance-0.10.0-sa-2024.1.0508.5-win-x64.zip -LockPath released-conformance.lock.json -ExpectIncompatible
./eng/Test-Conformance.ps1 -ArtifactPath C:\path\to\briosa-client-conformance-0.13.1-sa-2024.1.0508.5-win-x64.zip -LockPath previous-conformance.lock.json -ExpectIncompatible
./eng/Test-CurrentServerConformance.ps1 -SourceTarget C:\path\to\briosa\targets\2024.1.0508.5
dotnet pack src/Briosa.Client/Briosa.Client.csproj -c Release --no-build --no-restore -o artifacts/package
./eng/Test-PackageIdentity.ps1
./eng/Test-PackageConsumer.ps1
```

For `-SourceTarget` use the checkout at the server revision in
`protocol.lock.json`. Unit tests use a fake private transport and a loopback gRPC
test peer. The shared conformance suite runs the
real client and server against a portable fake SDK/application host. Neither
path requires SpatialAnalyzer or a license.

## Protocol regeneration

After locked restore, import the exact protocol artifact through the repository
script:

```powershell
./eng/Import-ProtocolArtifact.ps1 `
  -ArtifactPath C:\path\to\briosa-protocol-0.14.0-dev.4-sa-2024.1.0508.5.zip `
  -Update `
  -SourceChannel source_commit_bootstrap

./eng/Import-ProtocolArtifact.ps1 `
  -ArtifactPath C:\path\to\briosa-protocol-0.14.0-dev.4-sa-2024.1.0508.5.zip
```

Never edit `src/Briosa.Client/Generated` or `protocol.lock.json` by hand.
## Server Logging

Use the optional `BriosaStartOptions.Logging` property to override startup logging:

```csharp
await briosa.StartAsync(new BriosaStartOptions
{
    Logging = new BriosaLoggingOptions
    {
        MinimumLevel = BriosaLogLevel.Debug,
        ConsoleEnabled = false,
        MaxFileSizeMiB = 20,
        RetainedFileCount = 10
    }
});
```

`CategoryLevels`, `FileEnabled`, `FileDirectory`, `MaxAgeDays`, and
`MaxTotalSizeMiB` provide the remaining typed controls. Omitted settings preserve
server configuration. Custom directories must be absolute. The client checks
individual ranges and, when both sizes are supplied, requires
`MaxTotalSizeMiB >= MaxFileSizeMiB`. With one override, the server checks that
relationship against its configured value for the other size. For example, a
500 MiB file limit exceeds a 200 MiB total and works with a 1000 MiB total.

If the owned server exits before discovery completes, `BriosaStartupException.DiagnosticCode`
is `server-configuration-invalid` for exit 2 or `server-endpoint-bind-failed` for
exit 3. Other exits give `server-process-exited`. See [the server version
requirements](#changes-in-052), the [shared startup contract](https://github.com/spatialanalyzer/briosa/blob/main/docs/architecture/client-library-behavioral-contract.md#server-logging-startup-controls)
and [server observability guide](https://github.com/spatialanalyzer/briosa/blob/main/targets/2024.1.0508.5/docs/operations/server-observability.md).

## Compatibility and validation

Client 0.8.0 requires compatibility 4.1 or a later revision of 4. It
rejects Server 0.9.2, 0.10.0, 0.13.1 and 0.14.0-dev.2 before launch. The
first three are its conformance rejection checks. Use the server built from
the pinned source for the positive checks.
Exact SA target, runtime identity, capabilities, and readiness still gate MP calls.

Portable conformance covers lifecycle, identity mismatch, denied capabilities
with the admission profile and the denied listing, typed MP and output failure,
SDK call faults, partial success, deadlines, cancellation, a lifecycle Connect
whose caller stopped waiting, watchdog recovery, SDK loss, and owned-process
cleanup. On the pinned server the fixture also requests `large-result`,
a result of 1,046,528 characters, the server's 1 MiB
worker response budget, received whole. The harness disables Control Center auto-launch and
restores the prior setting afterward. These checks use a fake SDK, without a
SpatialAnalyzer installation or license.

For the relationship arguments that changed in 0.8.0, see the
[item migration guide](https://github.com/spatialanalyzer/briosa-dotnet/blob/main/docs/item-reference-migration.md).
In Client 0.8.0, `GetPipeRelationshipWeightsAsync` takes a `CollectionItemName`
for `relationshipName`. The same argument in `SetPipeRelationshipWeightsAsync`
still takes a `CollectionObjectName`.

Broader licensed runtime coverage and protected runtime CI remain outstanding.
Enterprise Artifactory integration is also unverified. This package remains v0.x;
portable results do not imply v1.0 readiness or validation on physical instruments.

### SA 2024 differences

The facade implements the reviewed 987-operation SA 2024 surface. It omits later
commands and the three scan operations whose SDK bindings are unavailable in
this release. See the authoritative [compatibility record](https://github.com/spatialanalyzer/briosa/blob/v0.6.1/targets/2024.1.0508.5/docs/development/sa2024-compatibility.md)
for the complete command and field differences.

- Run Crib Sheet, Project Objects, and Stop Projection are available. Their
  instrument-dependent runtime validation remains outstanding.
- Surface-face construction takes seven explicit Boolean selectors (planes,
  cylinders, spheres, cones, lines, points, circles).
- Direct CAD Access requires an explicit surface compatibility mode; both QDAS
  operations require the caller's date/time stamp.
- General relationship statistics return Max Deviation without an inferred
  absolute-value guarantee. Cone properties omit cut length; points-to-objects
  statistics omit average deviation; feature-check reporting omits the later
  failed-vectors-only option.
- Enhanced Cloud and the three later system-string choices are absent. Reserved
  wire values stay reserved; remaining choices retain their original numbers.
- Instrument names retain the exact value supplied by the caller. The server
  validates against the 185 reviewed 2024 literals, including `PMT Arm 4m 7 dof`.
