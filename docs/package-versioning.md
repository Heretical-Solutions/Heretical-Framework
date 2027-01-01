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

## 2. How the next version is chosen

There is **no automatic next-version calculation**. You choose the next coordinated SemVer deliberately and then review it before publishing.

Current version:

```text
0.1.0-alpha.1
```

Suggested progression:

| Situation | Candidate next version |
|---|---|
| Continue early pre-release | `0.1.0-alpha.2` |
| First accepted stable baseline | `0.1.0` |
| Breaking pre-release API/design change | `0.2.0-alpha.1`, then `0.2.0` when accepted |
| Stable public compatibility baseline | `1.0.0` after an explicit stability decision |

Migration generation suffixes (`V2`, `V3`) are source-history identifiers, **not package versions**. Package versions follow SemVer `Major.Minor.Patch[-prerelease]`.

### Preview or apply a coordinated bump

From the Framework repository root:

```sh
# Preview only; does not modify files:
python3 eng/set-release-version.py 0.1.0-alpha.2

# Apply the reviewed coordinated bump:
python3 eng/set-release-version.py 0.1.0-alpha.2 --write
```

The helper updates every package project's `<Version>`, the release manifest, and first-party dependency versions in each module's `migration.json`. It verifies the regenerated manifest. It does not commit, tag, publish, or choose a version for you.

After applying a bump:

1. Review the version and dependency diff.
2. Run `eng/release-preflight.sh`.
3. Run Woodpecker `validate` on the reviewed `master` revision.
4. Commit/review the release change before publication.
5. Run `publish` with `RELEASE_VERSION=<new-version>`.
6. Run `consumer` with the same new version and a `read:packages` token.

The publication script rejects a requested version that differs from the coordinated manifest. This prevents accidentally packaging old source with a new label.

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

## Stable publishing preflight (`NU5104`)

`Directory.Build.props` enables `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, making NuGet warning `NU5104`
("a stable release of a package should not have a prerelease dependency") a pack error on any package targeting a
bare `X.Y.Z` version whose packed nuspec dependencies reference prerelease versions. `eng/per_package_publish.py`
runs `validate_prerelease_dependency_safety` before packing so this fails in seconds at preflight rather than inside
`dotnet pack`. Remedies:

- Publish all manifest packages in one clean wave (`mark-all-for-bump` PR to `master` merged before `publish`, or
  `PUBLISH_ARGS="--mark-all"` directly on `publish`) so intra-repo ProjectReferences resolve to the new target
  `<Version>`s being published together. When a merged `packaging/bump-request.json` carries an explicit `suffix`
  string (including `""`), that marker `suffix` overrides `PUBLISH_SUFFIX`; use a matching marker suffix or
  `--ignore-bump-request` if intentionally bypassing a marker.
- Or publish prerelease targets with `PUBLISH_SUFFIX=alpha` (or matching marker `suffix: "alpha"`).
- Only `HereticalSolutions.BlockoutBrush` (upstream `ManifoldNET [1.0.7-alpha]`, prerelease-only upstream) and
  `HereticalSolutions.Physics.Bepu` (`BepuPhysics`/`BepuUtilities [2.5.0-beta.33]`, prerelease-only upstream) carry
  specific `<NoWarn>` `NU5104` exceptions in their `.csproj` for direct external prerelease pins; all intra-repo
  Framework project dependencies are still verified against target `<Version>`s by preflight and inspection.
