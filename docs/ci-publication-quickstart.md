# Framework CI and Package Publication Quickstart

## Canonical SemVer & changelog rules (current per-package publish workflow)

Current `publish` workflows (`publish-framework` on public `Heretical-Framework`) execute
`eng/publish-changed-packages.sh`, which uses the shared Python engine in `eng/per_package_publish.py`:

- **SemVer core**: `Major.Minor.Patch`. Default bump level is **patch** (`patch+1`); `--minor` bumps minor
  and sets patch to 0; `--major` bumps major and sets minor & patch to 0. Flags are mutually exclusive.
  Legacy `0.1.0-alpha.1.1.1` strings in feed listings are read for ranking only and normalized to clean SemVer on bump.
- **Suffix**: pre-release labels pass exclusively via `--suffix LABEL` (e.g. `--suffix alpha`); no suffix argument produces
  the plain numeric core (`0.2.0`). Dots and `+` inside `--suffix` are rejected. CLI flags win over default level;
  environment arguments are available via `PUBLISH_BUMP` (`patch`/`minor`/`major`), `PUBLISH_SUFFIX`, `PUBLISH_PACKAGES`,
  `PUBLISH_ARGS` (tokenized via Python `shlex`, never executed by a shell), and `PUBLISH_DRY_RUN=1`.
- **Changelogs**: published inside each `.nupkg`'s NuSpec `<releaseNotes>` field AND archived into
  `packaging/changelogs/<PackageId>/<Version>.md` with master list `packaging/changelogs/CHANGELOG.md`. Each changelog is
  computed from the package `<Description>` XML element diff between baseline and target, plus non-bookkeeping commits
  and in-scope file diffs. No package uploads if any selected package fails pack or inspection.
- **Exact versions and dependencies**: intra-repo `<Version>` is set on the project element itself (never `-p:Version`),
  so ProjectReference nuspec dependencies reflect actual referenced package versions; packages upload in topological
  `ProjectReference` order. Only manifest-published intra-repo IDs appear as local tar aligned dependencies.
- **Safety and credentials**: `--confirm-publish` requires clean working tree and allowed branch (`master` by default);
  dry run never touches tracked project/state files. NuGet pushes pass `--configfile` private credentials (`--api-key`
  never receives tokens, `$HOME/.nuget` is not overwritten). Bookkeeping commits land in an `automation/...` PR branch
  when `--bookkeeping-branch` option or CI enables it (never direct force-pushes to `master` or automatic tag push).
- **Public promotion**: promoting Dev → public preserves public package `<Version>` values on public csprojs, preserves
  `packaging/feed-state.json` (public commit baseline SHAs, pruned to new manifest package set) and
  `packaging/changelogs/`, and leaves `docs/api` and `.woodpecker/` intact. It never resets public versions to Dev's
  coordinated base text.

Common commands:
```sh
eng/publish-changed-packages.sh --dry-run                           # plan + draft changelogs (no uploads, no tracked edits)
eng/publish-changed-packages.sh --dry-run --minor --suffix alpha
eng/publish-changed-packages.sh --confirm-publish --major
eng/publish-changed-packages.sh --confirm-publish --package Namespace.PackageA --version 2.4.0 --suffix beta
```

> Note on historical sections: older paragraphs in this document describe earlier coordinated-train milestones
> (`RELEASE_VERSION` with coordinated `eng/publish-github-packages.sh` and fixed `0.1.0-alpha.1` package counts). The
> sections above and packaging/changelog behaviour from `eng/publish-changed-packages.sh` govern the current CI workflows.


This is the consolidated operator guide for the current Framework CI and NuGet publication setup. It records the actual working flow, the reason for the custom CI image, and the mistakes corrected along the way. It is intended to prevent repeating those mistakes when provisioning a new agent or publishing another coordinated release.

For deeper detail, see [CI image and toolchain](ci-image.md), [GitHub Packages publication](github-packages.md), [package versioning and visibility](package-versioning.md). Package inventory and cleanup are covered by the operator runbook in the development repository.

## 1. Why a custom base image?

The CI verification scripts require both .NET and Python. The current upstream `mcr.microsoft.com/dotnet/sdk:10.0.301` image provides .NET but not Python.

The first attempts installed Python at pipeline time. That was a poor design: every step downloaded packages again, cost time/bandwidth, and introduced a container-state problem. Installing Python in a separate prerequisite container did not make it available to the next container, because that container's mutable layer was discarded. .NET still worked because it was already in the base image—not because it had been installed by a prerequisite step.

The accepted approach is therefore to build a dedicated image once with both tools preinstalled:

- `heretical-framework-ci:0.2.0`
- .NET SDK `10.0.301`
- Python `3.12.3`
- immutable local image ID recorded in `packaging/ci-image.json`
- `pull: false` on the agent so the cached image is reused

This is **not** a proposal to bake source code, credentials, build outputs, or project package caches into the image. It only preinstalls the fixed toolchain.

## 2. What about the “no shared cache” policy?

There was no owner-approved blanket prohibition on shared caches. That was an over-broad interpretation of the workspace's CI isolation rules, not an actual requirement to keep reinstalling tools.

The real constraints are trust boundaries:

- ordinary steps do not get the Docker socket;
- untrusted code must not gain production/release access or credentials;
- build images are pinned/reviewed;
- secret scopes and agent zones are restricted.

Those constraints are compatible with an immutable image and with the workspace that Woodpecker supplies. They do not mean an image cannot contain Python, or that a trusted, scoped cache cannot ever be used.

The current model is intentionally simple:

- immutable image shared by all steps;
- fresh writable layer per step;
- source and generated files persist through the normal CI workspace;
- no host Docker socket or secret material baked into the image;
- no shared mutable system package state needed for correctness;
- project dependencies still restored from committed lock files.

`artifacts/nuget-packages` is a workspace-local optimization, not a cross-build shared cache required for correctness. A future persistent NuGet/apt cache would be a separate performance and poisoning-risk review, not a prerequisite for this setup.

## 3. Why is `woodpecker-cli` not on PATH?

`woodpecker-cli` was not installed as a system-wide command. It already exists as the matching Woodpecker CLI `3.20.1` binary in this workspace, but its directory is not on `PATH`.

Use the absolute path from the Framework repository root:

```sh
cd "/SSD1/Repositories/Heretical Development/products/Heretical-Framework-Dev"

"/SSD1/Repositories/Heretical Development/infrastructure/woodpecker/artifacts/bin/woodpecker-cli" --version
# Expected: 3.20.1
```

The following commands also assume that absolute CLI path. A personal alias is optional; it is not required. For a different workspace layout, use the corresponding absolute path to that workspace's `infrastructure/woodpecker/artifacts/bin/woodpecker-cli` executable.

### The CLI lint is host/agent-side and skipped in-container

`woodpecker-cli` is a **host/agent-side** tool; it is not in the CI image (which installs only .NET and Python). `eng/release-preflight.sh` detects the CLI in three places — `WOODPECKER_CLI`, `PATH`, or the workspace fallback path above — and runs `woodpecker-cli lint` on `publish.yaml` and `consumer.yaml` when it finds one. On the host/agent it always finds it and the lint runs and gates, unchanged.

Inside a publish or validate step the process *is* the CI image, so none of the three exist (there is no Docker or Woodpecker CLI, and the fallback host path is unreachable in the step container). There the CLI lint is **skipped with a loud warning** (never a silent skip) and the preflight proceeds; the final line then reads `Public release preflight passed with the Woodpecker CLI lint SKIPPED`. This is **not** an equivalence claim: `eng/check-workflow.py` has already validated, in-container, the step structure and dependency-graph acyclicity (missing/duplicate steps, `install-prerequisites` ordering, cycles), but the CLI lint additionally validates Woodpecker's own workflow schema/semantics that `check-workflow.py` does **not** cover, so the in-container path validates **less**. Run the CLI lint on the host/agent before an authorized publication. A `WOODPECKER_CLI` that is set but not executable is an operator error and still fails closed.

This mirrors the CI-image check, which likewise branches on tool availability: a missing Docker CLI in-container is expected and verified by toolchain identity instead of `docker image inspect`, while the host/agent path keeps the strict image-ID check.

The CI agent is separate from this CLI. A GitHub PAT is not a Woodpecker user API token, and an agent token is not a user session. For CLI-driven pipeline creation, export a **Woodpecker user API token** from your user profile:

```sh
export WOODPECKER_SERVER=http://127.0.0.1:8000
read -rsp 'Woodpecker API token: ' WOODPECKER_TOKEN; echo
export WOODPECKER_TOKEN
```

The relevant Framework repository must be activated in Woodpecker under `Heretical-Solutions` before these commands work: `Heretical-Solutions/Heretical-Framework-Dev` (private development repository: validation and build), and, once the owner creates and activates it, `Heretical-Solutions/Heretical-Framework` (public package-publication repository). Local service startup uses the existing desktop profile:

```sh
# From the workspace root:
infrastructure/suite/suite.sh --scale desktop up --without-kan
```

## 4. One-time agent image setup

Run on each agent once, from the Framework repository root:

```sh
eng/build-ci-image.sh
eng/check-ci-image.sh
```

The build script uses the pinned SDK base image and installs Python **at image-build time**. The check verifies the cached image ID, exact SDK/Python versions, and the Python modules used by verification scripts. Rebuild only for a deliberate toolchain change, then review/commit the new image manifest.

The same check runs in two contexts and distinguishes them automatically. On the **agent/host** (Docker CLI present) it compares the cached image's immutable ID against `packaging/ci-image.json` and exercises the image through `docker run`. Inside a **pipeline step** the step *is* the image, so there is no Docker CLI, daemon, or socket; there the check verifies the running environment against the same committed manifest (exact .NET and Python versions, the .NET 8 reference packs, the Python tooling imports, the SDK policy, and the reviewed `Dockerfile` hash) instead of calling `docker image inspect`. This is why the publish preflight passes inside `heretical-framework-ci:0.2.0` without a Docker daemon. See [CI image and toolchain](ci-image.md) for the full detail.

Do not run the build as a pipeline step. `eng/install-prerequisites.sh` is only a manual host fallback, not a CI step and not a replacement for this image.

## 5. Validate on master

Validation and build run in the private development repository. From that repository root (`Heretical-Solutions/Heretical-Framework-Dev`), with the user API token exported:

```sh
"/SSD1/Repositories/Heretical Development/infrastructure/woodpecker/artifacts/bin/woodpecker-cli" \
  pipeline create Heretical-Solutions/Heretical-Framework-Dev \
  --branch master --workflow validate
```

The current validation workflow contains **46 steps**: the existing module verifiers plus `verify-unity-packaging` for the synthetic CoreCLR dependency-projection tests. It uses the cached image, including `verify-culling` (`python3 eng/verify-module.py modules/Culling`) after Grid, `verify-particles` (`python3 eng/verify-module.py modules/Particles`) after Culling, `verify-networking-filetransfer` (`python3 eng/verify-module.py modules/Networking.FileTransfer`) after Particles, `verify-readline` (`python3 eng/verify-module.py modules/Readline`) after Networking.FileTransfer plus DI, all before FloatingOrigin, `verify-objectpools-interfaces` (`python3 eng/verify-module.py modules/ObjectPools.Interfaces`) after Allocations and Metadata, `verify-collections` (`python3 eng/verify-module.py modules/Collections`) after ObjectPools.Interfaces and LifetimeManagement, `verify-objectpools` (`python3 eng/verify-module.py modules/ObjectPools`) after ObjectPools.Interfaces, Collections, Allocations, Metadata, Builders, Asynchronous, LifetimeManagement, and Logging, and `verify-repositories` (`python3 eng/verify-module.py modules/Repositories`) after Collections, ObjectPools, ObjectPools.Interfaces, Allocations, Metadata, Builders, Asynchronous, LifetimeManagement, Logging, and Stateful, and `verify-delegates` (`python3 eng/verify-module.py modules/Delegates`) after ObjectPools, ObjectPools.Interfaces, Bags, Allocations, Logging, and LifetimeManagement. Publication remains manual-only; automatic-publication ADR-0003 is postponed and has no implementation here. Local full preflight is:

```sh
eng/release-preflight.sh
```

It verifies the release manifest, clean `master` and origin synchronization, credentials, tracked artifacts, all 45 module suites (plus the `unity-packaging` step), and workflow definitions, then inspects all 127 coordinated packages (contents, nuspec dependency metadata, license/notices, payload hygiene, and provenance). It publishes nothing, and there is no `--skip-preflight` bypass. The workflow-definition check runs `eng/check-workflow.py` (graph acyclicity and step structure) plus a `woodpecker-cli lint`; the CLI lint is host/agent-side and is skipped with a loud warning when no CLI is reachable in-container (see §3), while every other preflight check still fails closed.

Local Docker-backend reproduction for one step, useful when a server revision is stale:

```sh
# Uses the cached CI image; does not activate or publish anything.
"/SSD1/Repositories/Heretical Development/infrastructure/woodpecker/artifacts/bin/woodpecker-cli" exec --local \
  --repo-path "/SSD1/Repositories/Heretical Development/products/Heretical-Framework-Dev" \
  --pipeline-event manual --commit-branch master \
  --commit-sha "$(git rev-parse HEAD)" /path/to/a-workflow.yaml
```

If a server run appears to use old steps, check the actual pipeline commit/config rather than repeatedly editing the current workflow. Re-run the current `master` revision after the intended fix is committed and pushed.

## 6. Credentials for GitHub Packages

Use separate classic PATs:

| Purpose | Scope | Notes |
|---|---|---|
| Read packages / inventory | `read:packages` | Needed for private packages and GitHub consumer restore |
| Publish | `write:packages` | Only the authorized publication operation |
| Delete versions | `read:packages` + `delete:packages` | Manual cleanup only, never in CI |

For Woodpecker, set repository-scoped secrets in the Framework repository settings:

- `GITHUB_TOKEN`: a classic PAT with the appropriate scope, manual event only, restricted to `heretical-framework-ci:0.2.0`;
- `GITHUB_ACTOR`: the corresponding GitHub username, same restrictions.

`GITHUB_TOKEN` must be allowed for the **manual** event. A secret limited to push/pull_request will produce an authorization error before publication. A Woodpecker API token is used only to drive pipelines and does not replace this package-registry credential.

For local consumer checks, create/update the ignored config:

```sh
eng/configure-github-nuget.sh artifacts/credentials/github-nuget.config <github-account-name>
# Enter a classic read:packages PAT at the hidden prompt.
```

The consumer prefers this GitHub-specific config when it exists. Without it, the host's `nuget.org`-only config is used and restore fails. An explicit `GITHUB_NUGET_CONFIG` override remains supported. Do not put credentials in URLs or tracked files.

## 7. Publish the coordinated pre-release

Publication runs in the public package-publication repository (`Heretical-Solutions/Heretical-Framework`) once the owner creates and activates it. The two repositories have distinct jobs: the private development repository (`Heretical-Solutions/Heretical-Framework-Dev`) is the source of truth and runs validation and build; the public repository is the package-publication home and runs this `publish` workflow.

Publication is **not** a file copy between repositories, and packages are not promoted as artifacts. Every Framework package publishes to the organization-wide NuGet feed (`https://nuget.pkg.github.com/Heretical-Solutions/index.json`), which is repository-independent; the packages' `PackageProjectUrl` and `RepositoryUrl` metadata already point at the public `Heretical-Framework` repository. What must be correct is **which repository runs the publish workflow**, because `eng/publish-github-packages.sh` stamps each package's `RepositoryCommit` from the running commit at pack time (`git rev-parse HEAD`). If the private development repository published, that stamped commit would be a private-development commit that does not exist in the public repository, so the package's repository link would not resolve. The mechanism is therefore: the validated revision is promoted from the development repository into the public repository's source tree, and the **public repository runs the publish workflow**, so the stamped `RepositoryCommit` names a commit that exists in the public repository. The private development repository never publishes.

Until the public repository exists, run only the local publication path below from the development repository, and do not treat the private development repository as the public publication home.

First complete validation on the merged `master` revision and review the manifest:

```sh
# Expected: 127 packages at 0.1.0-alpha.1
eng/release-manifest.py --verify
```

Then, once the public publication repository exists and is activated, run the manual publication workflow there:

```sh
"/SSD1/Repositories/Heretical Development/infrastructure/woodpecker/artifacts/bin/woodpecker-cli" \
  pipeline create Heretical-Solutions/Heretical-Framework \
  --branch master --workflow publish \
  --var RELEASE_VERSION=0.1.0-alpha.1
```

The workflow exports `RELEASE_VERSION` to the step. The publication script requires `--confirm-publish`, has no interactive prompt, and supplies the classic PAT as the NuGet API key. It does not use `--configfile`; that option is unsupported by `dotnet nuget push`.

For local publication instead, after full preflight:

```sh
eng/publish-github-packages.sh 0.1.0-alpha.1 --confirm-publish
```

Use `--dry-run` to inspect the exact upload set without uploading. Publication is **version-aware and idempotent**: `eng/feed_versions.py` pre-checks the GitHub Packages feed and the run publishes only versions that are not already present, skipping versions already published (GitHub Packages versions are immutable, so an existing version is never overwritten). A dry run prints per-package `would publish` / `would skip` lines plus a `would-publish=N would-skip=M failed=K` summary, and never sends anything to GitHub. It queries the live feed with a `read:packages` credential; without one it warns and marks the summary `(feed state unverified)`. Because of this, after bumping the coordinated version a single manual run publishes everything that changed, and re-running the same version is safe—already-published versions are skipped rather than re-uploaded.

## 8. Verify the real feed

After publication, use a read-only PAT and run (the consumer workflow runs on the public publication repository; the local real-feed check can run from the development repository checkout):

```sh
# Woodpecker consumer workflow:
"/SSD1/Repositories/Heretical Development/infrastructure/woodpecker/artifacts/bin/woodpecker-cli" \
  pipeline create Heretical-Solutions/Heretical-Framework \
  --branch master --workflow consumer \
  --var RELEASE_VERSION=0.1.0-alpha.1

# Or local real-feed verification:
eng/verify-github-consumer.sh
```

The consumer step always runs on the manual event and prints a `Consumer pipeline: event=manual version=… branch=… commit=…` banner, so a run can never look like a bare clone. `eng/verify-github-consumer.sh` enforces an explicit `RELEASE_VERSION` that matches the coordinated manifest as a loud failure (in CI an explicit version is required), and prints a `Consumer verification: version=… selected-packages=… config=…` start banner and a `Consumer summary: … (passed)` line. The `selected-packages=…` banner counts the expected closure, which is **derived at verification time** by `eng/consumer-closure.py`: it reads the consumer's `PackageReference` set and walks the modules' `ProjectReference` graph (mapped through `packaging/release-manifest.json`), so the expected first-party closure tracks the real dependency edges instead of a hand-maintained list. `eng/check-consumer.py` then enforces that the restored closure equals the derived set exactly. It is read-only feed verification: it uses a `read:packages` classic PAT from the same repository-scoped secret and requires no host-side tools (no Docker, no Woodpecker CLI, and no release preflight).

This directly restores Allocations.Async, MVVM, SpacePartitioning, FloatingOrigin.DI, Frustum, Volumes, Grid, Culling, Particles, Networking.FileTransfer, ObjectPools.Interfaces, ObjectPools, ObjectPools.DI, ObjectPools.Decorators, ObjectPools.Decorators.Adoption, ObjectPools.Decorators.Cleanup, Collections, Collections.DI, Readline (with Readline.DI), Repositories, Repositories.DI, Delegates, Delegates.Interfaces, Delegates.Async.Interfaces, Delegates.Async, Delegates.Concurrent, Delegates.DI, and Bags.NonAlloc, checks their exact first-party dependency closure (derived from the consumer's `PackageReference` set walked through the module `ProjectReference` graph, so promoted implementation edges such as `ObjectPools`→`Metadata` and `Synchronization.Time`→`Math.Helpers` are always included), and exercises all twenty API groups. All thirty-nine selected SpacePartitioning/FloatingOrigin/Frustum/Volumes/Grid/Culling/Particles/Networking.FileTransfer/Readline/ObjectPools.Interfaces/ObjectPools/ObjectPools.DI/ObjectPools.Decorators/ObjectPools.Decorators.Adoption/ObjectPools.Decorators.Cleanup/Collections/Repositories/Repositories.DI/Delegates/Delegates.Async.Interfaces/Delegates.Async/Delegates.Concurrent/Delegates.DI post-milestone IDs must be published before this consumer can pass; no real-feed result is claimed by the module PR. If NuGet first finds packages but then times out or reports `Name or service not known`, that is a network/DNS problem, not proof that a package is missing. Retry after connectivity stabilizes.

## 9. Versioning and next releases

The current coordinated version is `0.1.0-alpha.1`. There is no automatic next-version computation. Choose and review the next SemVer:

- next pre-release: `0.1.0-alpha.2`;
- first stable baseline: `0.1.0`;
- breaking pre-release: `0.2.0-alpha.1`;
- stable public compatibility baseline: `1.0.0`.

Use the helper to update every project and first-party dependency:

```sh
python3 eng/set-release-version.py 0.1.0-alpha.2         # preview
python3 eng/set-release-version.py 0.1.0-alpha.2 --write # apply
```

Then review, validate, commit, and publish with the new `RELEASE_VERSION`. The publish run is feed-aware: it publishes the new version for each package that does not already have it and skips packages whose exact version is already published, so a single manual run covers the whole changed train and a re-run is safe. Dependency version constraints are separate from package versions: plain `Version="x"` is a minimum inclusive constraint, while `[x]` is exact-only. Floating/latest is not enabled by default. See [package versioning](package-versioning.md).

## 10. Corrected failure modes and where to look

| Symptom | Actual cause / correct response |
|---|---|
| Publish shows only a `clone` step | The publish step was silently skipped by a step-level `when`/`evaluate` gate (branch/version mismatch) or failed before printing anything. The step now always runs on the manual event and prints a `Publish pipeline: …` banner; the `master`/version guard is a loud, explicit error. Fix the branch/version/secret and re-run the current `master` revision. |
| Consumer shows only a `clone` step | The consumer step was silently skipped by a step-level `when`/`evaluate` gate (the `RELEASE_VERSION != ""` gate was removed) or failed before printing anything. The step now always runs on the manual event and prints a `Consumer pipeline: …` banner; `eng/verify-github-consumer.sh` enforces an explicit `RELEASE_VERSION` matching the manifest as a loud error and prints a start banner and a pass summary. Fix the version/secret and re-run the current `master` revision. |
| `python3: command not found` | SDK image did not contain Python; use the prebuilt CI image, not repeated step installation. |
| `docker: command not found` during preflight | Expected inside a publish/validate step, which runs *inside* the CI image and has no Docker CLI, daemon, or socket. The CI-image check verifies the environment in-container instead of calling `docker image inspect`; a failure here means the cached image or the check script is stale. |
| `woodpecker-cli: command not found` | CLI exists in the workspace but is not on PATH; use its absolute path above. |
| `WARNING: Woodpecker CLI not found … SKIPPING the Woodpecker CLI lint` during preflight | Expected inside a publish/validate step: the CI image has no Woodpecker CLI and the fallback host path is unreachable. The graph was already validated in-container by `eng/check-workflow.py`; the skipped CLI lint validates Woodpecker-specific schema/semantics that `check-workflow.py` does not. Run the CLI lint on the host/agent, then continue. Not a failure. |
| `error: WOODPECKER_CLI is set but not executable` | `WOODPECKER_CLI` points at a non-executable path; fix or unset it. This is an operator error and fails closed. |
| `Type PUBLISH to confirm` hangs | Non-interactive job must use `--confirm-publish`; current publish workflow already supplies it. |
| `Unrecognized option '--configfile'` | `dotnet nuget push` does not support it; use the user-level NuGet config and API key. |
| `explicit SemVer required` | `RELEASE_VERSION` must be exported to the step and match the coordinated manifest. |
| `secret "GITHUB_TOKEN" is not allowed ... manual` | Enable the manual event for the repository-scoped secret and restrict it to the Framework CI image. |
| 401 on publish | Verify the classic PAT has `write:packages` and that it is supplied as the API key. |
| Restore says only `nuget.org` | Use `eng/configure-github-nuget.sh` to create the ignored GitHub config; the consumer now prefers it. |
| 401 on consumer restore | Use a valid classic PAT with `read:packages`, not a publication-only or placeholder credential. |
| Network/DNS timeouts after package discovery | Registry and package are reachable but network is unstable; retry after connectivity recovers. |
| Root-owned generated files | Earlier container output ownership may need host-side ownership correction under ignored `artifacts/` or generated `bin/`/`obj/` directories only. |

The validation scripts still execute `dotnet restore`, `dotnet build`, `dotnet test`, and `dotnet pack`. Python is used for manifest/package/provenance and dependency-closure inspection, and `eng/inspect-release-packages.py` inspects all 127 coordinated packages before publication. Twenty-nine module verification steps use `python3 eng/verify-module.py modules/...` instead of a shell wrapper; that is intentional, not a bypass of .NET validation.

## 11. Current milestone record

As of `master` `58d7267130b929da83c93edd3298494dbb270216`:

- 41 package projects at `0.1.0-alpha.1` with explicit first-party dependencies;
- the full 18-step Woodpecker validation workflow passed through the Docker backend;
- all 343 tests and local package consumers passed;
- GitHub publication of the coordinated pre-release completed successfully;
- real-feed consumer restore was established after correcting the GitHub-specific config and using a valid read-only PAT.

Publication remains a separately authorized manual operation. The next module still receives its own reviewed PR; this milestone does not authorize automatic publication or deletion of old versions. Obsolete-version review is provided by `eng/github-package-retention.py`, which is read-only. Destructive cleanup remains explicitly confirmed and manual.
