# Engineering scripts

`Import-ProtocolArtifact.ps1` verifies one schema-3 Briosa protocol ZIP and its
adjacent checksum. `-Update` regenerates the private C# transport, relocates its
namespace beneath `Briosa.Client.Transport`, and records exact artifact, source,
schema, descriptor, package, generation-contract, and SA-target identities.
Verification mode regenerates into a temporary directory and fails on any drift.

The pinned generation artifact is the checkpoint `0.14.0-dev.4`, which the
server's `targets/2026.1.0529.7/eng/New-ProtocolArtifact.ps1` builds from the
Server 0.14.0 candidate revision recorded in `protocol.lock.json`:

```powershell
# From a briosa checkout at the pinned source revision:
./targets/2026.1.0529.7/eng/New-ProtocolArtifact.ps1 `
  -Version 0.14.0-dev.4 `
  -SourceRevision 5f4016bb5dd92feaa25e6e9592989b8930768702 `
  -OutputDirectory C:\path\to\protocol

# From this directory:
./eng/Import-ProtocolArtifact.ps1 `
  -ArtifactPath C:\path\to\protocol\briosa-protocol-0.14.0-dev.4-sa-2026.1.0529.7.zip `
  -Update `
  -SourceChannel source_commit_bootstrap
```

The artifact and the client both specify compatibility 4.1. The earlier
checkpoint `0.14.0-dev.3` also declares 4.1 but has only the TCP fixture item
fields. It cannot read the other item inputs. Test this source with the
pinned checkpoint. Installation selection accepts a higher revision of 4.
Live discovery also checks that the running server matches the selected
installation.

`Test-Conformance.ps1` verifies the immutable package named by
`conformance.lock.json`, then runs the shared Briosa scenario runner against the
public-API-only `Briosa.Client.Conformance` fixture. The package supplies the
real Briosa server plus a portable fake SDK/application host, so lifecycle,
compatibility, capability, failure, interruption, worker-loss, recovery, and
cleanup behavior can run in ordinary Windows CI without SpatialAnalyzer or a
license.


Run all commands from this exact-target directory. `Test-Conformance.ps1` runs
headlessly with `Briosa__Desktop__Mode=Disabled` for its child processes and restores
the caller's prior value. The package consumer check installs the actual local
package and validates the stable public namespace/import without launching SA.

The importer also copies the server-owned installation selection fixtures.
Runtime compatibility is independent of the generation artifact build.
`Test-Conformance.ps1 -LockPath <lock> -EvidencePath <new-report.json>` runs
another exact, hash-verified server fixture and retains portable evidence.
Client 0.7.0 rejects each published baseline before launch. Pass
`-ExpectIncompatible` with `conformance.lock.json` (Server 0.9.2),
`released-conformance.lock.json` (0.10.0) or
`previous-conformance.lock.json` (0.13.1).

Run `Test-CurrentServerConformance.ps1` with the exact source named in
`protocol.lock.json` to exercise the matching server. The fixture requests
`large-result` and records it under `scenarios` and `optionalScenarios`.
The rejection path requests no optional scenario. The 240-second fixture
timeout allows the client to report its own startup timeout. The fixture
checks a large result by UTF-8 length and SHA-256 without printing it.

Set `BRIOSA_CONFORMANCE_DIAGNOSTICS_DIRECTORY` to keep a failing scenario's
failure message, server log digest, fixture output, and server log files; CI
sets one folder per step and uploads them when a job fails. The Server 0.9.2
runner does not support it, and its rejection legs start no server.

`Test-CurrentServerConformance.ps1` builds the exact generation source and writes
its own conformance lock; the legacy lock remains independently pinned to 0.9.2.
`Test-PackageCompatibility.ps1` exercises the installed client against all
three rejected server versions and the matching server, each with its
own diagnostics folder.

The server's retained-client checks call `Test-PublishedClientConformance.ps1`.
Pass `-RequiredContractMajor` from the tested package's inventory entry.
For example, use `3` for a published 0.5.x package even when running it
from this checkout. `Test-PackageCompatibility.ps1` supplies `4` for the new
local package. The published-client script verifies the package digest and
identity, creates an isolated consumer, and runs the public-API fixture without
referencing client runtime source. The fixture compiles against every published
0.5.x package: it asserts the client 0.5.1 additions only when the package is
0.5.1 or later, through the `BRIOSA_CLIENT_0_5_1` compilation symbol. JSON evidence identifies local versus public
package origin and records fake-SDK validation separately from licensed SA work.
