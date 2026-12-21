# HereticalSolutions.Blitz.Native

Engine-independent binding for the first-party **Blitz** web rendering engine (Heretical fork of
[dioxuslabs/blitz](https://github.com/dioxuslabs/blitz), MIT OR Apache-2.0): an offscreen
HTML/CSS rendering engine built on the Vello renderer. This package carries the C# P/Invoke
surface (`HereticalSolutions.Blitz.BlitzNativeExtended`) over the engine's C ABI; the compiled
natives are tracked separately under `lib/blitz/0.5.1/` and deployed by consumers.

## Package

- Package ID: `HereticalSolutions.Blitz.Native`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL only — `System.Runtime.InteropServices`)
- License: MIT (first-party code; the Blitz engine is dual MIT OR Apache-2.0 — the product
  complies under the MIT option, recorded in `lib/blitz/0.5.1/manifest.json` and the module
  dossier)

## Surface

`BlitzNativeExtended` (static class, `DllImport("blitz")`, Cdecl):

- **Scrolling**: `blitz_set_scroll`, `blitz_get_scroll`, `blitz_get_document_size` (document
  size includes content outside the viewport, for scrollbar calculation).
- **User agents**: `blitz_set_user_agent_preset` (the `BlitzUserAgent` enum: Firefox/Chrome/
  Safari across Windows/macOS/Linux plus iOS/Android mobile presets) and
  `blitz_set_user_agent_custom`.
- **Hyperlinks**: `blitz_get_hyperlinks` returns viewport-relative (scroll-adjusted) bounding
  boxes with `href`/`title` ANSI string pointers and node IDs; the managed helpers
  `GetHyperlinksArray` and `FindHyperlinkAtPoint` wrap them for click detection.

The imported source is byte-identical to the first-party binding repository at the recorded
commit; only the package project is retargeted (net10.0, C# 9 pinned).

## Natives

The compiled natives are **not** carried in this package (the repository package-content policy
forbids `runtimes/`/native entries). They are tracked under:

- `lib/blitz/0.5.1/runtimes/linux-x64/native/libblitz.so`
- `lib/blitz/0.5.1/runtimes/win-x64/native/blitz.dll`

with the full provenance manifest at `lib/blitz/0.5.1/manifest.json` (source commit, build
commands, hashes, nupkg byte-identity evidence, sync command, license election). Consumers
deploy the platform-appropriate native next to the application or on the loader search path
(`LD_LIBRARY_PATH` on Linux). Where the native is absent, the entry points fail with the
runtime's standard `DllNotFoundException` — the binding has no guard surface of its own.

**android-arm64 does not exist**: the source repository's `android-arm64` directory is empty at
the recorded commit and the 0.5.1 package never shipped an android native; an android-arm64
build requires an NDK cross-build and is a future on-demand candidate.

## Source provenance

The binding is imported from the owner-provided first-party Blitz repository
(`Heretical-Solutions/Fork-blitz-embedded`) at commit
`456fef140d763265faaa0ee70a20c08e7f7f7d27` (branch `main`, 2026-02-10) — not from the Unity
project's installed `hereticalsolutions.blitz.native` 0.5.1 package. The exact allowlist,
hashes, migration changes, and native provenance record are in
`modules/Blitz.Native/migration.json`; the full audit is in
`docs/migration/modules/blitz-native.md`.

## Tests

`tests/HereticalSolutions.Blitz.Native.Tests` — 11 authored managed-surface tests (enum
ordering, `BlitzHyperlink` sequential-layout size/offsets against the C ABI, ANSI string
marshalling, hit-test geometry). No source tests exist for the binding; no test loads the
native library, so the suite is hermetic.