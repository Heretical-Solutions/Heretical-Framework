# HereticalSolutions.WebBrowser

Engine-independent web browser implementation for the Heretical Framework: offscreen HTML/CSS
rendering over the first-party **Blitz** engine, with a navigation/history/bookmark/scrolling
browser surface on top of the `IHTMLRenderer` contract.

## Package

- Package ID: `HereticalSolutions.WebBrowser`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.WebBrowser.Interfaces`,
  `HereticalSolutions.Blitz.Native`, `HereticalSolutions.Logging.Interfaces` (all first-party;
  BCL only otherwise)
- License: MIT (first-party code; the Blitz engine is dual MIT OR Apache-2.0 — the product
  complies under the MIT option, recorded in `lib/blitz/0.5.1/manifest.json` and the Blitz.Native
  module dossier)

## Surface

- `WebBrowser` (`IWebBrowser`) — initialization, URL navigation with history (forward-history
  truncation, back/forward traversal, reload), bookmarks (empty-URL rejection, duplicate
  ignore, null-title fallback), clamped scrolling, hyperlinks, user-agent presets/custom agents,
  offscreen frame retrieval, and the `PageLoaded` / `FrameRendered` / `NavigationStarted` /
  `ErrorOccurred` events. HTML fetching uses `HttpClient`/`File` only on the renderer's
  non-URL-loading fallback path; the shipped `BlitzRenderer` supports URL loading natively.
- `BlitzRenderer` (`IHTMLRenderer`) — the Blitz offscreen renderer: context lifecycle,
  `blitz_load_html` / `blitz_load_url` / `blitz_wait_for_resources` / `blitz_render` pixel output
  (RGBA8/BGRA8/RGB8), viewport resizing, scrolling, document size, user agents, hyperlink
  extraction, and base-URL resolution.
- `WebBrowserFactory.CreateBrowser(width, height, logger)` — constructs the browser without
  loading native types until `Initialize`/`Render` is called.
- Internal `BlitzNative` — the low-level P/Invoke bindings for the base Blitz C ABI
  (init/version/context/load/render/free/error); the extended surface (scroll, document size,
  user agents, hyperlinks) comes from `HereticalSolutions.Blitz.BlitzNativeExtended`.

The source ships XML docs on some types and methods but not every public member; the package
suppresses CS1591 to preserve the imported sources byte-identical (the landed Logging.Interfaces
and Blitz.Native precedent).

## Natives

The compiled natives are **not** carried in this package (the repository package-content policy
forbids `runtimes/`/native entries). They are tracked under `lib/blitz/0.5.1/` by the
`HereticalSolutions.Blitz.Native` module with a provenance manifest; consumers deploy the
platform-appropriate native next to the application or on the loader search path
(`LD_LIBRARY_PATH` on Linux). Where the native is absent, the P/Invoke entry points fail with the
runtime's standard `DllNotFoundException`.

## Behavior notes (carried from the source)

- `WebBrowser.Initialize()` loads a hard-coded default page
  (`https://motherfuckingwebsite.com`) fire-and-forget; consumers that do not want it can
  `LoadHtml`/`NavigateToUrl` immediately after initialization.
- Document dimensions used for scroll clamping are only refreshed inside `Render()`; scrolling
  before the first render clamps to zero.
- `SetUserAgent` before initialization only records the preset (no renderer call yet); the
  default preset applied at initialization is `FirefoxLinux`.

## Source provenance

Imported from `Heretical-Solutions/Heretical-Unity-Projects` at commit
`e095e8099479b0028f83e968934f43380af4cd0d` (folder `Assets/Scripts/Framework/Web browser`,
engine-independent files only). The Unity-only DearImGui UI (`Web browser/UI`) and the Unity
demo/test script (`Web browser/Unity`, which also references the superseded StanleyVM family)
are excluded as Priority-4 UPM-track candidates; the source `module.dependencies.json`
(declares Blitz.Native 0.1.0, superseded by the landed 0.5.1 binding) is excluded in favor of the
product's project references. The exact allowlist, hashes, and migration changes are in
`modules/WebBrowser/migration.json`; the full audit is in `docs/migration/modules/web-browser.md`.

## Tests

`tests/HereticalSolutions.WebBrowser.Tests` — authored NUnit suite covering the browser
lifecycle (initialization, default page, render/document-size, load, dispose/unsubscribe),
navigation history semantics (append/truncate/back/forward/reload/clear), scroll clamping,
bookmarks, hyperlinks, user agents, viewport resizing, and the factory. All tests run against an
in-memory `IHTMLRenderer` test double and a recording logger, so no test loads the native
library and the suite is hermetic.