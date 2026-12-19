# Briosa .NET clients

[Documentation](https://briosa.dev/) | [API Reference](https://briosa.dev/api/dotnet) | [First MP Command](https://briosa.dev/docs/getting-started/first-request)

Independent exact-target clients for the [Briosa SpatialAnalyzer bridge](https://github.com/spatialanalyzer/briosa).

| SpatialAnalyzer target | Product and development guide | Server 0.13.1 | Server 0.14.0 with object inputs | Server 0.14.0 with typed item inputs |
| --- | --- | --- | --- | --- |
| 2024.1.0508.5 | [SA 2024](targets/2024.1.0508.5/README.md) | 0.6.0 | 0.7.0 | 0.8.0 |
| 2026.1.0529.7 | [SA 2026](targets/2026.1.0529.7/README.md) | 0.6.0 | 0.7.0 | 0.8.0 |

Client 0.8.0 targets the corrected Server 0.14.0 build for the same exact
SpatialAnalyzer release. It requires compatibility 4.1 or a later revision
of 4. Client 0.7.0 accepts 4.0 or a later revision of 4. Its object
parameters cannot express item-only types such as TCP Fixture.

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
[Item references](docs/item-reference-migration.md) for every method and the code change.

Four TCP fixture methods change too, for 95 changed inputs in all.
`ConstructTcpFixtureAsync` takes and returns a `CollectionItemName`.
`AddNominalPointToTcpFixtureAsync`, `CalculateTcpFixtureUncertaintiesAsync`
and `GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixAsync` take one. Use
`ItemType.TcpFixture`. See
[TCP fixture references](docs/tcp-fixture-item-migration.md) for the code change
and for what to do if a call fails after the command runs.

A single object or item that a method returns must include a nonblank
collection and name, a type defined for the target and consistent
retrieval details. If a successful reply breaks this rule, the method
throws `BriosaProtocolException`. A valid completion reaches
`onMpCompletion` first, if you pass one. The server reported that the
command ran, and the client does not repeat it. See
[results and nullability](docs/design/v1-public-api-contract.md#results-and-nullability).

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

Client 0.8.0 checks the compatibility during installation selection and
again at live discovery. It rejects a server that declares 4.0, such as
Server 0.14.0-dev.2, and Server 0.13.1 and earlier. Keep Client 0.7.0 for
a server that declares 4.0. Portable tests cover every changed input. No
licensed check of these changes has run from this client on either target.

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

## Choosing a client version

Client 0.6.0 has breaking changes for applications built with Client 0.5.2.
Read [Breaking changes in 0.6.0](#breaking-changes-in-060) before you upgrade.

Choose the package for your exact SA installation. Clients 0.5.0 through 0.6.0 work
with Briosa Server 0.10.0, 0.10.1, 0.10.2, 0.11.0, 0.12.0, 0.13.0, and 0.13.1 for the
same exact SpatialAnalyzer release and do not work with Server 0.9.x or earlier.
Clients 0.4.x and earlier do not work with Server 0.10.0 or later; published
Client 0.4.0 rejects Server 0.13.0 before launch. Use Client 0.4.0 with Server
0.9.x.

Server 0.13.1 is available for both targets and works with Clients 0.5.0
through 0.6.0. It completes three features that Client 0.5.2 introduced and
Client 0.6.0 keeps. On both targets it accepts a relationship update that
omits unused lists. On SpatialAnalyzer 2026.1.0529.7 it accepts geometry
extraction without bounding points. On both targets it reports an invalid
configuration with exit 2 and an endpoint it cannot bind with exit 3. Its
protocol messages and fields are unchanged from Server 0.13.0. On a fresh
start, automatic selection chooses Server 0.13.1 when it is the newest
eligible installation for the target. See the
[Server 0.13.1 release notes](https://github.com/spatialanalyzer/briosa/releases/tag/v0.13.1).

No client release accompanies Server 0.11.0, Server 0.12.0, or Server 0.13.0,
and no client package changed. Server 0.13.0 (published 2026-12-08) leaves the
public protocol unchanged from Server 0.12.0. Server 0.13.0 adds
`Briosa.Cli.exe` to the SpatialAnalyzer 2024.1.0508.5 Windows package. Tests of
the 2024 CLI used both a fake server and the packaged Briosa Server with a fake
worker and a simulated SpatialAnalyzer application. Licensed CLI testing on that
target is still pending. On both targets, Server 0.13.0 builds its
protocol descriptors at start-up; this took about one second longer in an
unsigned SA 2026.1.0529.7 before-and-after measurement on one machine (with
signed-package start-up medians of about two seconds recorded for each target
separately in the release notes), well within the clients' default start-up
limit of 120 s. The Server 0.13.0 release run tested the published clients
against the new server with a fake worker; see the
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

Starting with Server 0.10.1, a server patch release changes the third number and
keeps working with clients that supported the preceding release on that server
line. A server minor release
changes the second number. It can add features while keeping the same clients,
as Server 0.11.0, Server 0.12.0, and Server 0.13.0 do, or it can require a
client upgrade. Each release's notes state which client versions work with it;
see the
[server version convention and compatibility table](https://github.com/spatialanalyzer/briosa/blob/main/docs/versioning.md).

Client 0.7.0 pins `0.14.0-dev.2`. Client 0.8.0 pins `0.14.0-dev.4` and
also rejects Server 0.14.0-dev.2. Each package must reject Server 0.9.2,
0.10.0 and 0.13.1 before launch and pass the simulator checks on the
matching development server. Client package versions are independent of the Briosa
server version. See [Releasing](RELEASING.md) for registry publishing and
validation.

Package names include the SA target; application namespaces/imports remain stable.
See each product guide for installation and examples. Run development commands
from the chosen `targets/<exact-sa-release>/` directory. CI validates both products.

SpatialAnalyzer, its SDK, and a license are required separately for real work.
Portable checks do not establish licensed runtime validation. Broader licensed
runtime CI and enterprise Artifactory verification remain outstanding before v1.0
promotion.

The 0.3.0 API naming changes are described in the [MP argument migration guide](docs/mp-argument-name-migration.md).

## Breaking changes in 0.6.0

Client 0.6.0 changes two method signatures, the defaults of five optional
arguments and how a `Vector` is built. Rebuild every application and
library that calls `CreatePictureCalloutAsync` or
`LrApdisActivateMcmCalibrationAsync`. The changes are the same in both
packages. Client 0.5.2 is the previous release.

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
matching MP argument unset. Omitted relationship lists need Server 0.13.1
on both targets. Omitted bounding points for geometry extraction need
Server 0.13.1 and exist on SpatialAnalyzer 2026.1.0529.7 only.

### What has been checked

The client's own tests read the request built for each case. With omission
and with `null`, all five fields were absent. Each explicit value tested
was present as supplied, including `""`, `0`, `-1` and `100`. These tests
run without SpatialAnalyzer and show what the client sends.

Licensed checks called the server directly on SpatialAnalyzer
`2024.1.0508.5` and `2026.1.0529.7`. On each target, both suffix operations
returned MP code 2, which reports success, with the suffix argument left
unset and with `""` supplied.
Group names matched after removing their source prefixes. Point names
matched in different groups. Neither comparison establishes identical full
names. The checks did not cover nonempty suffixes.

The picture scale and both calibration selectors are unverified on each
target. No licensed check has compared an omitted picture scale with an
explicit 100 percent. No calibration check has run, and one needs Nikon
Metrology Laser Radar hardware. Pass `scaleImagePercent: 100`, or the
calibration name and ID your application sent before, when you need the
request that Client 0.5.2 produced.

## 0.5.2

- `MakeNewSaReportAsync` accepts an omitted template.
- You can leave out unused relationship lists on both targets and bounding
  points for geometry extraction on the 2026 target. These omissions need
  Server 0.13.1. Keep supplying those lists when using Server 0.13.0 or
  earlier.
- A completion observer's exception reaches the caller unchanged. Check the
  recorded outcome before deciding whether to repeat any operation.
- Application lookup errors report the current condition. Discovery explains
  when the selected scopes exclude an explicit path and identifies unprotected
  installations separately.
- When a server started by the client exits during startup, exit 2 reports
  `server-configuration-invalid` and exit 3 reports `server-endpoint-bind-failed`.
  Servers 0.10.0 through 0.13.0 use exit 2 only for invalid observability settings.
  Server 0.13.1 adds the broader configuration checks and exit 3.
  On Server 0.13.0, a busy port can still give `server-process-exited`.

## 0.5.1 (for Server 0.10.x)

Client 0.5.1 adds to 0.5.0 without breaking it: applications written for
Client 0.5.0 still compile with Client 0.5.1. It works with Server 0.10.0, 0.10.1, 0.10.2, 0.11.0, 0.12.0, 0.13.0, and 0.13.1. It uses what
Server 0.10.1 adds and works with Server 0.10.0 unchanged, where an unset
startup budget stays at two minutes and each added value below reports that the
server sent nothing:

- with Server 0.10.1 and later, a startup whose
  `BriosaStartOptions.StartupTimeout` is left unset sizes its budget from the
  server's published startup allowance: the longer of two minutes and that
  allowance plus 20 seconds. A timeout you set is always used as is, including
  an explicit two minutes. With Server 0.10.0 the budget stays two minutes;
- with Server 0.10.1 and later, the client also checks the startup budget
  against the clock before each startup request, so no step starts after the
  deadline, and a step that fails after it reports `startup-timeout` with that
  failure as its `InnerException`. A start that failed keeps MP commands
  refused, whatever state the client reads afterwards; stop the client and start
  it again. With Server 0.10.0 only the budget's timer ends a start, and
  readiness alone decides MP admission, as in 0.5.0;
- with Server 0.10.1 and later, the server snapshot reports the server's
  lifecycle wait allowances (`LifecycleBounds`) and the SpatialAnalyzer
  interaction mode it is configured to set (`ConfiguredInteractionMode`), which
  is configuration, never SpatialAnalyzer's live mode;
- with Server 0.10.1 and later, a policy denial carries typed detail
  (`BriosaOperationException.PolicyDenial`): which policy step denied, the
  denied risk flag, the admission profile, or the request field. Denied
  capabilities carry the same detail, and every capability lists its reviewed
  request options (`RequestOptions`, `null` when the server does not describe
  them). None of it changes a failure's kind or a capability's admission;
- the client accepts Server 0.10.0, 0.10.1, 0.10.2, 0.11.0, 0.12.0, 0.13.0, and 0.13.1
  (choosing Server 0.13.1 on a fresh start with automatic selection when it is
  the newest eligible installation for its target; an explicit version or path
  takes precedence), and still checks that the running server matches the
  installation it selected;
- the conformance fixture runs the server's optional `large-result` scenario,
  which shows a 1 MiB result received whole, and conformance runs keep the
  server logs of a failed scenario as a CI artifact.

Apart from those additions, it differs from 0.5.0 in four ways that apply with
every compatible server: three failure cases, each a fix, and what serializers
see:

- a start that fails before the client owns the server it launched stops that
  server itself, whether it ended through its budget, another failure, or
  disposal of the client meanwhile. Client 0.5.0 left that process running when
  the start ended after the server answered discovery but before the client took
  ownership, and in the disposal case `DisposeAsync` also threw
  `ObjectDisposedException`. Once the client owns the server, a failed start
  leaves it to a later `StopAsync` or `DisposeAsync`, which stops it, as before;
- after a start rejected for an out-of-range `StartupTimeout`, a later
  `StartAsync` with valid options works and `DisposeAsync` no longer rethrows.
  The rejection itself is unchanged: 4,294,967,295 whole milliseconds or more
  (about 49.7 days) throws `ArgumentOutOfRangeException` for parameter `delay`.
  A fraction of a millisecond is ignored, so 4,294,967,294.9999 ms is accepted;
- resource cleanup is attempted in full. When one close throws, the other
  resources are still released, and a failed start keeps its own error.
  `StopAsync` and `DisposeAsync` close the transport and the server even when
  the SDK shutdown that comes first fails, and report that failure, or else a
  close failure, once every close has been attempted. A pending start that
  faulted, with any exception, no longer keeps them from closing its session.
  Each close is attempted once. If the server close is the only failure to
  report, the caller receives that error. A later stop or disposal does not
  retry it.
- reflection-based serializers, and other code that enumerates the members of
  `BriosaServerSnapshot` and `BriosaOperationCapability`, see their 0.5.1
  members (`LifecycleBounds` and `ConfiguredInteractionMode`; `PolicyDenial`
  and `RequestOptions`), so a reader that rejects unknown members needs
  updating. Equality, hashing and `ToString()` are unchanged when the server
  sends none of the new values. Code that enumerates public members also sees
  `BriosaOperationException.PolicyDenial` and the added properties on
  `Briosa.Client.Transport.GetServerInfoResponse`, `OperationCapability` and
  `OperationError`.

The product guides describe each addition:
[SA 2024](targets/2024.1.0508.5/README.md#usage),
[SA 2026](targets/2026.1.0529.7/README.md#usage).

## 0.5.0 (for Server 0.10.x)

Clients 0.5.0 through 0.6.0 work with Server 0.10.0, 0.10.1, 0.10.2, 0.11.0, 0.12.0, 0.13.0, and 0.13.1.
Before launch, the client checks that the installation matches the exact SA
target and declares support for this client. It rejects Server 0.9.x and
earlier. Client 0.5.0 breaks source compatibility on purpose in both products;
see the [Client 0.5.0 migration guide](docs/client-0.5-migration.md) for each
change:

- nine operations are removed: eight failed on both exact targets in licensed
  probe sessions, and no operator could complete the ninth;
- ten request defaults changed: six start measurement without waiting for the
  operator (for example `measureImmediately` defaults to `true`), three wait
  for completion or arrival, and one skips a prompt;
- no default or overload fills in an input the server requires: each one is a
  required parameter or a `required` member, with `Transform.Identity` for an
  explicit identity;
- every MP method takes an optional `onMpCompletion` observer before its
  `CancellationToken`, which reports a partial success (MP code 4) without
  changing the return type, except for four methods that report code 4 as an
  `MpFailure`;
- typed failures add `SdkCallFaulted`, MP execution details, and the lifecycle
  caller kinds, and a transport failure without a typed trailer reports
  `transport-<status>` (such as `transport-deadline-exceeded`) instead of
  `grpc-<Status>`;
- discovery reports the admission profile, each operation's classification,
  and a listing of denied operations with the profile and policy fingerprint it
  was taken under;
- four result mappings that failed on every real response are fixed, including
  the quick fit ([#45](https://github.com/spatialanalyzer/briosa-dotnet/issues/45)).

It also includes two changes made since 0.4.0:

- The default `BriosaStartOptions.StartupTimeout` is two minutes instead of 30
  seconds. It is sized from the server's default lifecycle bounds; see
  [startup and lifecycle time budgets](docs/design/v1-public-api-contract.md#startup-and-lifecycle-time-budgets).
  A budget that expires during an RPC raises `BriosaStartupException`
  (`startup-timeout`) instead of `OperationCanceledException`.
- Optional list arguments left at their `null` default are sent as empty lists
  instead of throwing `ArgumentNullException`; see
  [collections](docs/design/v1-public-api-contract.md#collections). The lists the
  server rejects when empty are required parameters in 0.5.0; each product guide
  lists them:
  [SA 2024](targets/2024.1.0508.5/README.md#inputs-the-server-requires),
  [SA 2026](targets/2026.1.0529.7/README.md#inputs-the-server-requires).
