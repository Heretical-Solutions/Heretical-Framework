# Heretical Solutions SilkNETExtensions.Linux

Linux-native SDL proxy-loader utilities for Silk.NET on `net10.0`: an SDL2
context factory that enumerates candidate SDL2 library names through
Silk.NET.SDL's internal library-name container and loads them through a proxy
`LibraryLoader` that reuses the process's already-loaded shared objects. The
package has no Unity coupling; both source files land byte-identical from the
pinned source.

## Package

- `HereticalSolutions.SilkNETExtensions.Linux`: the two source types —
  `SilkNETExtensionsLinux` (the public static factory: `GetApi()` resolves
  `Silk.NET.SDL.SDLLibraryNameContainer` by reflection to enumerate candidate
  SDL2 library names and builds the `Sdl` API over the first context that
  resolves, throwing when the container type is absent;
  `CreateDefaultContext(string[])` tries each candidate through the proxy
  loader and falls back to `Sdl.CreateDefaultContext`;
  `TryCreateDefaultNativeContext(string, out DefaultNativeContext)` creates an
  `UnmanagedLibrary` through the proxy loader) and `ProxyLibraryLoader` (an
  internal `LibraryLoader` subclass that pre-seeds its handle cache from the
  process's already-loaded shared objects via
  `HereticalSolutions.Native.Linux.LoadedLibrariesInspector`, delegates the
  three protected `Core*` hooks to the platform default loader through cached
  `NonPublic` reflection `MethodInfo` handles, and caches newly loaded
  handles). It depends on `Silk.NET.Core` `[2.23.0]` and `Silk.NET.SDL`
  `[2.23.0]` (both exact-pinned, both MIT) and on the first-party
  `HereticalSolutions.Native.Linux` module.

The package targets `net10.0`; tests target `net10.0`. Source namespace
`HereticalSolutions.SilkNETExtensions.Linux` is unchanged from the pinned
source (no generation suffix to strip; D-015 not applicable), and neither file
carries `///` documentation or migration vocabulary (D-049 no-op); both files
are byte-identical to the pin. See the dossier for the full audit.

## Dependencies and merge order

`HereticalSolutions.Native.Linux` (`LoadedLibrariesInspector`) is landed by
the parallel `feat/native-linux` candidate. This module's `ProjectReference`
targets that module's folder, so this branch builds only after that merge — a
recorded merge-order limitation, not a defect (the `Audio.Core` precedent).

`Silk.NET.Core` 2.23.0 is declared **directly** by this module: the source
consumes `Silk.NET.Core.Loader` (`LibraryLoader`, `UnmanagedLibrary`,
`PathResolver`) and `Silk.NET.Core.Contexts` (`INativeContext`,
`DefaultNativeContext`) types, so it is no longer only a transitive dependency
of `Silk.NET.SDL`. Its MIT license text was already captured for the DearImGui
batch (`licenses/Silk.NET-2.23.0-LICENSE.txt`); no new license capture was
required.

## Tests

The authored suite pins the proxy loader's construction guards (the cached
`NonPublic` reflection targets on the platform default loader, the
loaded-library cache), the unknown-library guard paths
(`TryLoadNativeLibrary` → false, `TryCreateDefaultNativeContext` → false +
null, `CreateDefaultContext` fallback → `FileNotFoundException`), and the
reflection contract `GetApi` depends on (`SDLLibraryNameContainer`, its public
parameterless constructor, and `GetLibraryNames` → non-empty candidate names).
Real SDL2 loading requires a native `libSDL2` and the merged
`Native.Linux` runtime and is deliberately not asserted.