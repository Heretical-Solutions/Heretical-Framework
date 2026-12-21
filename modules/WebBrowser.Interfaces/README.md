# HereticalSolutions.WebBrowser.Interfaces

Engine-independent contracts for the Heretical Framework web browser family. This package
carries the contract surface only; the implementation lives in `HereticalSolutions.WebBrowser`.

## Package

- Package ID: `HereticalSolutions.WebBrowser.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Blitz.Native` (the contracts' hyperlink/user-agent
  signatures use `BlitzNativeExtended.BlitzHyperlink` / `BlitzNativeExtended.BlitzUserAgent`)
- License: MIT (first-party code)

## Surface

- `IWebBrowser` — the browser surface: initialization, navigation (`NavigateToUrl`, `Reload`,
  `GoBack`, `GoForward`, `Resize`), scrolling (`SetScroll`, `ScrollBy`), hyperlinks, user agents,
  bookmarks, history, offscreen `Render`, and the `PageLoaded` / `FrameRendered` /
  `NavigationStarted` / `ErrorOccurred` events.
- `IHTMLRenderer` — the offscreen rendering surface over the Blitz engine: document loading
  (HTML/URL/base URL), viewport control, pixel rendering, scrolling, document size, user agents,
  hyperlinks, and resource waiting.
- Data contracts: `Bookmark` (title/url/creation-time entry), `PixelFormat` (RGBA8/BGRA8/RGB8),
  and the `DocumentLoadedEventArgs` / `ErrorOccurredEventArgs` / `NavigationStartedEventArgs` /
  `RenderCompletedEventArgs` event arguments.

The source ships XML docs on some types and methods but not every public member; the package
suppresses CS1591 to preserve the imported sources byte-identical (the landed Logging.Interfaces
and Blitz.Native precedent).

## Native dependency

The implementation package P/Invokes the Blitz native engine (`libblitz.so` / `blitz.dll`); the
compiled natives are tracked under `lib/blitz/0.5.1/` by the `HereticalSolutions.Blitz.Native`
module and deployed by consumers. This contracts package itself calls no native code.

## Source provenance

Imported from `Heretical-Solutions/Heretical-Unity-Projects` at commit
`e095e8099479b0028f83e968934f43380af4cd0d` (folders `Assets/Scripts/Framework/Web browser.Interfaces`
plus the two contract data types `Bookmark` and `PixelFormat`, which the source folders place in
the implementation folder but the contracts reference — moved here, byte-identical, recorded in
`modules/WebBrowser.Interfaces/migration.json`). The Unity-only DearImGui UI
(`Web browser/UI`) and the Unity demo/test script (`Web browser/Unity`) are excluded as
Priority-4 UPM-track candidates. The exact allowlist, hashes, and migration changes are in
`modules/WebBrowser.Interfaces/migration.json`; the full audit is in
`docs/migration/modules/web-browser.md`.

## Tests

`tests/HereticalSolutions.WebBrowser.Interfaces.Tests` — authored NUnit suite covering the event
arguments, the pixel-format and bookmark data contracts, the declared interface surface, the
contracts-package placement, and a minimal consumer-side `IWebBrowser` implementation. No test
loads the native library, so the suite is hermetic.