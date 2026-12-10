# HereticalSolutions.TextEnrichers

Engine-independent cowsay-style text-enrichment contracts and implementation.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.TextEnrichers.Interfaces` | `ICowsay` and `EBubbleStyle` | None |
| `HereticalSolutions.TextEnrichers` | `Cowsay` renderer and `CowsayLogEnricher` | TextEnrichers.Interfaces and Logging.Interfaces |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies. The source was written from scratch; no third-party cowsay implementation is included.

## Example

```csharp
using HereticalSolutions.Logging.Enrichment;

var cow = new Cowsay();
Console.Write(cow.Say("Moo!"));

var errorCow = cow.Clone();
errorCow.Eyes = "xx";
var enricher = new CowsayLogEnricher(cow)
    .SetAppearance(ESeverity.ERROR, errorCow);
```

The renderer supports speech/thought bubbles, custom art/pivots, substitutions, wrapping, independent clones, and severity-specific log appearances. Use `CowsayLogEnricher` as a branch enricher so it processes the fully formatted branch message without changing other sinks.

## Scope

Unrelated logging integrations, `.meta`, asmdefs, Unity, and `Core` code are excluded. No DI binder is added for the mutable renderer.

## Verification

```sh
eng/verify-text-enrichers.sh
```

Builds both packages, runs focused renderer/enricher tests, inspects package/provenance, and validates interface-only and implementation consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/text-enrichers.md) and [verification evidence](../../docs/migration/modules/text-enrichers-verification.md).
