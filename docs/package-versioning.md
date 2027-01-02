# Package Versioning, Dependencies, Visibility, and Retention

The Framework uses a **coordinated `0.1.0-alpha.1` pre-release train** across 96 package projects on the ObjectPools decorator (Timers) branch. Project versions, first-party package dependencies, local package consumers, and the release manifest move together deliberately. The previous 41-package publication milestone remains historical; the fifty-six later IDs (two SpacePartitioning, three FloatingOrigin, two Frustum, two Volumes, two Grid, two Culling, two Particles, two Networking.FileTransfer, three Readline, one ObjectPools.Interfaces, one ObjectPools, one ObjectPools.DI, four ObjectPools decorator packages, two Collections, one Collections.DI, two Collections satellites, two Repositories, one Repositories.DI, four Repositories satellites, two Delegates, one Delegates.DI, one Delegates.Async.Interfaces, two Delegates implementation satellites, and eight Synchronization — Interfaces + Time.Timers.Interfaces + Time.Timers + Time.Timers.Persistence + Time.Interfaces + Time + Time.TimerManagers.Interfaces + Time.TimerManagers + DI, and one FSM.Interfaces) require separate publication approval and are not published by this PR.

## 1. Dependency version selection

### Current behavior

Framework projects use direct `ProjectReference` links during development. When packed, those references become normal first-party NuGet dependencies with the coordinated version recorded in each module's `migration.json` and emitted `.nuspec`.

For example:

```xml
<PackageReference Include="HereticalSolutions.Logging.Interfaces" Version="0.1.0-alpha.1" />
```

**Important NuGet detail:** a plain version such as `0.1.0-alpha.1` is a **minimum inclusive version**, not an exact-only constraint. NuGet normally selects the lowest available version satisfying the constraint. To require only one exact version, use a range:

```xml
<PackageReference Include="HereticalSolutions.Logging.Interfaces" Version="[0.1.0-alpha.1]" />
```

Current publication/consumer checks validate the declared dependency metadata and restore against the current coordinated train. They do not silently replace a project's dependency with an unrelated newer package.

### Supported ways to choose versions

| Goal | Example | Meaning |
|---|---|---|
| Exact-only | `[0.1.0-alpha.1]` | Only that exact version is acceptable |
| Minimum version | `0.1.0-alpha.1` | Lowest available version at or above the minimum |
| Explicit compatible range | `[0.1.0-alpha.1,0.2.0)` | Versions within the specified interval |
| Floating latest patch | `0.1.*` | Highest available matching version |
| Floating latest overall | `*` | Highest available version; usually unsuitable for Framework CI |

Use exact-only brackets when compatibility must be pinned to one package version. Use a range only after testing compatibility across that range. Floating/latest is **not enabled by default** in this product's Central Package Management setup and should not be enabled merely for convenience. If a future dependency genuinely requires it, review the compatibility and reproducibility impact first and update lock files and consumer expectations in the same change.

Third-party package versions are pinned in `Directory.Packages.props` and committed lock files. First-party dependency versions are updated together by `eng/set-release-version.py` during a coordinated release bump.

### Changing a dependency constraint

Edit the smallest consuming project/package that owns the dependency. Do not add an unrelated top-level dependency merely to force a version. If a consumer needs a direct dependency to control resolution, document why. After changing a constraint:

1. Review direct and transitive dependency changes and any diamond-version conflicts.
2. Update `migration.json` for the affected module if its package dependency changed.
3. Regenerate/review lock files where applicable.
4. Run the module's build/tests and its package consumer with the intended exact package closure.
5. Update the third-party license inventory and compatibility record if the dependency or version changed.

## 2. How the next version is chosen (canonical SemVer)

Package version cores follow `Major.Minor.Patch` (`X.Y.Z`). Pre-release suffixes are optional
and live on `--suffix LABEL` (`--suffix alpha` → `X.Y.Z-alpha`, `--suffix rc1` → `X.Y.Z-rc1`).
Dots inside `--suffix` (`alpha.1`) and `+` build metadata are rejected so versions never grow
`.1.1.1.1` chains or leave Patch stuck at `0`.

| Bump choice | Effect on `Major.Minor.Patch` | Example from legacy `0.1.0-alpha.1.1` (`--suffix alpha` for second row) |
|---|---|---|
| `--patch` (default when no bump flag supplied) | increments Patch by 1 | `0.1.1` (`0.1.1-alpha` with `--suffix alpha`) |
| `--minor` | increments Minor, Patch → 0 | `0.2.0` (`0.2.0-alpha` with `--suffix alpha`) |
| `--major` | increments Major, Minor → 0, Patch → 0 | `1.0.0` (`1.0.0-alpha` with `--suffix alpha`) |
| `--suffix LABEL` only modifier | appends `-LABEL` to the bumped set core | omitted `--suffix` yields bare `Major.Minor.Patch` |
| Explicit (`--version X.Y.Z` or positional in set-release) | exactly that target (strict SemVer) | `--version 1.2.3 --suffix alpha` → `1.2.3-alpha` |

Conflict rules (operator-visible errors, exit code 2):
- `--patch`, `--minor`, `--major` are mutually exclusive argparse flags.
- `--version` cannot coexist with bump levels (`--minor`, `--major`, `--patch`) or `PUBLISH_BUMP`.
- Pairing `--version X.Y.Z` that already contains a pre-release tag with `--suffix` fails with an
  explanation: pass either tagged `--version 1.2.3-alpha` alone, or `--version 1.2.3 --suffix alpha`.
- Suffixes must be a single label (1–32 chars starting with a letter, alphanumeric/hyphen).

Feed state source for bumps:
- Per-package publish (`eng/publish-changed-packages.sh`) queries highest SemVer precedence version currently on GitHub Packages
  (numeric `0.1.10` > `0.1.2`; release `X.Y.Z` > `X.Y.Z-alpha` of same core), never index `[0]` upload order.
  New packages on first publication use clean `<Version>` core `Major.Minor.Patch` unless `--suffix` or explicit bump flags are supplied.
- Dry runs (`--dry-run`, or Woodpecker `PUBLISH_DRY_RUN=1`, or offline `--offline` from `feed-state.json`) do not touch tracked project/manifest/state files or upload packages.

### Preflight for `NU5104` (stable target depending on prerelease versions)

`Directory.Build.props` sets `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`; therefore NuGet warning
`NU5104` ("a stable release of a package should not have a prerelease dependency") is a **pack failure** whenever
a package targets a prerelease-free version (`X.Y.Z`, no `-suffix`) and its `.nuspec` entry dependency references a
version containing a prerelease label.

Before starting any restore/pack loop (`validate_prerelease_dependency_safety` in `eng/per_package_publish.py`), the
publisher resolves the exact `<Version>` each referenced `ProjectReference` will carry during pack
(target `<Version>` for selected packages, current feed `latest_published` overlay for non-selected packages) plus
direct `PackageReference` pins from `VersionOverride`/`Version` or `Directory.Packages.props`. If a selected stable
target would have a prerelease dependency (and that project does not explicitly list `NU5104` in `<NoWarn>`), publish
aborts **at plan/preflight time before any pack or upload** and names each offending dependency with these remedies:

1. **Publish a coherent wave together** so intra-repo dependencies receive new non-prerelease target `<Version>`
   in the same run: run `mark-all-for-bump` and merge its bump-request review PR into `master` before running `publish`
   (`markAllForBump: true` makes `publish` select every manifest package), or invoke `publish` directly with manual
   `PUBLISH_ARGS="--mark-all"` (all manifest packages bump to clean `patch`/`minor`/`major` target cores). During pack,
   all selected target `<Version>`s are applied to csproj files up front so packed ProjectReference floors reference
   those target versions rather than older feed prereleases.
2. **Pack with a prerelease suffix** (e.g. `PUBLISH_SUFFIX=alpha` when no conflicting bump-request suffix overrides it,
   or re-run `mark-all-for-bump` with `PUBLISH_SUFFIX=alpha` to regenerate and merge a marker carrying that suffix):
   prerelease targets (`X.Y.Z-alpha`) may reference prerelease dependencies under NuGet rules.
3. **Intentional third-party pins carrying a prerelease label with no non-prerelease spelling consumed by this product**
   (never an excuse for unversioned intra-repo Framework dependencies): only where an exact third-party package pin has a
   prerelease label and NuGet.org supplies no matching non-prerelease version with the required contents, the owning `.csproj`
   explicitly lists `NU5104` in its own `<NoWarn>` with a comment naming the exact dependency pin. Across all 263 manifest packages
   those are exactly **5 projects** (covering all four prerelease-labelled `PackageVersion` entries in `Directory.Packages.props`):
   - `HereticalSolutions.BlockoutBrush` (upstream `ManifoldNET` `[1.0.7-alpha]`, upstream publishes exclusively prerelease `-alpha` versions);
   - `HereticalSolutions.Physics.Bepu` (upstream `BepuPhysics` and `BepuUtilities` `[2.5.0-beta.33]`, no matching stable upstream release);
   - `HereticalSolutions.Physics.Jolt`, `HereticalSolutions.Physics.Jolt.Primitives`, and `HereticalSolutions.Physics.Jolt.Queries`
     (`JoltPhysicsSharp` `[2.30.0-heretical.1]`, the Heretical fork containing managed `PhysicsSystem` contact events, published as a
     prerelease-labelled version on the `Heretical-Solutions` GitHub Packages feed — nuget.org `2.30.0` lacks those contact events).

   These individual projects still record exact pinned dependency metadata in their `.nuspec` and pass normal package-content/version inspection.

Note when a `packaging/bump-request.json` marker from `mark-all-for-bump` is present on the publish branch: its JSON
`suffix` (even `""`, which `build_mark_request` serializes as an explicit string rather than `null`) takes precedence
over `PUBLISH_SUFFIX` env; reconcile any desired suffix change by regenerating/merging the marker (or using
`--ignore-bump-request` for an explicitly chosen unpinned run where `level`/`suffix` policy resolves from CLI/env).

Migration generation suffixes (`V2`, `V3`) are historical source provenance identifiers, never package versions.

### Coordinated `--version` / flag bumps (single train when explicitly wanted)

```sh
# Preview only (no file writes):
python3 eng/set-release-version.py --minor --suffix alpha
python3 eng/set-release-version.py 1.2.3              # legacy positional explicit SemVer

# Apply coordinated `<Version>` updates, updating matching manifest entry versions and regenerating manifest:
python3 eng/set-release-version.py --patch --suffix "" --write
```

For Module projects the helper updates `<Version>` inner XML content without touching `<PackageId>` or version numbers inside
`<Description>` strings, aligns central `PackageVersion` pins ONLY for manifest-listed intra-repo package IDs (preserving
`[exact]` bracketing), never rewriting cross-repo Framework package pins. In private Framework-Dev, per-item
`version` fields in module `migration.json` metadata are aligned too. If central `PackageVersion` pins changed,
regenerate and review affected `packages.lock.json` lock files (`dotnet restore <module.csproj> --force-evaluate`)
before running locked-mode verification.

## 3. Public versus private packages

The publication scripts **never change visibility or access permissions automatically**.

### Organization defaults

In GitHub, open the organization → **Settings → Packages → Package Creation** and enable only the visibility types you intend to allow: **Private**, **Public**, or **Internal** where supported. New packages are private by default. Keep new Framework packages private unless public distribution is explicitly approved.

Packages linked to a repository normally inherit that repository's permissions and visibility. To give a package separate granular access/visibility, open its **Package settings** and remove inherited permissions before configuring it independently. An organization owner can also disable automatic inheritance for new packages.

### Per-package visibility

Open the package landing page → **Package settings → Danger Zone → Change visibility**:

- **Private:** restrict access to the intended people/teams.
- **Internal:** visible to organization members where supported.
- **Public:** visible to anyone. **Once public, a package cannot be made private again.**

For NuGet, consumers commonly still need authentication even for public packages. Private packages will not be visible or restorable without the appropriate `read:packages` permission. If you could not see private packages, that usually indicates missing credentials or insufficient permission, not a packaging defect.

Do not change the private Framework repository's visibility just to make a package public. Package visibility and repository visibility/permissions are separate decisions.

## 4. Obsolete versions and cleanup

**There is no automatic or scheduled deletion policy. Cleanup remains manual-only and explicitly reviewed.** Deleting an old version can break consumers and cannot always be undone; GitHub permits restoration only for 30 days and only if the namespace/version was not reused.

### Read-only retention preview

Use the retention helper to produce candidates for review without deleting anything:

```sh
python3 eng/github-package-retention.py \
  --owner Heretical-Solutions --keep-latest 3 \
  --json artifacts/github-retention-review.json
```

By default it reviews active stable versions only. To include prereleases:

```sh
python3 eng/github-package-retention.py \
  --owner Heretical-Solutions --keep-latest 3 --include-prereleases \
  --json artifacts/github-retention-review.json
```

The helper keeps the newest N active versions **by creation timestamp** per package and lists older versions as review candidates with numeric version IDs. It does not infer consumer usage or support status, does not download artifacts, and performs no deletion. Timestamp order is not a substitute for SemVer or consumer-compatibility review.

### Delete only an explicitly confirmed version

After reviewing the preview/inventory and consumer impact, use the existing manual helper with a separate `read:packages` + `delete:packages` classic PAT:

```sh
python3 eng/github-package-delete.py \
  --owner Heretical-Solutions \
  --package HereticalSolutions.Example \
  --version-id 123456789 \
  --confirm-delete-version
```

No retention preview is a deletion instruction. GitHub blocks deletion of public versions with more than 5,000 downloads; use GitHub Support for that case. Do not delete every version of a package unless you intentionally want to delete the package itself.

Full inventory and cleanup safeguards are documented in the operator runbook in the development repository.

## References

- [NuGet PackageReference and version ranges](https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files)
- [NuGet dependency resolution and floating versions](https://learn.microsoft.com/en-us/nuget/concepts/dependency-resolution)
- [GitHub package visibility and access control](https://docs.github.com/en/packages/learn-github-packages/configuring-a-packages-access-control-and-visibility)
- [Deleting and restoring packages](https://docs.github.com/en/packages/learn-github-packages/deleting-and-restoring-a-package)


## Release pipeline audit notes (naming, dependencies, secrets, promotion)

Findings surfaced while unifying promote and publish scripts:

- Root `split('.')` naming defect: versions split on dots turned `0.1.0-alpha.1` into fields like `'0-alpha'` (not `isdigit()`), triggering append `'.1'` (hence `0.1.0-alpha.1.1.1...` where Core Patch never increased and trailing label chains grew). Bumping now always parses numeric `Major.Minor.Patch` and appends pre-release labels only from explicit `--suffix`.
- Global version override dependency corruption: passing `dotnet pack A -p:Version=<V>` or even `-p:PackageVersion=<V>` propagated that value into sibling `ProjectReference` packages and also replaced their `<dependency version=` in A's generated `.nuspec`. Verified live under `dotnet` SDK 10. Publisher now writes `<Version>` tags per csproj (or overlays non-published refs to current time on feed versions temporarily) and never passes global version flags.
- Self-tautology version/id metadata checks in public inspector: `expected` compared nuspec `<version>`/`<id>` against values read from the same nuspec itself rather than `.csproj`. Inspectors now assert `<id> == <Project PackageId>`, `<version> == project <Version>`, and filename `{id}.{version}.nupkg`, while intra-project first-party dependency versions match the **referenced** project's `<Version>` rather than requiring every package to share identical global version.
- MSBuild multiline release-notes switch trap: passing multiline Markdown via `-p:PackageReleaseNotes=...` made MSBuild treat the second line as another switch (`MSB1006: Property is not valid`), and `%0A` unescaping corrupted embedded `"` quotes. Publisher now writes a private `0600` `.props` file (`<PackageReleaseNotes>` element inside XML parser serialization) and imports it via `-p:CustomAfterMicrosoftCommonProps=<props-file-path>` (no newlines on switch args); nuspec text post-pack equality is verified.
- Embedded garbage outputs: old `feed-state.json` in public `Framework` inside item counts diverged from manifest entries (`248` recorded state entries vs `263` manifest packages on master) and lacked baseline commit SHAs; the new state is written atomically with per-package `version`, packed source `commit`, and `timestamp` entries, never overwritten by Dev's non-public commit SHAs during promotion.
- Feeds logging / plaintext credentials cleaned: HTTP errors 401/403/500 no longer interpreted as unpublished packages, tokens omitted from `.git/config` URLs/remote URLs and process arguments, no `git config --global --add`, no token-length logging, NuGet plaintext temp files born mode `0600` inside fresh `0700` directories and cleaned on normal and error exit. `curl` headers carrying tokens on argv removed.
- PR check for dependents with old exact pins: Intra-project nuspec dependencies generated from `ProjectReference` here are minimum version constraints (`version="X.Y.Z"` = `>= X.Y.Z`); if consuming repos use **exact range brackets** `[X.Y.Z]` in downstream code, updating a dependency requires bumping or rebuilding dependent consumers even when no source diff is present. Use `--propagate` to include transitive dependencies on demand.

## Mark-all-for-bump and trim-package-versions pipelines

Two manual-only Woodpecker pipelines maintain **packages owned in this repository's release manifest** (`packaging/release-manifest.json`). They never delete or mutate unrelated packages on the shared GitHub organisation feed.

### 1. `mark-all-for-bump` (`.woodpecker/mark-all-for-bump.yaml`)

Marks packages as needing a SemVer bump **without publishing or deleting any packages**:

1. `verify-release-tooling` runs `test_release_semver.py`, `test_publish_intent_mark.py`, and `test_trim_versions.py` (no secrets).
2. `plan-mark-all-for-bump` prints a dry-run preview of which packages will be marked (no token, no repository modifications).
3. `create-bump-request-pr` constructs `packaging/bump-request.json` on a new `automation/mark-all-bump-...` branch via an isolated `GIT_INDEX_FILE` (leaving the real git index and working tree clean), pushes only that branch, and opens a Pull Request to `master` using GitHub's REST API (Authorization header). It never commits directly to `master`, never force-pushes, never pushes tags.

`packaging/bump-request.json` schema (deterministic JSON, stable keys and no embedded timestamps):
- `schemaVersion`: `1`, `markAllForBump`: `true` (default; subset uses `false` with explicit `packages` list).
- `bumpLevel`: `"patch"` (default) / `"minor"` / `"major"`.
- `suffix`: string label such as `"alpha"` OR explicit empty string `""` for bare `X.Y.Z`. Storing `""` explicitly also shields the marked bump from ambient `PUBLISH_SUFFIX` in whatever environment later runs `publish`.

Once the PR is reviewed and merged to `master`, run the normal manual `publish` workflow on that master revision:
- Standard publisher reads `packaging/bump-request.json` and bumps all marked packages absent source changes, from highest live SemVer feed version per package, using the marked level and suffix unless caller overrides flags explicitly (counting conflict rules: explicit different `--minor`/`--major` vs marker `bumpLevel`, differing `--package` subset vs `markAllForBump: true`, or explicit different `--suffix` returns clear errors with hint to resolve marker or pass `--ignore-bump-request` / `PUBLISH_IGNORE_BUMP_REQUEST=1`).
- Packs and inspects ALL selected packages before ANY upload, uploads in ProjectReference topological order, and saves changelogs inside `<releaseNotes>` and in `packaging/changelogs/`.
- After at least one package was **actually published successfully**, deletes/consumes `packaging/bump-request.json` in working tree so the publisher's isolated `automation/...` bookkeeping PR branch commit contains **that marker's deletion** (consumed exactly once). Dry runs never remove markers, and failed runs that never push any package leave the marker intact.

Manual variables for `mark-all-for-bump`:
- `PUBLISH_BUMP` = `patch` (default) | `minor` | `major`
- `PUBLISH_SUFFIX` = optional label (`alpha`); empty or unset produces `-` free plain core omitted in marker (default `""`).
- `PUBLISH_PACKAGES` = comma-separated manifest package IDs to restrict marking (omit to mark all).
- `PUBLISH_DRY_RUN` = `1` runs all three steps in dry-run mode only (no PR opened, even though step 3 normally carries `--open-pr`).
- `MARK_BRANCH_NAME` = optional explicit safe branch name for the marker PR head (must not be `master` or `main`).

Token secrets for `mark-all-for-bump` must allow `manual` events in Woodpecker and have Git `contents` / `repo` write permissions to push branches and open Pull Requests. It uses this repository's release secret names (`GITHUB_TOKEN`/`GITHUB_ACTOR` on public `Heretical-Framework`; `github_token`/`github_actor` on `Heretical-Engine-Modules-Dev`).

**Alternative instant bump all directly (bypass marker PR review):** run the existing `publish` pipeline with manual variable `PUBLISH_ARGS` equal to `--mark-all` (alias for `--force-all` / all-packages bump). Add level and suffix in one string, e.g. `--mark-all --minor --suffix alpha`. It routes through all standard unit-test, clean-tree, pack+inspect before upload and ProjectReference topological rules.

### 2. `trim-package-versions` (`.woodpecker/trim-package-versions.yaml`)

Permanently deletes old **published versions** on GitHub Packages, keeping only the highest **latest versions** per package:
- Default rule (`--keep 1`, default): keeps exactly **one** highest SemVer version per package on feed (numerical SemVer precedence, not API creation order or textual alphabetical ordering: `0.10.0` > `0.2.0`, release `0.1.1` > prerelease `0.1.0-alpha...`, and numeric prerelease identifiers compare numerically). Everything else on feed for that package is scheduled for deletion using the server's **integer version ID**: `DELETE /orgs/{owner}/packages/nuget/{encodedPackageId}/versions/{intId}`. URLs never put version-name strings like `0.1.0-alpha.1.1.1` into the deletes path.
- Optional `--keep N` or manual `TRIM_KEEP=N` (strictly integer `N >= 1`; zero/negative/non-numeric fail with exit code 2 **before any HTTP request**) keeps N newest versions per package instead. Keeping zero versions is never permitted.
- Scope by default: all package IDs declared in this repo's `packaging/release-manifest.json`. Filtering with `TRIM_PACKAGES=...` / `--package` only narrowed to IDs inside that manifest; non-manifest package IDs fail exit code 1 **before any HTTP call** so shared GitHub organisation packages outside this repository cannot be pruned accidentally.

Pipeline safety stages:
1. `verify-release-tooling` runs unit tests covering SemVer selection, keep>=1, non-overlaps, scope preflight, and per-item failure reporting without feed tokens.
2. `plan-package-version-trim` ALWAYS runs `--dry-run` (zero DELETE calls). It prints explicit `KEEP:` and `DELETE:` version names for every selected package and writes full machine report to `artifacts/package-cleanup/trim-plan.json`. Inspect this log before execution runs.
3. `execute-package-version-trim` runs only after plan step succeeded (pass `--confirm-delete-versions` to script):
   - **Token pre-flight for classic OAuth scopes**: before any DELETE it reads the `X-OAuth-Scopes` response header and checks it lists `delete:packages` (fine-grained PATs token metadata not returning this header proceed but fail fast on first tested response). Required token scope set: `delete:packages` (and `read:packages` / `write:packages` / `repo` required by GitHub org package permissions). Token is sent only in HTTP `Authorization` headers (never URLs, argv, git configs or logs). Tokens must be configured in Woodpecker to permit the `manual` event!
   - **Fresh per-package snapshot at execution time**: before processing each package, re-fetches its live version listing and constructs fresh keep/delete sets. Any version uploaded AFTER that listing snapshot is not in that package's computed deletion list and therefore cannot receive a DELETE call.
   - **Pre-delete invariant assertion**: checks disjoint sets of kept and deleted version IDs AND version names; raises immediately if anything overlaps.
   - **Token/auth 401 or 403 failure aborts loop IMMEDIATELY** (never continues deleting loop pounding other versions). A partial `artifacts/package-cleanup/trim-execution-report.json` is written recording progress so far (`deleted`, `alreadyAbsent`, `failed`, `abortedOnAuthError`, remaining needs-recheck packages) and process exits with code `3`. Proper retry simply re-runs with corrected token.
   - **Policy-protected individual versions** (e.g., HTTP 409 protected by retention rule / version security restriction, 400/422 policy denials) are recorded into `failed` list; remaining unprotected other versions continue processing until completion, then full report shows `completed: true` with failed count and script exits non-zero (`1`) so operator knows prune had leftovers. Already deleted versions return HTTP 404 on missing retry and count as `alreadyAbsent` (idempotent, not error).

### Important warnings and recommended order
- Deleted GitHub Packages versions are **irreversible** (GitHub Packages versions with the same version numbers with identical tags after deletion). Always run and read the `plan-package-version-trim` preview output before trusting a run on important packages.
- **Bump first, trim second!** Do not trim before clean semver bumps are published when feed currently contains legacy chains:
  - If highest SemVer still happens to be `0.1.0-alpha.1.1...` (only prereleases exist for that highest core and chain will stay highest SemVer), default `--keep 1` WILL keep that prerelease while older versions are deleted. The tool emits a loud warning for any top kept version carrying prerelease tag.
  - Recommended clean cutover sequence:
    1. Run `mark-all-for-bump` and merge its PR (or run `publish` directly with `PUBLISH_ARGS="--mark-all"`) and run normal **`publish`** so all packages publish clean `Major.Minor.Patch` versions (e.g., `0.1.1`, or `0.1.1-alpha` if `--suffix alpha` intended). Review that `0.1.1` is on the feed.
    2. Once clean versions outrank old malformed `.alpha.1.1` versions, run `trim-package-versions` with `TRIM_KEEP=1` (default) so they delete old alpha chains and older builds and leave **only clean version(s)** per package. Verify final re-run of trim reports zero deletions remaining.
  - **Downstream lockfile/consumer behaviour**: deleting old versions WILL cause consumers that exact-pinned (`[0.1.0-alpha...]`) or pin lockfiles referencing those versions to fail NuGet restore until consumer `PackageReference`, `Directory.Packages.props` pins, and `packages.lock.json` files are updated to the clean successor version. Pin migration is a separate consumer-repo step (and expected once prune completes).
