# Math.Unity — UPM adapter module (Unity 7 CoreCLR profile)

Port of the engine-boundary math conversions (`Math.Unity`) into a Git-installable UPM
**source** package, in the standard module layout:

```text
modules/Math.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.math.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── Runtime/               # asmdef + the two ported conversion sources (retained GUIDs)
        ├── Tests/EditMode/        # EditMode conversion tests + test asmdef
        └── LICENSE.md, README.md
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation, provenance, and test infrastructure never mix into the published
package payload.

## Distribution model (Option C: Git adapter + NuGet-projection dependency)

This module is an instance of the **Option C** model, distinct from the Logging.Unity
self-contained model:

- The adapter is a source-only UPM package installed by a **Git URL** pointing at this package
  inside the public `Heretical-Framework` repository.
- Its `package.json` declares the dependency
  `com.hereticalsolutions.dependencies.math: 0.1.0-alpha.1`. That dependency package is **not**
  hand-written source and is **not** vendored into the adapter; it is a generated projection of
  the framework NuGet package `HereticalSolutions.Math` `0.1.0-alpha.1`, produced by
  `eng/pack-unity-dependencies.py` from the reviewed lock
  `eng/unity-registry/math-dependencies.lock.json`.
- Unity resolves a `package.json` dependency only from a UPM registry or an embedded package, and
  a `package.json` `dependencies` entry cannot itself be a Git URL. A consumer that Git-installs
  this adapter must therefore also provide `com.hereticalsolutions.dependencies.math` as an
  **embedded package** under `Packages/`, projected from the lock. See
  `docs/migration/upm-distribution.md` for the exact command sequence and the registry-publication
  alternative (an owner-gated future option).

## Provenance

- Source: `Assets/Scripts/Framework/Math.Unity/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The two conversion `.cs` files land
  with their conversion logic byte-identical; consumer-facing XML documentation was added to
  every public member (D-049), so the target hashes differ from the source pin (documented in
  `migration.json`). `.meta` GUIDs are the Unity-generated GUIDs of the verified proof package.
- Dependency projection: the exact reviewed nupkg is pinned in
  `eng/unity-registry/math-dependencies.lock.json` (sha256
  `617be0e67dab84233f0955ba1c15f2f01353acaac53d9a1d9cdab14ae5951f86`).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing.
Its local validation is the reproducible dependency projection plus a real Unity consumer. Place
the pinned nupkg (`HereticalSolutions.Math.0.1.0-alpha.1.nupkg`, sha256
`617be0e67dab84233f0955ba1c15f2f01353acaac53d9a1d9cdab14ae5951f86`) alongside the lock and run
the projection tool:

```bash
python3 eng/pack-unity-dependencies.py \
	eng/unity-registry/math-dependencies.lock.json \
	--output artifacts/upm/math
```

The projection is deterministic (two runs are byte-identical) and reproduces the exact
`Runtime/Plugins/Managed/HereticalSolutions.Math.dll` (sha256
`3ab5de2413ae753b6406d88b058a3e5803224aacf3cd34734dce2c8a06dd2c90`) that the verified Unity
consumer loads. Adapter-side validation (`package.json` dependency declared, one asmdef under
`Runtime/`, source-only, unique `.meta` GUIDs) is enforced by a real Unity/UPM consumer, not a
Python packaging test.

Do not install the legacy Mono/netstandard `.unity` profile alongside this CoreCLR profile — they
expose duplicate public types.
