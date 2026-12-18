# TCP fixture references in Client 0.8.0

A TCP fixture is an item, not an object. Client 0.7.0 and earlier use
`CollectionObjectName` for it, which has no TCP fixture type. Client 0.8.0
uses `CollectionItemName` with `ItemType.TcpFixture`. The change is the
same for SpatialAnalyzer 2024.1.0508.5 and 2026.1.0529.7. Another 86
methods change in the same release. See
[Item references](item-reference-migration.md).

## What changes

Method names, parameter names and all other inputs stay the same.

| Method | Changed type |
| --- | --- |
| `ConstructTcpFixtureAsync` | `requestedTcpFixture` and the returned reference |
| `AddNominalPointToTcpFixtureAsync` | `tcpFixture` |
| `CalculateTcpFixtureUncertaintiesAsync` | `tcpFixture` |
| `GetLastSolvedTcpFixtureUncertaintyCovarianceMatrixAsync` | `tcpFixture` |

No overload takes the old type, so rebuild every caller. An application
compiled against 0.7.0 cannot call these methods without a rebuild.

## Update the calls

```csharp
CollectionItemName fixture =
    await briosa.InstrumentOperations.ConstructTcpFixtureAsync(
        new CollectionItemName
        {
            CollectionName = "Fixtures",
            ItemName = "Tool",
            ItemType = ItemType.TcpFixture,
        },
        pointMatchThreshold: 0.25);

await briosa.InstrumentOperations.AddNominalPointToTcpFixtureAsync(
    fixture, "P1", new Vector(0, 0, 0));
```

Pass the returned reference to the other methods. Its name can differ from
the one you requested.

Choose the item type by name. Do not cast an `ObjectType` to an `ItemType`,
because the same number means different things. `ObjectType.Plane` is 17,
`ItemType.Plane` is 26, and item 17 is `Ellipse`. If you leave `ItemType`
unset, the server uses `Any`. A value outside the enum throws
`ArgumentOutOfRangeException` before anything is sent.

## Server requirement

Client 0.8.0 requires compatibility 4.1 or a later revision of 4. It
rejects Server 0.14.0-dev.2, which declares 4.0, during installation
selection and again at discovery. Keep Client 0.7.0 for that server.

## If a call fails after the command runs

`ConstructTcpFixtureAsync` can fail after the MP command has run, so the
job may already hold a new or replaced fixture. The client never repeats
the call. Inspect the job before you call the method again, even after you
upgrade or roll back the client or server.

### The server rejects the result

The server rejects a result that it cannot return as a complete reference.
This happens when SpatialAnalyzer returns the fixture without its type. It
also happens when Client 0.7.0 calls the method on a server that declares
4.1 and the result is a TCP fixture, which an object reference cannot name.

The method throws `BriosaOperationException` and does not call
`onMpCompletion`. In these cases the exception reports
`ExecutionDisposition.Completed` and `ReplayGuidance.DoNotReplay`. Other
failures can report other values. For example,
`ExecutionDisposition.StartedOutcomeUnknown` means the client cannot tell
whether the command finished. Check both properties before you act.

```csharp
try
{
    CollectionItemName fixture =
        await briosa.InstrumentOperations.ConstructTcpFixtureAsync(requested);
    // Pass the returned reference to the other methods.
}
catch (BriosaOperationException failure) when (
    failure.ExecutionDisposition == ExecutionDisposition.Completed &&
    failure.ReplayGuidance == ReplayGuidance.DoNotReplay)
{
    // The command ran. Find the fixture in the job instead of calling again.
}
```

### The reply is malformed

In a successful reply, `ConstructTcpFixtureAsync` accepts only a complete
item reference. It throws `BriosaProtocolException` if the reply holds an
object reference, both kinds, neither, or an item without a collection,
name or type. The same exception applies unless exactly one retrieval
marks `resulting_tcp_fixture_item` retrieved without a diagnostic code.

A valid completion reaches `onMpCompletion` first, if you pass one. The
server reported that the command ran, so the fixture may exist. Do not
call the method again just to get the reference.

## What has been checked

Portable tests send all four calls over gRPC to a local test peer and read
the bytes. They do not run SpatialAnalyzer. No licensed check of these
methods has run on either release.
