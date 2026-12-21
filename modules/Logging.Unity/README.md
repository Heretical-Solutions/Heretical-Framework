# Logging.Unity — UPM adapter module (Unity 7 CoreCLR profile)

UPM registry distribution test-set module (D-096/D-097). This module holds the first UPM
**source** package landed in this repository, in the standard module layout:

```text
modules/Logging.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
├── src/
│   └── com.hereticalsolutions.logging.unity.coreclr/   # the actual UPM package root
│       ├── package.json
│       ├── Runtime/               # asmdef + the three ported sources (pinned GUIDs)
│       └── LICENSE.md, README.md
└── tests/                         # reserved for the owner-gated Unity EditMode tests
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation, provenance, and test infrastructure never mix into the
published package payload.

## Provenance

- Source: `Assets/Scripts/Framework/Logging.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only); the three `.cs` files and their
  `.meta` files land byte-identical (see `migration.json`, source/target hashes moved 0).
- The pin carries **no** `.asmdef` for `Logging.Unity`; the assembly definition
  `Heretical.Logging.Unity.CoreCLR` is authored fresh per the D-095 convention with
  `overrideReferences` + `precompiledReferences` to the two projected dependency DLLs.
- The agnostic core is **not** vendored. The consuming project installs the
  `HereticalSolutions.Logging` and `HereticalSolutions.Logging.Interfaces` NuGet
  packages at the project level first (native MSBuild NuGet), then this adapter;
  the asmdef `precompiledReferences` resolve against the project-provided DLLs via
  the generated `ReferencePath` bridge (`eng/unity-nuget-reference-path.py`,
  `docs/migration/upm-distribution.md` §9). The former projected dependency packages
  `com.hereticalsolutions.dependencies.logging` and
  `com.hereticalsolutions.dependencies.logging-interfaces` and the vendored
  `Runtime/Plugins/Managed/` DLLs are removed (D-105).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing. Its local validation is:

```bash
bash eng/verify-upm-registry-graph.sh
```

Publication to the npm registry and the Unity consumer test are **owner-gated**
(`docs/migration/upm-registry-validation.md`; `docs/migration/operator-actions.md`).
Do not install the legacy Mono/netstandard `.unity` profile alongside this CoreCLR
profile — they expose duplicate public types.

## Commands

```bash
# Regenerate the registry test set (leaf-first .tgz set + registry manifest + consumer manifest)
python3 eng/pack-upm-registry.py \
	--lock eng/unity-registry/logging-dependencies.lock.json \
	--nupkg-dir artifacts/upm-registry-build/nupkgs \
	--adapter modules/Logging.Unity/src/com.hereticalsolutions.logging.unity.coreclr \
	--output artifacts/upm-registry/logging \
	--consumer-manifest artifacts/upm-registry/consumer/manifest.json \
	--registry-url "https://npm.pkg.github.com/@heretical-solutions" \
	--registry-scope "com.hereticalsolutions"
```