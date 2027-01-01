# GitHub Packages Publication Runbook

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


**Status:** the coordinated `0.1.0-alpha.1` pre-release has been published and the real-feed consumer flow is established. This runbook describes the repeatable procedure for later coordinated releases. Publication remains a separate manually authorized operation. Package publication moves to the future public `Heretical-Solutions/Heretical-Framework` repository (the package-publication home); development and validation happen in the private `Heretical-Solutions/Heretical-Framework-Dev` repository. Publication is not a file copy: the validated revision is promoted into the public repository, which then runs the `publish` workflow, so each package's `RepositoryCommit` names a commit that exists in the public repository (the packages' `RepositoryUrl` already points there). For a consolidated guide including the base-image rationale, corrected cache/isolation interpretation, CLI paths, and troubleshooting, see [CI and publication quickstart](ci-publication-quickstart.md).

The coordinated train currently declares **127 package projects** at `0.1.0-alpha.1`, with first-party NuGet dependencies declared in their `.nuspec` files and validated by local package consumers. Publication is a coordinated, manually authorized operation—not a side effect of a successful build or merged PR. Every package is rebuilt fresh from the exact approved commit and inspected before any upload. Publication is **version-aware and idempotent**: before uploading, the publisher pre-checks the feed through `eng/feed_versions.py` and publishes only versions that are not already present, skipping versions already published (GitHub Packages versions are immutable, so an existing version is never overwritten). After changing modules and bumping the coordinated version, one manual publish run updates everything that changed in a single swoop; re-running an already-published version is safe and skips it.

## 0. Standing rule: public package publication is owner-executed

**When a package needs to be published publicly, the agent notifies the owner and the OWNER performs the publication. Agents do not publish packages publicly and do not change package visibility.** This is a standing owner instruction (2026-12-12), recorded here so every later release follows it.

The rule exists because GitHub Packages NuGet visibility is not automatable:

- **NuGet package visibility defaults to `private` on every publish** and there is **no REST API to change it** (PATCH/PUT on the package endpoint returns 404). The `gh api` visibility route applies to the Container registry (ghcr.io), not NuGet.
- **The organization "Inherit access from source repository" setting covers access *permissions*, not *visibility*.** Verified empirically (2026-12-10): with that setting enabled and a package linked to the public `Heretical-Solutions/Heretical-Framework` repository, a fresh delete-and-republish still came out `private`. Inheritance does not flip visibility on create.
- **The only way to make a NuGet package public is the per-package web UI**: package → Package settings → Danger Zone → Change visibility → Public (type the name, confirm). It is **irreversible** ("once public, cannot be private again") and must be done per package — there is no batch path.

So "publish publicly" is a two-part owner operation: (1) publish the package to the feed (the manual `publish` pipeline or an authorized push), then (2) flip each package's visibility to public in the UI. The agent's boundary is to **notify and prepare** (the package list, the feed state, the URLs); the owner **executes**.

**Verified consumer benefit of public distribution (2026-12-12):** a PUBLIC NuGet package restores **anonymously** — a clean `dotnet restore --no-cache --force` of `HereticalSolutions.Logging.Interfaces` from `https://nuget.pkg.github.com/Heretical-Solutions/index.json` succeeded with no credentials. Public packages therefore need no consumer token for NuGet restore. (This is distinct from the superseded npm/UPM-registry model, where anonymous access returned 401; UPM packages are now distributed by plain Git URL from the public repository, which is also anonymous.)

## 1. What you need to do manually

### A. GitHub Packages tokens

Use **personal access tokens (classic)**. GitHub Packages does not accept a fine-grained PAT for this flow.

| Purpose | Token scope | Additional account permission | Where it goes |
|---|---|---|---|
| Restore packages / inspect inventories | `read:packages` | Read access to the package/organization | Local ignored NuGet config, or Woodpecker `GITHUB_TOKEN` |
| Publish packages | `write:packages` | Write access to the organization/package | Woodpecker `GITHUB_TOKEN` (publication job only) |
| Delete a package version | `read:packages` + `delete:packages` | Admin permission on the package/organization | Local manual cleanup only, never CI |

Create tokens at <https://github.com/settings/tokens>. Use separate tokens for publication and cleanup. Set a short expiration, use a least-privilege account, and record them in an approved secret manager. Do **not** paste them into chat, Git remotes, YAML, tracked files, or shell history. Do not share the existing general-purpose GitHub token with publication jobs.

The organization owner receives admin permission on packages published to the organization. If a package is linked to the private Framework repository, its permissions normally inherit from that repository. NuGet supports granular package permissions, so access may also be adjusted on each package's settings page.

### B. Woodpecker repository activation

1. Start the existing desktop services:

   ```sh
   infrastructure/suite/suite.sh --scale desktop up --without-kan
   ```

2. Sign in to <http://127.0.0.1:8000> using the Woodpecker account's OAuth flow.
3. Activate the repositories in the Woodpecker UI: `Heretical-Solutions/Heretical-Framework-Dev` (private development repository; runs validation/build) and, once the owner creates it, `Heretical-Solutions/Heretical-Framework` (public package-publication repository; runs `publish`/`consumer`).
4. Leave the repository on the existing manual-only trigger policy; disable the GitHub webhook if it is created automatically.
5. Use a **Woodpecker user API token** from your user profile for CLI commands, not a GitHub PAT or agent token. Export it only in your shell session:

   ```sh
   export WOODPECKER_SERVER=http://127.0.0.1:8000
   read -rsp 'Woodpecker API token: ' WOODPECKER_TOKEN; echo
   export WOODPECKER_TOKEN
   ```

   The current environment's `/api/user` endpoint returns 401 without this session. Do not use the database or an agent token to work around it.

### C. Repository publication secrets

In **Woodpecker → Heretical-Framework → Settings → Secrets** (the public package-publication repository; the owner creates and activates it first), create:

| Secret name | Value | Restriction |
|---|---|---|
| `GITHUB_TOKEN` | Classic PAT with `write:packages` (or `read:packages` for consumer-only runs) | Repository scope; manual event; the exact cached Framework CI image used by the public repository's `.woodpecker/publish.yaml` / `.woodpecker/consumer.yaml` |
| `GITHUB_ACTOR` | GitHub account name associated with that PAT | Same restrictions |

For cleanup, **never create a `delete:packages` secret in Woodpecker**. Publication and read-only consumer workflows must not receive deletion privileges. Do not use global secrets for these credentials.

Equivalent CLI setup after activation (replace the token through your secret mechanism rather than typing it in shell history):

```sh
woodpecker-cli repo secret add \
  --repository Heretical-Solutions/Heretical-Framework \
  --name GITHUB_TOKEN --value '<write-packages-token>' \
  --event manual \
  --image 'heretical-framework-ci:0.2.0'

woodpecker-cli repo secret add \
  --repository Heretical-Solutions/Heretical-Framework \
  --name GITHUB_ACTOR --value '<github-account-name>' \
  --event manual \
  --image 'heretical-framework-ci:0.2.0'
```

For a read-only consumer run, temporarily use a `read:packages` token instead. Do not use one token with both write and delete privileges for routine publication.

### D. Local GitHub credentials

Local interactive publication can use a local ignored config at `artifacts/credentials/github-nuget.config`. In CI, `eng/configure-github-nuget-ci.sh` writes NuGet's user-level configuration (normally `/root/.nuget/NuGet/NuGet.Config` in the step container), because `dotnet nuget push` does **not** accept a `--configfile` option. You may override the path with `NUGET_CONFIG_FILE`; keep it outside Git. Create/update a local config with a classic PAT, without printing it:

```sh
eng/configure-github-nuget.sh artifacts/credentials/github-nuget.config <github-account-name>
# Paste the PAT at the hidden prompt.
```

The configuration contains only the Heretical-Solutions feed and is excluded by `artifacts/`. Use `read:packages` for restore/inventory and `write:packages` only for the publication run. Delete or replace the local config after use if your secret policy requires it.

## 2. Pre-publication checklist

- [ ] The release PR is reviewed and merged into `master`.
- [ ] `eng/release-manifest.py --verify` reports **127 packages at `0.1.0-alpha.1`**; the coordinated train is published as a whole and every required ID is separately approved.
- [ ] `master` matches `origin/master`, and the working tree is clean.
- [ ] The exact intended release revision is known (the script uses the current HEAD).
- [ ] Full local preflight passed: `eng/release-preflight.sh`.
- [ ] Woodpecker `validate` was run manually and passed on the same merged revision.
- [ ] Test-only and runtime dependency inventories/notices are current.
- [ ] Package repository URL and exact commit metadata are correct.
- [ ] The intended release version is explicitly approved. Current train: `0.1.0-alpha.1`.
- [ ] The publisher has a `write:packages` classic PAT with organization access.
- [ ] A separate `read:packages` token is available for the post-publish consumer.
- [ ] No package or source file in the tree contains a token, private key, or credential-bearing URL.
- [ ] No tracked `bin/`, `obj/`, `artifacts/`, `.nupkg`, `.dll`, `.so`, `.meta`, or `.trx` files were introduced.

### Run full local preflight

```sh
eng/release-preflight.sh
```

This verifies manifest consistency, branch/clean-tree/origin synchronization, credential hygiene, tracked artifacts, all 45 current module suites (plus the `unity-packaging` step), and this repository's Woodpecker workflow definition, then inspects all 127 coordinated packages (contents, nuspec dependency metadata, license/notices, payload hygiene, and provenance) via `eng/inspect-release-packages.py`. It does **not** publish, tag, activate a repository, or change Woodpecker state. Publication always runs this preflight: there is no `--skip-preflight` bypass.

## 3. Which Woodpecker pipelines to run

This development repository carries a single **manual-only** `validate` workflow in `.woodpecker/`. The `publish` and `consumer` workflows live in the public package-publication repository `Heretical-Solutions/Heretical-Framework` (they were removed from this repository so publication can only run from the public repository, where each package records a `RepositoryCommit` that exists there); the public repository runs them once activated. There is no publication-on-push. Every step uses the cached `heretical-framework-ci:0.2.0` image with `pull:false`, which contains the pinned SDK 10.0.301 and Python 3.12.3 preinstalled. No .NET or Python installation occurs during a step. Run `eng/build-ci-image.sh` once on the agent before the first run; `eng/check-ci-image.sh` verifies the cached immutable image ID. See [CI image](ci-image.md) for build/provenance and update instructions.

| Workflow | Repository | Purpose | Required secrets | Event/branch gate |
|---|---|---|---|---|
| `.woodpecker/validate.yaml` | this development repository | All current builds/tests/package inspections/local consumers | None | Manual/cron, normal scoped checks agent |
| `.woodpecker/publish.yaml` | public `Heretical-Framework` repository | Publish the coordinated package train (version-aware, skips already-published versions) | `GITHUB_TOKEN`, `GITHUB_ACTOR` | Manual only; the step always runs and enforces `master` and a non-empty `RELEASE_VERSION` that matches the manifest (loud failure, never a silent skip) |
| `.woodpecker/consumer.yaml` | public `Heretical-Framework` repository | Restore/test real GitHub feed with read-only credentials | Same variable names, but use a `read:packages` PAT | Manual only; the step always runs and prints a `Consumer pipeline: …` banner, and `eng/verify-github-consumer.sh` enforces a non-empty `RELEASE_VERSION` that matches the manifest as a loud failure (never a silent skip) |

The immutable base SDK provenance is recorded in `packaging/ci/Dockerfile` and `packaging/ci-image.json`:

```text
mcr.microsoft.com/dotnet/sdk:10.0.301@sha256:ea8bde36c11b6e7eec2656d0e59101d4462f6bd630730f2c8201ed0572b295d5
```

`eng/install-prerequisites.sh` is retained only as a manual host fallback; it is not called by CI workflows. Toolchain setup happens at image-build time, not inside step containers. A future host/toolchain profile can make this provisioning separate from pipeline execution, as noted in the workspace infrastructure policy.

### Run from Woodpecker UI

1. Select the relevant repository — `Heretical-Solutions/Heretical-Framework-Dev` for `validate`, and the public `Heretical-Solutions/Heretical-Framework` for `publish`/`consumer` — then **Run pipeline**.
2. Choose **branch `master`** and workflow `validate` (or let all normal workflows run).
3. After it passes, choose workflow `publish` and set:

   ```text
   RELEASE_VERSION=0.1.0-alpha.1
   ```

   If the UI offers only the repository's workflow list, run `validate` first; publication remains a separate manual pipeline.

4. After publication, choose workflow `consumer` with the same version. Replace the publication token with a read-only token when following the recommended separation.

### Equivalent Woodpecker CLI commands

After signing in and exporting `WOODPECKER_SERVER` / `WOODPECKER_TOKEN` as above:

```sh
woodpecker-cli pipeline create Heretical-Solutions/Heretical-Framework-Dev \
  --branch master --workflow validate

woodpecker-cli pipeline create Heretical-Solutions/Heretical-Framework \
  --branch master --workflow publish \
  --var RELEASE_VERSION=0.1.0-alpha.1

woodpecker-cli pipeline create Heretical-Solutions/Heretical-Framework \
  --branch master --workflow consumer \
  --var RELEASE_VERSION=0.1.0-alpha.1
```

`validate.yaml` also supports cron but no automatic publication occurs. `publish.yaml` has no cron event and is manual-only. The publish step no longer uses a silent `when`/`evaluate` gate that could skip the only step and leave a run showing just the clone; the step always runs on the manual event and prints a `Publish pipeline: …` banner, and `eng/publish-github-packages.sh` enforces the `master` branch and a non-empty `RELEASE_VERSION` as loud failures. The publication script then requires that the version exactly match the coordinated manifest version, and the feed pre-check decides per package whether that version is new (publish) or already present (skip). An attempted publication on a non-master branch, with an unset version, or with a version that does not match the manifest is rejected, not silently published. See [Package versioning, dependencies, visibility, and retention](package-versioning.md) for choosing the next version and dependency constraints.

The scoped `zone=local-checks` agent is trusted for developer builds, but ordinary validation containers do not receive the Docker socket. Publication secrets are repository-scoped and restricted to the manual event and pinned image.

## 4. Local publication (alternative to Woodpecker publication)

First run `eng/release-preflight.sh` and configure the local ignored NuGet credentials as above. Then:

```sh
# Inspect what would be pushed without publishing:
eng/publish-github-packages.sh 0.1.0-alpha.1 --dry-run

# Authorized publication, full preflight included:
eng/publish-github-packages.sh 0.1.0-alpha.1 --confirm-publish
```

The actual publication command requires the explicit `--confirm-publish` flag; it never reads interactive input, so a manual pipeline cannot hang on a prompt. The Woodpecker publish workflow supplies that flag. It uses `dotnet nuget push` against `https://nuget.pkg.github.com/Heretical-Solutions/index.json` with the classic PAT supplied through the protected `GITHUB_TOKEN` environment variable as the API key. The token is never printed or put in a URL. NuGet's user-level configuration supplies the feed settings (`/root/.nuget/NuGet/NuGet.Config` in CI, or an explicitly supplied local config); the PAT is used as the API key for authentication. Do not pass `--configfile`; `dotnet nuget push` does not support it. The publisher pre-checks the GitHub Packages feed for every manifest package before uploading and publishes only versions that are not already present; versions already published are skipped, and an immutable version is never overwritten. `--dry-run` prints a per-package `would publish` / `would skip` list and a `would-publish=N would-skip=M failed=K` summary; it queries the live feed when a `read:packages` credential is available, and offline (no credential) it warns and marks the summary `(feed state unverified)`.

Before any upload, the publication script rebuilds **every** package in the coordinated manifest fresh from the current approved commit (deleting any existing `.nupkg` for the version first, so a stale package can never be reused), runs the full-manifest inspection, and then emits the feed pre-check with the publish/skip summary; a non-dry-run invocation always runs `eng/release-preflight.sh` first. The former `--skip-preflight` option has been removed, so publication cannot bypass verification. `--allow-dirty` is accepted only with `--dry-run`.

## 5. Post-publication verification

With a local ignored config containing a `read:packages` PAT:

```sh
eng/verify-github-consumer.sh
```

This restores from the actual GitHub feed (no local package source), validates the exact first-party dependency closure (derived at verification time by `eng/consumer-closure.py` from the consumer's `PackageReference` set walked through the module `ProjectReference` graph — not a hand-maintained list) over Allocations.Async, MVVM, SpacePartitioning, FloatingOrigin.DI, Frustum, Volumes, Grid, Culling, Particles, Networking.FileTransfer, ObjectPools.Interfaces, Collections, and Readline (with Readline.DI), and exercises their APIs. All twenty-three selected post-milestone IDs must already be published. The script verifies the exact package set in the consumer assets file; no `api.nuget.org` fallback is configured. The Woodpecker consumer step always runs on the manual event and prints a `Consumer pipeline: …` banner, and `eng/verify-github-consumer.sh` requires an explicit `RELEASE_VERSION` that matches the coordinated manifest — a mismatch, or a missing version in CI, is a loud error, and the script prints a `Consumer verification: …` start banner and a `Consumer summary: …` pass line. Consumer verification is read-only and needs no host-side tools.

Also open the organization package page:

<https://github.com/orgs/Heretical-Solutions/packages>

For a package not linked to the publication repository yet, use **Connect repository** on its landing page and select the public package-publication repository `Heretical-Solutions/Heretical-Framework`. The package metadata includes `RepositoryUrl` and `RepositoryCommit`; a GitHub link can be created only if the organization admin permits it. Keep visibility private and preserve the intended repository permission inheritance unless a separate access decision is approved.

## 6. Versioning after the first train

Initially publish every accepted package together at the same version. This avoids diamond-dependency version skew and makes compatibility review explicit. When a module changes:

1. Merge and validate its PR first.
2. Decide the next coordinated version (for example, `0.1.0-alpha.2` or `0.1.0` when stability is approved).
3. Update the package versions and `eng/release-manifest.py`'s expected version guard.
4. Regenerate/review the manifest and dependency versions, then run preflight again.
5. Publish only the reviewed train; verify a real GitHub consumer.
6. Tag/release separately if desired; the current scripts deliberately do not create Git tags or GitHub releases.

The publish run is version-aware: for each manifest package it publishes the requested version when the feed does not already have it, and skips the package when that exact version is already published. Because the coordinated train shares one version, a coordinated bump (`eng/set-release-version.py <next-version> --write`, then a reviewed commit) makes every package new in a single run, while a re-run of the same version simply skips everything already published—so there is no per-package bookkeeping and no risk of a duplicate immutable upload. Preview the exact publish/skip set for the current feed with `eng/publish-github-packages.sh <version> --dry-run`.

If independent package versions are introduced later, dependent packages must be rebuilt, retested, and explicitly updated to compatible version ranges rather than silently inheriting old dependency constraints.

## 7. Publication completion checklist

- [ ] The run's `Publish summary` matches the manifest: every intended package was either published or skipped as already-published, and any delta (a package new since the last train) is accounted for.
- [ ] Every package/version exists exactly once on GitHub with no unexpected replacement.
- [ ] Each package is connected to the Framework repository and has the intended visibility.
- [ ] `eng/verify-github-consumer.sh` passed against the real feed.
- [ ] A second clean consumer from another checkout/environment restored the dependency graph.
- [ ] The exact publication revision and package version were recorded.
- [ ] No write or delete token was left in logs, tracked files, URLs, or ordinary validation jobs.
- [ ] The publication token was rotated if any accidental exposure occurred.
- [ ] The next module still receives its own reviewed PR; publication does not merge modules.

## 8. Official references

- [GitHub NuGet registry](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry)
- [GitHub Packages permissions](https://docs.github.com/en/packages/learn-github-packages/about-permissions-for-github-packages)
- [Connecting a repository to a package](https://docs.github.com/en/packages/learn-github-packages/connecting-a-repository-to-a-package)
- [REST package endpoints](https://docs.github.com/en/rest/packages/packages?apiVersion=2022-11-28)
- [Deleting/restoring packages](https://docs.github.com/en/packages/learn-github-packages/deleting-and-restoring-a-package)
- [Woodpecker secrets](https://woodpecker-ci.org/docs/usage/secrets)
- [Woodpecker CLI](https://woodpecker-ci.org/docs/cli)
