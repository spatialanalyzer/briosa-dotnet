# Briosa .NET v1 public API contract

- Status: Accepted .NET design direction
- Last reviewed: 2026-11-09
- Scope: The target-specific Briosa .NET client packages
- Implementation status: Lifecycle foundation conforming; MP surface expanding

## Purpose and authority

This document records the idiomatic .NET public-API decisions for Briosa v1. It
is the normative design target for the handwritten .NET facade, public domain
types, lifecycle surface, packaging, tests, and documentation.

All first-party clients also implement the authoritative
[client-library behavioral contract](https://github.com/spatialanalyzer/briosa/blob/main/docs/architecture/client-library-behavioral-contract.md).
That central contract owns language-neutral behavior, including MP identity,
presence and fixed defaults, failure semantics, completion ambiguity, replay,
lifecycle safety, runtime ownership, compatibility, capabilities, and shared
conformance. This document owns only their .NET expression and does not repeat
or redefine them.

[SpatialAnalyzer Discussion #6](https://github.com/orgs/spatialanalyzer/discussions/6)
records the completed cross-language review that established this boundary.
The public protobuf contract, handwritten server implementation, runtime
capability registration, and exact target remain authoritative for MP-command
semantics.

## Consumer shape

The ordinary consumer experience should eventually resemble:

~~~csharp
services.AddBriosa(options =>
{
    // Exact configuration remains an architecture decision.
});

public sealed class MainViewModel
{
    private readonly BriosaClient _briosa;

    public MainViewModel(BriosaClient briosa)
    {
        _briosa = briosa;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _briosa.StartAsync(cancellationToken);
    }

    public Task<WorkingFrameProperties> GetWorkingFramePropertiesAsync(
        CancellationToken cancellationToken)
    {
        return _briosa.GetWorkingFramePropertiesAsync(
            cancellationToken: cancellationToken);
    }
}
~~~

`BriosaClient` is registered as a long-lived singleton. It is dormant until
`StartAsync` establishes a verified runtime generation. MP methods are flat,
asynchronous, strongly typed, and recognizable to experienced MP developers.

## Accepted .NET API decisions

### Package and namespace

The first target package is `Briosa.2026.1.0529.7`. Target packages use unique
assembly identities and the stable public namespace `Briosa`.

Generated protobuf and gRPC code is compiled as private transport
implementation. Generated messages, enums, service clients, call objects, and
protocol-identity helpers are not part of the supported NuGet API. A consumer
that needs raw gRPC generates a separate client from the matching published
protocol artifact.

### Facade and command signatures

All MP methods are declared on one handwritten public partial `BriosaClient`
class. Source files may be grouped by MP category, but categories do not appear
in the ordinary call path:

~~~text
BriosaClient.Analysis.cs
BriosaClient.Construction.cs
BriosaClient.File.cs
BriosaClient.Utility.cs
~~~

Each command accepts one ordinary C# parameter for each top-level MP input.
Generated request envelopes never appear in the public signature. A complex
MP-native value remains one parameter represented by a handwritten domain type.

~~~csharp
await briosa.SetPointNotesAsync(
    pointName,
    notes,
    append: true,
    cancellationToken: cancellationToken);
~~~

Every MP method has one optional final `CancellationToken`, preceded by one
optional `onMpCompletion` observer (see [MP completion](#mp-completion-and-partial-success)).
Both are call controls, not MP inputs. A method exposes no per-call gRPC
`Metadata`, `CallOptions`, generated call object, or custom transport option
bag. Because the observer comes first, pass the token by name when you leave
the observer out.

~~~csharp
public Task<string> GetWorkingDirectoryAsync(
    Action<MpCompletion>? onMpCompletion = null,
    CancellationToken cancellationToken = default);
~~~

Remote MP work uses `Task` or `Task<T>`, not `ValueTask`, and has no synchronous
wrapper. There is exactly one public method per MP command.

### C# naming

The central contract defines mechanical command identity. Its C# expression is:

- Convert the exact MP command words to PascalCase without substituting or
  reordering words.
- Retain MP abbreviations but use normal .NET casing, such as `Rms`, `Html`,
  `Sdk`, and `Gdt`.
- Append `Async`.
- Use camelCase parameter names that preserve MP input order, labels, and
  familiar abbreviations as closely as C# permits.
- Record the exact MP command and input labels in XML documentation.

Examples:

~~~text
Construct a Point in Working Coordinates
    -> ConstructAPointInWorkingCoordinatesAsync

Set (or construct) default collection
    -> SetOrConstructDefaultCollectionAsync

Get i-th Collection Name
    -> GetIthCollectionNameAsync
~~~

The exact punctuation, tokenization, reserved-word, and collision algorithm
must be specified and unit-tested before the full command surface is
implemented. V1 provides no aliases.

### Domain values and enums

Public MP-native values and enums are handwritten C# types. Concrete names
follow the MP Editor concept, such as:

~~~csharp
Vector
CollectionObjectName
CollectionItemName
~~~

Immutable record classes are preferred when value semantics fit the MP
concept. Exact MP sentinel values with reviewed domain meaning are represented
by the handwritten type or enum; wire-only sentinels stay private.
`System.Numerics.Vector3` is not the canonical `Vector` because its
single-precision representation may lose MP data.

`Vector` requires `X`, `Y` and `Z` even when a coordinate is zero. The
three-argument constructor supplies all three. An object initializer must
name every coordinate.

`CollectionObjectName` and `CollectionItemName` have separate type enums whose
numbers differ. Select a type by name and never cast between them. An input
confirmed as an item takes `CollectionItemName`, and the client sends only the
item field. It never fills in the older object field or converts one type to
the other. Geometry inputs, and inputs not confirmed as items, keep
`CollectionObjectName`.

For `optionalGroupNameSuffix`, `pointSuffix`, `scaleImagePercent`,
`calibrationName` and `calibrationId`, omission and `null` leave the wire
field absent. An explicit value, including the empty string or zero, sets
the field. Each calibration selector has its own presence.

### Results and nullability

Starting with Client 0.8.0, a single returned object or item must include
a nonblank collection and name, a type defined for that target and
consistent retrieval details. This includes `FocusedItem` in a successful
trapping status read. A stored variable can contain an explicit `Any`.
A concrete reporting frame cannot. An invalid reference in an otherwise
successful reply raises `BriosaProtocolException`. A valid completion
reaches the optional `onMpCompletion` observer before result mapping.
Request selectors and members of lists retain their own rules.

A typed server failure raises `BriosaOperationException` without calling
that observer. Check the exception's `ExecutionDisposition`, `MpExecution`
and `ReplayGuidance`. For example, if the server cannot retrieve the type
of a fixture after construction succeeds, the exception reports
`ExecutionDisposition.Completed` and `ReplayGuidance.DoNotReplay`. Inspect
the job without repeating construction. The client never retries the call.

Top-level MP output cardinality maps to C# as follows:

- No output: `Task`.
- One output: `Task<T>`.
- Multiple outputs: `Task<TNamedResult>`.

A multiple-output result is a handwritten immutable sealed record class with a
public constructor and one property per top-level MP output. Properties preserve
MP output order and terminology. Prefer a domain name such as
`WorkingFrameProperties`; use `CommandNameResult` only when no clearer domain
name exists. Do not use tuples, `ref` parameters, `out` parameters, or a
transport-shaped `Response` type.

~~~csharp
public sealed record WorkingFrameProperties
{
    public required CollectionObjectName FrameName { get; init; }

    public required Transform Transform { get; init; }
}
~~~

Nullable reference type annotations express the shared semantic presence
contract. Required-on-success values are non-nullable and required immutable
properties use `required`. An explicitly optional success value uses the
appropriate nullable or domain-specific representation.

### MP completion and partial success

With Server 0.10.0 and later, an MP command that returns code 4 (PARTIAL SUCCESS) did
its work but not its full intended effect, except for the four operations below.
The server reports it as a success, so the method never retries it and returns
its outputs when all of them are retrieved. If an output can't be retrieved, the
method throws `BriosaOperationException`. Its `Kind` is `SdkCallFaulted` when an
output getter threw, and `OutputRetrievalFailure` when a getter returned no
usable value or the worker couldn't deliver the result (diagnostic
`worker-output-encoding-rejected`). With either kind, its `MpExecution` keeps
`State` `PartialSuccess` and code 4, and its `OutputRetrievals` are the
per-output states the server reports. They don't always identify the getter
that failed, because an undeliverable result can mark every output failed.
A caller that needs to know passes the optional `onMpCompletion` observer. The
client calls it once, synchronously, before the returned task completes, and
only for a successful call. Its `MpCompletion` value has the state and the MP
result code: `Succeeded` with 2 or `PartialSuccess` with 4. The client checks
that pairing on every success, observed or not, before the observer runs and
before it maps the outputs. The observer belongs to that one call, so concurrent
calls stay distinguishable.

If `onMpCompletion` throws, its exception reaches the caller unchanged, even
when it is a gRPC exception. The MP command has already completed on
SpatialAnalyzer. The client never retries it and returns no operation result.

~~~csharp
MpCompletion? completion = null;
await briosa.SetPointNotesAsync(
    pointName,
    notes,
    onMpCompletion: value => completion = value,
    cancellationToken: cancellationToken);
~~~

Four operations report code 4 as an ordinary `MpFailure` on both targets:
Construct Point From Survey Target Center, Open SA File, Open Template File, and
Set Report Options For Object. The target documentation says code 4 leaves their
work undone, except that the SA 2024 documentation doesn't list code 4 for the
two open-file commands. Those are on the SA 2024 list by maintainer decision
([spatialanalyzer/briosa#351](https://github.com/spatialanalyzer/briosa/issues/351)),
because a false success that discards the open job would be worse than a false
failure.

A success response without MP execution details, with another state, or whose MP
code is missing or doesn't match its state is a protocol error.

### Collections

Ordinary collection inputs use `IEnumerable<T>` with a handwritten element
type:

~~~csharp
public Task DeleteObjectsAsync(
    IEnumerable<CollectionObjectName> objectNames,
    CancellationToken cancellationToken = default);
~~~

The implementation materializes the enumerable once before starting the RPC.
The canonical input shape is not `List<T>`, a `params` array, or
`IAsyncEnumerable<T>`.

An optional collection input is `IEnumerable<T>?` and defaults to `null`. If
its request field is a list wrapper message, `null` leaves the field unset. If
it is a plain repeated field, which has no absent form other than an empty
list, `null` is sent as an empty list. Either way the server, not the client,
decides whether the input may be omitted.

Collection outputs use fresh detached `T[]` values. A required empty output is
`Array.Empty<T>()`; nullable arrays are used only when the semantic contract
distinguishes absence from present-but-empty. Generated repeated fields and
`IReadOnlyList<T>` are not canonical v1 result shapes.

### Fixed defaults

A reviewed fixed value that is representable as a C# compile-time constant is
an ordinary optional parameter. The client sends the effective value
explicitly.

~~~csharp
public Task SetPointNotesAsync(
    CollectionObjectName pointName,
    string notes,
    bool append = true,
    CancellationToken cancellationToken = default);
~~~

A reviewed non-constant fixed value is exposed as a named immutable value of
the same MP-native type, such as `ProjectionOptions.Default`. Option-like
values may support nondestructive mutation with C# `with` expressions.

No default fills in a value the server requires. Such a parameter is required
and has no default, so omitting it is a compile error, and the client never
sends an empty value, `0`, or `false` for an argument the caller left out. A
named value can still make an explicit choice easy: `ToleranceVectorOptions.NoLimits`
disables every limit when a caller passes it as a required relationship
tolerance or constraint.

### Exceptions

The handwritten .NET exception boundary uses:

- `BriosaOperationException` for a valid typed Briosa operation failure;
- `BriosaTransportException` for a transport failure without a valid typed
  operation error, whose `DiagnosticCode` is `transport-` plus the gRPC status
  name in lower kebab case, such as `transport-deadline-exceeded`, as in the
  JavaScript and Python clients;
- conventional `ArgumentException` subclasses for invalid local input;
- `OperationCanceledException` semantics for caller cancellation; and
- dedicated lifecycle, startup, and compatibility exceptions for failures
  before MP submission.

`BriosaOperationException` preserves every server failure dimension:
`Kind`, `ExecutionDisposition`, `RecoveryGuidance`, `ReplayGuidance`,
`ReplaySafety`, and, when the failure relates to the MP command, `MpExecution`
with the MP state, the result code, and each output's retrieval. Every
`OperationFailureKind` is a distinct member: `SdkCallFaulted` reports an SDK call
that threw, with its phase in `ExecutionDisposition`. With Server 0.10.1 and
later, a `PolicyDenied` failure also carries `PolicyDenial`, the typed denial
detail described under [discovery and admission](#discovery-and-admission).
Server 0.10.0 sends none, and the property is then `null`. It is `null` for
every other kind too, even if detail arrives with one, so only a policy denial
names a policy step. The detail never changes the kind, disposition, or
guidance. The lifecycle exceptions'
kinds include `CallerCancelled` and `CallerDeadlineExceeded`, but a cancelled
call surfaces as `OperationCanceledException`, never as a state conflict.

Generated error messages and gRPC exceptions remain private implementation
details. An underlying diagnostic may be retained as `InnerException` without
making the transport type part of the supported contract. Exact exception
properties and lifecycle exception names remain deferred.

### Construction, lifetime, and cleanup

The primary constructor accepts a handwritten `BriosaClientOptions` value and
performs no external I/O. Configuration is effectively immutable after
construction.

The same `BriosaClient` instance may be used concurrently and across multiple
start/stop generations. The .NET lifecycle surface includes:

~~~csharp
public Task StartAsync(
    CancellationToken cancellationToken = default);

public Task StopAsync(
    CancellationToken cancellationToken = default);
~~~

The client implements `IAsyncDisposable` for final cleanup. `StopAsync` remains
the reusable, diagnostic shutdown path; asynchronous disposal delegates to the
same ownership rules. The exact DI registration API and supported runtime modes
remain deferred.

`BriosaClientOptions` may expose a nullable client-wide command timeout. `null`
means that the client adds no deadline. A caller that needs a one-off time limit
uses `CancellationTokenSource`; startup has separate timeout and cancellation
settings.

### Server selection and application state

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

### Startup and lifecycle time budgets

`BriosaStartOptions.StartupTimeout` is one overall budget for the whole
`StartAsync`, whichever phases are selected. It defaults to two minutes. When it
expires, `StartAsync` throws `BriosaStartupException` with diagnostic
`startup-timeout`, whichever phase it interrupts, including an RPC in flight.
Cancelling the `CancellationToken` passed to `StartAsync` only stops that caller
from waiting and surfaces as `OperationCanceledException`; the start continues
until it completes or its budget expires.

From client 0.5.1, a budget you set is always the budget, including an explicit
two minutes. When you leave `StartupTimeout` unset, the client starts with two
minutes and, with Server 0.10.1 and later, sizes the budget once from the
startup allowance that the server publishes in its lifecycle bounds, as the
[shared client contract](https://github.com/spatialanalyzer/briosa/blob/main/docs/architecture/client-library-behavioral-contract.md#startup-budget-from-published-lifecycle-bounds)
states:

1. The budget is counted from the moment `StartAsync` begins, before the server
   is launched.
2. At the first validated discovery of the server, meaning its information and
   capabilities with a live identity that matches the selected installation,
   the client takes the allowance for the selected phases:

   | Selected phases | Allowance |
   | --- | --- |
   | Start SDK, launch, and connect | `LifecycleBounds.StartupWithLaunch` |
   | Start SDK and connect | `LifecycleBounds.StartupWithoutLaunch` |
   | Start SDK and launch | `StartSdk` + `LaunchSpatialAnalyzer` |
   | Start SDK only | `StartSdk` |
   | Launch only | `LaunchSpatialAnalyzer` |
   | None | none: there is no server phase |

3. The budget becomes the longer of two minutes and that allowance plus 20
   seconds, still counted from the start, so it only ever grows. If the two
   minutes have run out by the time the server is first discovered, the start
   expires at once: a late discovery never extends it.
4. If an allowance that the selection needs is missing or zero, or the new
   budget is too long to schedule as a timer, the budget stays two minutes. The
   client never adds up a partial budget.
5. The refresh after Connect never changes the budget, the caller's
   cancellation stays independent of it, and lifecycle methods still add no
   deadline of their own.

Once the server has published lifecycle bounds, as Server 0.10.1 and later do,
the client also decides the budget against the clock instead of waiting for its
timer, whether you set the budget or not. It checks before it attaches the
server it launched, immediately before each startup request is sent (after the
request is built, and between the two discovery requests of the refresh after
Connect), and before it accepts readiness and admits MP commands. No startup
request is sent after the deadline. The refresh after Connect is mapped and
validated before that last check, so the time mapping takes counts against the
budget. A start that ends this way fails with `startup-timeout`, and an MP
command issued afterwards is refused in the client
(`mp-command-admission-closed`) without reaching the server. It stays refused
whatever state the client reads afterwards: only a published startup admits MP
commands, so stop the client and start it again. A step that fails after the
deadline but before the timer has fired, for example because the server is
unavailable or sent a reply the client cannot read, including one whose state is
missing, also reports `startup-timeout`, with that failure as its
`InnerException`; before the deadline it keeps its own error.

With Server 0.10.0, which publishes no lifecycle bounds, the budget stays two
minutes and only its timer ends the start, and after a failed start readiness
alone decides MP admission, as in client 0.5.0. The sizing advice below still
applies.

With any server, client 0.5.1 differs from client 0.5.0 in exactly four ways:
three failure cases, each a fix, and what serializers see:

1. A start that fails before the client owns the server it launched, whether
   through its budget, another failure, or disposal of the client, stops that
   server process itself; client 0.5.0 could leave it running. Once the client
   owns the server, a failed start leaves it to a later `StopAsync` or
   `DisposeAsync`, which stops it, as before.
2. A `StartupTimeout` of 4,294,967,295 whole milliseconds or more (about 49.7
   days) still fails `StartAsync` with `ArgumentOutOfRangeException` for
   parameter `delay`, as in client 0.5.0. A fraction of a millisecond is
   ignored, so 4,294,967,294.9999 ms is accepted. A later `StartAsync` with
   valid options then works, and `DisposeAsync` no longer rethrows.
3. Resource cleanup is attempted in full. When one close throws, the others
   still run, and a failed start keeps its own error. `StopAsync` and
   `DisposeAsync` close the transport and the server even when the SDK shutdown
   that comes first fails, and report that failure, or else a close failure,
   once every close has been attempted. A pending start that faulted, with any
   exception, no longer keeps them from closing its session. Each close is
   attempted once. If the server close is the only failure to report, the caller
   receives that error. A later stop or disposal does not retry it.
4. Reflection-based serializers, and other code that enumerates the members of
   `BriosaServerSnapshot` and `BriosaOperationCapability`, see their 0.5.1
   members (`LifecycleBounds` and `ConfiguredInteractionMode`; `PolicyDenial`
   and `RequestOptions`), so a reader that rejects unknown members needs
   updating. Equality, hashing and `ToString()` are unchanged when the server
   sends none of the new values. Code that enumerates public members also sees
   `BriosaOperationException.PolicyDenial` and the added properties on
   `Briosa.Client.Transport.GetServerInfoResponse`, `OperationCapability` and
   `OperationError`.

The default follows the server's default lifecycle bounds
([spatialanalyzer/briosa#298](https://github.com/spatialanalyzer/briosa/pull/298),
[#315](https://github.com/spatialanalyzer/briosa/pull/315)) for the ordinary
start:

| Startup phase | Server bound (default) | Worst case until the server answers |
| --- | --- | --- |
| Launch the owned server and wait for discovery | none; server host startup | a few seconds |
| Start the SDK | `Briosa:Worker:StartupTimeout` (10 s), then 5 s cleanup on failure | 10 s (15 s on failure) |
| Launch SpatialAnalyzer | `Briosa:SpatialAnalyzer:ApplicationStartupTimeout` (30 s) | 30 s |
| Connect and prove readiness | ConnectEx and the application association, each under `Briosa:Worker:StartupTimeout` (10 s); the readiness probe under `Briosa:Worker:ReadinessProbeTimeout` (30 s); a 5 s liveness check; 5 s cleanup on failure | 55 s (60 s on failure) |
| Total | | 95 s to readiness, 100 s to a typed failure |

Two minutes leaves 20 seconds for server host startup, process observation,
installation discovery, and round trips. Attaching to a running SpatialAnalyzer
skips the 30-second launch. A heavily loaded machine can slow process
observation further until
[spatialanalyzer/briosa#317](https://github.com/spatialanalyzer/briosa/issues/317)
lands.

With Server 0.10.0, or when you set the budget yourself, size it to at least
three times `StartupTimeout`, plus `ReadinessProbeTimeout`, plus
`ApplicationStartupTimeout` when launching, plus 10 s, plus a margin. For
example, a server `StartupTimeout` of 30 s and `ReadinessProbeTimeout` of 60 s
with the default 30 s application startup need at least 90 + 60 + 30 + 10 =
190 s, or 210 s (3.5 minutes) with the 20-second margin.

Lifecycle methods take only a `CancellationToken`. The client adds no per-call
lifecycle deadline, and `CommandTimeout` applies only to MP commands.

When a caller stops waiting during an SDK start, connection, or recovery, the
server, from Server 0.10.0
([spatialanalyzer/briosa#315](https://github.com/spatialanalyzer/briosa/pull/315)),
finishes an exchange it has already accepted under its own bounds, whether the
caller stopped waiting through the startup budget or a cancellation. A request
cancelled before acceptance changes nothing. A second call meanwhile fails with
`sdk-lifecycle-transition-in-progress`; refresh state and retry later, and stop
a generation you own only after the accepted transition has ended. After a
SpatialAnalyzer launch times out, refresh application state before launching
again. The shared `lifecycle-cancellation` conformance scenario checks this for
Connect.

Refresh SDK state before deciding what to do next. Before MP work, refresh the
server snapshot too: MP admission needs both the snapshot and the SDK to report
readiness.

A per-call deadline shorter than the server's worst case for that call can stop
the caller waiting before the server's typed failure, lifecycle state, and
recovery guidance arrive. Under the default server configuration, use at least
the deadlines below. Each is the server's worst case to a typed answer, failure
cleanup included, plus 5 s for scheduling, transport, and an idle process
observation. Allow more on a heavily loaded machine.

| Call | Server worst case to a typed answer | Minimum per-call deadline |
| --- | --- | --- |
| Start the SDK | 15 s: the 10 s startup bound, then up to 5 s of worker cleanup on failure | 20 s |
| Connect or reconnect | 60 s: ConnectEx 10 s, readiness probe 30 s, application association 10 s, and liveness check 5 s, then up to 5 s of worker cleanup on failure; a process observation comes first | 65 s |
| Recover the SDK | 25 s: heartbeat drain 5 s, cleanup of the faulted worker 5 s, and replacement start 10 s, then up to 5 s of worker cleanup on failure | 30 s |
| Launch SpatialAnalyzer | 30 s: the application startup bound, after a process observation | 35 s |
| Close the owned SpatialAnalyzer | 30 s: the application shutdown bound, with up to two process observations | 35 s |
| Stop the SDK | the execution budget of any in-flight MP command, then 15 s: heartbeat drain 5 s, stop exchange 5 s, and forced cleanup 5 s | that budget + 20 s |

When the server's bounds are raised, add the increase: `StartupTimeout` counts
once for Start and Recover and twice for Connect, `ReadinessProbeTimeout` once
for Connect, and the application startup and shutdown bounds once for Launch and
Close.

### Discovery and admission

`BriosaServerSnapshot` reports the server's admission profile and opaque policy
fingerprint, which callers compare only for equality. Each
`BriosaOperationCapability` carries its reviewed risk flags (an ordered list,
empty when no risk applies), duration class, validation status, and admission,
exactly as the server reports them. A value from a later revision maps to the
enum's `Unknown` member instead of failing discovery. The client never
recomputes admission and never pre-validates request options.
`GetDeniedOperationsAsync` returns one diagnostic listing,
`BriosaDeniedOperationListing`: the admission profile and policy fingerprint it
was taken under, and the denied operations with their denial reasons. It never
adds them to the snapshot.

Server 0.10.1 and later add the following to discovery; Server 0.10.0 sends none
of it, and client 0.5.1 then reports each as absent, so it works with both:

- `BriosaServerSnapshot.LifecycleBounds` holds the server's lifecycle wait
  allowances as optional `TimeSpan` values. The value is `null` when the server
  publishes none, and an allowance that is absent or zero is `null`:
  unavailable, never unbounded. `HostGracefulShutdown` is `Unavailable`,
  `Finite` with its `Limit`, or `Unbounded`, read from the bound's case; an
  absent, zero, or unrecognized bound is `Unavailable`. Each value falls back on
  its own, so a missing host bound leaves the startup allowances usable.
- `BriosaServerSnapshot.ConfiguredInteractionMode` is the SpatialAnalyzer
  interaction mode the server is configured to set after each Connect, never
  SpatialAnalyzer's live mode. `Unknown` stands for an unreported value, as from
  Server 0.10.0, and for a value this client does not recognize.
- `BriosaOperationCapability.RequestOptions` lists the reviewed request options
  of each operation: `null` means the server did not describe them (Server
  0.10.0), and an empty list means none apply. Each `OperationRequestOption`
  names its field, effect, condition, enabling enum value names, and omission,
  and what the policy decides for a request that turns on that option alone.
  The description never permits anything, and the client never pre-validates a
  request from it.
- `BriosaOperationCapability.PolicyDenial`, `OperationRequestOption.PolicyDenial`,
  and `BriosaOperationException.PolicyDenial` carry one `PolicyDenialDetails`
  value: the `PolicyDenialRule`, the denied risk flag of a flag denial, the
  admission profile of a profile denial, and the request field the server
  attributed the denial to. The flag name maps to `OperationRiskFlag` through
  one mapping, with `Unknown` for a name this client does not know; the client
  keeps no copy of the name as sent.

An unknown rule, effect, condition, omission, or admission value maps to its
enum's `Unknown` member: it is unknown metadata, never permission, and never
fails discovery.

`BriosaServerSnapshot` and `BriosaOperationCapability` compare, hash, and print
as they did in client 0.5.0. Their 0.5.1 members take no part in equality or
hashing, so a value rebuilt from its 0.5.0 members stays equal to the one the
client returned, and `ToString()` shows a 0.5.1 member only when the server sent
it. A Server 0.10.0 reply therefore prints exactly as in 0.5.0. Reflection-based serializers do see the 0.5.1 members, the fourth difference from 0.5.0 listed above. When the enclosing message decodes, an absent, inconsistent,
or unrecognized denial detail never changes the typed failure or a capability's
admission; a message that cannot be decoded is still a protocol error.

### Public API verification

The accepted public surface is protected by API-surface tests. Mapping and
validation tests cover handwritten domain values, request construction, result
detachment, nullable presence, exceptions, and the C# naming algorithm.
Language-neutral behavior is exercised through the shared target-specific
conformance host; this repository owns only its thin .NET fixture.

## Implemented Lifecycle Foundation

The package now uses dormant construction, explicit reusable asynchronous
lifecycle, asynchronous disposal, private generated transport, handwritten
public states and exceptions, cancellation tokens, exact-target compatibility
checks, and detached MP results required by this contract. Subsequent vertical
slices add handwritten MP methods without changing this lifecycle foundation.

## Deferred .NET decisions

The following choices require focused architecture or implementation review:

- The exact hierarchy and public interfaces around `BriosaClient` and advanced
  lifecycle components.
- The exact default and advanced `StartAsync` signatures.
- The final `BriosaClientOptions` properties and validation rules.
- The DI registration and factory API.
- Detailed lifecycle, startup, compatibility, and transport exception names and
  properties.
- State-change notification and UI-binding mechanisms.
- Whether the concrete client also needs a public consumer interface; mocking
  convenience alone is not sufficient justification.
- The exact command-name normalization algorithm for punctuation, tokenization,
  reserved words, and collisions.
- Multi-target `extern alias` guidance, deferred until a second real target
  package exists.

The central lifecycle modes and ownership state machine are tracked by
[spatialanalyzer/briosa#147](https://github.com/spatialanalyzer/briosa/issues/147).
The shared conformance host and scenario contract are tracked by
[spatialanalyzer/briosa#148](https://github.com/spatialanalyzer/briosa/issues/148).
Their outcomes must be expressed idiomatically here without duplicating their
language-neutral policy.

## .NET v1 non-goals

- No source-generated idiomatic facade, public domain model, or documentation.
- No generated request envelopes or generated transport types in the supported
  NuGet API.
- No synchronous MP wrappers or internal sync-over-async.
- No `ValueTask` for remote MP commands.
- No callback alternative, aliases, or MP convenience-overload matrix.
- No tuples, `ref`, or `out` for multiple MP outputs.
- No `params` or `IAsyncEnumerable<T>` canonical collection-input surface.
- No `System.Numerics.Vector3` substitution for the MP-native `Vector`.
- No public API that requires consumers to catch `RpcException` or inspect gRPC
  details.

Language-neutral v1 non-goals are defined only in the
[shared behavioral contract](https://github.com/spatialanalyzer/briosa/blob/main/docs/architecture/client-library-behavioral-contract.md).

## Planning boundary

[Issue #3](https://github.com/spatialanalyzer/briosa-dotnet/issues/3) is the v1
client epic and is consistent with this contract. Implementation work must
resolve the relevant deferred decisions and replace bootstrap behavior through
focused, reviewable issues. A local implementation must not silently redefine
the central behavioral contract.

## Implemented targets

Independent SA `2024.1.0508.5` and `2026.1.0529.7` products live under
`targets/`. See the [repository guide](../../README.md) for package selection;
the target README records signature differences and validation limits.
