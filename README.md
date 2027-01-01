# Heretical Framework

Heretical Framework is a suite of independently packaged C# modules: engine-agnostic NuGet
libraries plus separate Unity (UPM) integration packages. Modules target **`net10.0`**.

**Status:** this repository is the **public package-publication home** for Heretical
Framework. Packages use independent SemVer versions (`Major.Minor.Patch` with optional
`--suffix` pre-release labels — per-package version bumps do not require all packages to
share one version). Packages' metadata points to this repository, and release notes are
embedded in each package's `<releaseNotes>` metadata and archived in `packaging/changelogs/`.
Source content is generated from the private development repository by a reviewed,
repeatable promotion step (promotion preserves per-package `<Version>`s). Package
publication is a separate, manually authorized operation and is never a side effect of a
successful build.

## Documentation

- [Quick start](docs/quickstart.md)
- [Build](docs/build.md)
- [Packaging](docs/packaging.md)
- [Package versioning, dependencies, and visibility](docs/package-versioning.md)
- [Compatibility](docs/compatibility.md)
- [Deployment](docs/deployment.md)
- [Helper modules](docs/helper-modules.md)
- [GitHub Packages publication](docs/github-packages.md)
- [CI image and toolchain](docs/ci-image.md)
- [Unity 7 CoreCLR, NuGet, and UPM](docs/unity-coreclr.md)
- [API reference](docs/api/index.html) — Doxygen-generated, one page per module

## Approved architecture

- One Framework product repository, containing independently buildable module folders; no
  submodule per module.
- No `Core` umbrella assembly or `Core` product/module. Source folders formerly compiled
  into Unity's `Core` assembly are ordinary peer modules.
- Plain SDK-style `.csproj` projects for engine-agnostic code; no Unity-generated projects,
  source-linked shadow assemblies, `.meta` files, or Unity dependencies in those projects.
- Separate contracts, implementations, optional integrations, backends, native components,
  and Unity adapters where they have distinct dependencies.
- Generation suffixes (`V2`, `V3`, etc.) are removed from target module, package, assembly,
  namespace, and public type identifiers; original names remain only in source provenance
  and history.
- MIT for first-party code and documentation; third-party dependencies retain their own
  licenses and notices.
- GitHub Packages for NuGet distribution, associated with this repository. Package
  publication is never an automatic consequence of CI success.

## Repository identity

| Field | Value |
|---|---|
| Canonical repository | https://github.com/Heretical-Solutions/Heretical-Framework |
| Product type | NuGet library suite with separate UPM integration packages |
| Maintainers | Heretical Solutions |
| Build mode | Standalone from a canonical product clone; no Unity source repository required |
| License | MIT for first-party content; see [third-party notices](THIRD_PARTY_NOTICES.md) |

## Build and validation

With the exact .NET SDK from `global.json`, Bash, and Python 3, build, test, pack, and verify
a module:

```sh
python3 eng/verify-module.py modules/Math
```

Verify the coordinated release manifest and the package set before publication:

```sh
python3 eng/release-manifest.py --verify
```

See [build](docs/build.md) and [packaging](docs/packaging.md) for the full command set.

## Limitations

Unity packages require the exact supported Unity editor and are not verified by a .NET
build. Local package production does not imply publication. Some IDs added after the
historical 41-package milestone require separate publication approval.
