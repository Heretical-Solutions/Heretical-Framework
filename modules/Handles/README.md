# HereticalSolutions.Handles

Engine-independent resource handles for the Heretical Framework: the
generation-stamped `Handle<T>` value type and the slot-recycling
`HandleRegistry<T>`, extracted from the rendering module's view-handle
reference into a general-purpose, view-agnostic pool-proof handle.

## Package

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Handles` | `Handle<T>` (readonly struct: `Index` + `Generation`, `IsValid`, static `None`, equality, `ToString`) and `HandleRegistry<T>` (slot array + per-slot generation counters + free-slot stack: `Register`, `TryResolve`, `Unregister`, `TryResolveByIndex`). |

The package targets `net10.0`, is MIT-licensed, and depends only on other
Heretical Framework packages and the BCL:
`HereticalSolutions.Handles.Interfaces` (the `IHandle` contract).

## Example

```csharp
using HereticalSolutions.Handles;

var registry = new HandleRegistry<MeshResource>();

Handle<MeshResource> handle = registry.Register(resource);

if (registry.TryResolve(handle, out MeshResource value))
{
    // use value
}

registry.Unregister(handle);

// The removed handle (and any handle for the slot's previous occupant)
// now fails resolution instead of aliasing the recycled slot.
```

## Behavior

- **Generation safety** — every registration stamps the handle with the
  slot's current generation; `TryResolve` rejects any handle whose generation
  no longer matches, so a stale handle can never resolve the new occupant of
  a recycled slot (ABA-safe).
- **Immediate invalidation** — `Unregister` bumps the generation at once; the
  removed handle stops resolving immediately, and double-unregister returns
  false.
- **Slot recycling** — unregistered slots are pushed onto a free-slot stack
  and reused; a reused slot keeps its index but advances its generation. The
  counter is never reissued until it wraps (over two billion reuses of a
  single slot), and generation 0 is never issued.
- **Hot-path escape hatch** — `TryResolveByIndex` resolves by slot index
  alone for callers that hold the slot alive by other means; it is not
  ABA-safe and its emptiness guard distinguishes cleared slots only for
  reference-type registrations.
- **Multi-type** — each `HandleRegistry<T>` is an independent pool; the same
  slot index in two registries is unrelated.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Handles
```

Builds both packages, runs the module test suite (handle value semantics and
registry behavior), inspects package/provenance, and compiles consumers
against the exact declared closures (contracts-only and full implementation).