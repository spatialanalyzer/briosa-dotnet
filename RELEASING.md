# Releasing NuGet clients

Client `0.8.0` targets the corrected Server `0.14.0` build. It requires
compatibility major 4, revision 1 or later, for the same exact
SpatialAnalyzer release. Client
`0.7.0` targets Server `0.14.0` and accepts revision 0. Use Client `0.6.0`
with Server `0.13.1`. Publish both exact-SA packages together.
Client 0.8.0 pins the checkpoint `0.14.0-dev.4` from the exact server
revision in each `protocol.lock.json`. The published 0.7.0 packages pin
`0.14.0-dev.2`. Keep the server and client versions distinct.

Before publishing 0.8.0, verify the pinned checkpoint, the
[item reference](docs/item-reference-migration.md) and
[TCP fixture](docs/tcp-fixture-item-migration.md) migration guides and
the install examples on both targets. Check that each package rejects a
server that declares revision 0, such as Server `0.14.0-dev.2`.

This procedure does not establish licensed runtime or enterprise Artifactory
validation, which remain outstanding before v1.0 promotion.

## Registry setup

Set repository variable `NUGET_USER` to the individual NuGet login (`davidalucas`).
Create a NuGet trusted-publishing policy owned by `spatialanalyzer`, restricted to
GitHub repository `spatialanalyzer/briosa-dotnet`, workflow `release.yml`, and
environment `nuget`. Allow new packages and versions only for
`Briosa.2024.1.0508.5` and `Briosa.2026.1.0529.7`.

Create the GitHub environment `nuget`. Restrict its deployments to the branch
`main` (no tags), require the maintainer as reviewer, and turn off administrator
bypass. Trusted-publisher repository, workflow, and environment names must match
exactly and stay unchanged. Only the publishing job receives `id-token: write`, and
only the draft-release job receives `contents: write`; builds have read-only
permissions and never receive publishing credentials.

## Release procedure

Releases are published by dispatching `release.yml` on `main`, so only reviewed
code is published. The `v<version>` tag is created last, when the maintainer
publishes the draft GitHub release.

1. Update both targets' package versions together, review the PR, and merge with
   all CI checks passing. Keep target-specific package names and stable imports.
   In the same PR, make the READMEs describe the release. Each target README is
   also its package's README on the registry:
   - in both target READMEs, the Package Identity install command installs the
     release version from the registry, with no local `--source`, and the
     local-build commands use the release version with a local suffix, such as
     `<version>-local.1`;
   - in both target READMEs, local-build cleanup restores the previous
     package and server pairing or removes a trial-only reference. Include
     an example for the release version and name it in the `NU1603` warning;
   - in both target READMEs, the compatibility paragraph names the release
     version, the behavioral contract it requires, and the servers it rejects,
     with no development-checkout or "not a published compatibility claim"
     wording;
   - in the root README, the version table and the heading of the release's
     section name the release version, with no "unreleased" label.

   0.4.0 and 0.5.0 both shipped development-checkout wording in the target
   READMEs, and 0.5.0 also shipped an "unreleased" label in the root README.
2. Optional dry run: dispatch `release.yml` on `main`, or on a branch, with
   `version=<version>` and `publish=false`. It runs the release checks and the
   complete CI matrix (protocol drift, conformance, tests, formatting, packaging,
   and installed-package smoke checks) and publishes nothing. Download the
   `packages-<SA target>` artifacts when needed for inspection.
3. Before dispatching, read the root README and both target READMEs on `main` and
   confirm that they describe this release, as in step 1. Then dispatch
   `release.yml` on `main` with `version=<version>` (without `v`) and
   `publish=true`. The workflow rejects tag refs, branches
   other than `main`, a version that differs from either target's package
   version, wrong target identities, and an existing `v<version>` tag at another
   commit. It rebuilds and validates both targets, then creates a draft GitHub
   release for `v<version>` at the run's commit with generated notes, before any
   registry write. The draft step fails if that tag's release is already
   published or a draft for it belongs to another commit; a draft for the same
   commit is reused. The run then waits for the `nuget` deployment approval.
4. The maintainer approves the deployment. Publishing downloads only artifacts from
   its own successful workflow run. No source build runs in the publishing job.
5. Verify installation from the actual registry in a clean consumer environment
   for each target. Check package version, exact SA target, and the stable public
   namespace/import. These checks must not start SpatialAnalyzer.
6. Complete the draft: link both registry packages and record the publishing run
   and clean-consumer verification results. Publishing the draft creates the
   `v<version>` tag at the release commit.

Agents never approve environment deployments or publish draft releases; the
maintainer does both.

## Partial failures

Registry versions are immutable. Publication is not atomic across the two
products. Inspect registry state after any failed or interrupted run before
retrying. Rerun only failed jobs when one target succeeded; a rerun of failed jobs
reuses the same commit, version, and draft release, and needs the deployment
approval again. Do not overwrite, delete, or silently skip an existing release. If
a published artifact needs a change, review and publish a new patch version. A
draft left by a run that published nothing can be deleted before dispatching again.

## Workflow action pins

Every remote action is pinned to a full commit SHA with a version comment.
GitHub's Actions setting "Require actions to be pinned to a full-length commit
SHA" is on, so a workflow that references a tag or branch fails to start.
Dependabot proposes grouped pin updates weekly, once a release is a week old.
Before merging one, check that each new SHA is the upstream tag's commit. Don't merge one while a release run is
in progress: it changes workflow files on `main`, which can make GitHub refuse the
draft release.

## If the draft release is refused

GitHub does not let the workflow token create a release whose commit has workflow
files that differ from `main`, for example when a workflow change merges while the
run waits. The draft step then fails before anything is published, and its job
summary repeats these steps. To release the approved commit unchanged:

1. Push the tag at the run's commit with your own credentials over SSH:
   `git push git@github.com:spatialanalyzer/briosa-dotnet.git <commit>:refs/tags/v<version>`.
   The release tag ruleset lets organization owners create it.
2. Use **Re-run failed jobs** on the same run. With the tag in place GitHub creates
   no tag, so the draft and publishing continue from the same commit and packages.
3. If the draft is still refused, create it on the Releases page from the existing
   tag, save it as a draft, and use **Re-run failed jobs** again. The draft step
   reuses a draft whose tag points at the run's commit.
