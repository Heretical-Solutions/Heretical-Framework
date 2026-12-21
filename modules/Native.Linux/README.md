# Heretical Solutions Native.Linux

Engine-independent Linux native shared-object loading and inspection on
`net10.0`: a folder loader that scans for `*.so` files, orders them by their
`ldd`-reported dependencies, loads them through the system `libdl.so` dynamic
loader, and reports every step through events; and a loaded-library inspector
that enumerates the process's mapped shared objects from `/proc/<pid>/maps`
and exposes the `dlopen`/`dlsym`/`dlclose`/`dlerror` P/Invoke surface with
`RTLD_NOLOAD` handle lookup and symbol probing. The package has no Unity
coupling, no third-party NuGet dependencies, and conveys no native binaries —
its only native surface is P/Invoke declarations against the OS `libdl.so`
loader, which is a system library present on every Linux distribution. It
depends on the landed `HereticalSolutions.Logging` package for its inspector
logging.

## Package

- `HereticalSolutions.Native.Linux`: the two source types —
  `NativeLibraryLoader` (static; `LoadLibraries(folderPath)` recursively
  scans the folder for `*.so` files, reads each file's dependencies with
  `ldd`, sorts the files so dependencies load first, and `dlopen`s them with
  `RTLD_NOW`, reporting scan, architecture, load-initiated, loaded, and
  failed events; the source's architecture filter is disabled — every found
  file is treated as matching — and the loader nulls its events after each
  load), and `LoadedLibrariesInspector` (static;
  `GetLoadedSharedObjects()` enumerates the deduplicated absolute paths of
  the current process's mapped `.so` files from `/proc/<pid>/maps`,
  `GetHandleOfSharedObject(path)` looks up an already-loaded object's handle
  with `RTLD_NOW | RTLD_NOLOAD` without loading it, and `GetSymbol` /
  `CheckSymbolExists` probe symbols through `dlsym` with optional
  `dlerror`-based reporting). It depends on `HereticalSolutions.Logging`
  `0.1.0-alpha.1` (which depends on `HereticalSolutions.Logging.Interfaces`
  `0.1.0-alpha.1`).

The package targets `net10.0`; tests target `net10.0`. Source namespace
`HereticalSolutions.Native.Linux` is unchanged from the pinned source (no
generation suffix to strip; D-015 not applicable). The only source-content
migration change is the substitution of the Unity-only
`LoggerFactoryUnity.BuildStaticLogger()` call in `LoadedLibrariesInspector`
with an engine-independent construction over the landed Logging package
(same pipeline shape, `ConsoleSink` instead of `UnityDebugLogSink`); see the
[module dossier](../../docs/migration/modules/native-linux.md).

## Example

```csharp
using HereticalSolutions.Native.Linux;

NativeLibraryLoader.OnLibraryLoaded += file => Console.WriteLine($"loaded: {file}");
NativeLibraryLoader.OnLibraryLoadFailed += (file, error) => Console.WriteLine($"failed: {file}: {error}");

NativeLibraryLoader.LoadLibraries("/opt/myapp/native");

foreach (string so in LoadedLibrariesInspector.GetLoadedSharedObjects())
{
    Console.WriteLine(so);
}
```

The loader fires `OnLoadInitiated(folder, architecture)` before scanning,
`OnSOFound(file)` and `OnSOWithMatchingArchitectureFound(file, architecture)`
per scanned file, and `OnLibraryLoaded(file)` / `OnLibraryLoadFailed(file,
error)` per load attempt. All events are null by the loader after
`LoadLibraries` returns; subscribe before each call.

## Scope

This module is the engine-independent `Assets/Scripts/Framework/Native.Linux`
folder: one package inside the single module `modules/Native.Linux`. The
sibling `Native.Linux.Unity` UPM adapter (`NativeLibraryLoaderUnity`, the
Unity-editor/runtime startup integration) is a separate, unmigrated candidate.
The `SilkNETExtensions.Linux` module is a separate candidate that this module
does not depend on. No native binaries are imported or distributed; the
`libdl.so` P/Invoke surface binds to the operating system's dynamic loader.

## Verification

From the product repository root:

```sh
python3 eng/verify-module.py modules/Native.Linux
```

Builds the package on `net10.0`, runs the authored tests (`/proc` maps
inspection, the `dlopen`/`dlsym`/`dlclose` P/Invoke round trip, `RTLD_NOLOAD`
handle lookup, symbol probe found/missing paths, and the full
scan/sort/load event pipeline over an empty folder, a non-ELF failure
fixture, and a runtime-discovered libc symlink), inspects
package/provenance, and runs the clean three-package consumer. See the
[module dossier](../../docs/migration/modules/native-linux.md).