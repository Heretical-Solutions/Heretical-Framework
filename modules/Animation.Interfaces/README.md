# HereticalSolutions.Animation.Interfaces

Engine-independent contracts for the Heretical Framework animation family: the time-sorted
curve contracts with tangent modes and wrap behaviour, the host-neutral channel bindings and
masks, and the sampled-clip output sink — the contract surface the Animation core, the
Animation retargeting core, and the Unity bridges bind to.

## Package

- Package ID: `HereticalSolutions.Animation.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none — BCL only (`System`, `System.Numerics` for `Vector3`/`Quaternion`)
- License: MIT (first-party code)

Contains the source `Animation.Interfaces` folder (10 `.cs` files at the pinned revision):
`Curves/` (`ICurve` non-generic marker, `ICurve<TKey>` structural key editing, `ITimedKey`
marker, `ECurveWrap` clamp/loop behaviour, `ETangentMode` free/flat/linear/auto tangent
derivation), `Channels/` (`ChannelBinding` host-neutral target+property address with ordinal
value equality, `EChannelProperty` local-position/rotation/scale/custom kinds, `IChannelMask`
predicate), and `Clips/` (`IClipOutputSink` the write/read-back destination the clip sampler
blends against). It does not contain the curve/channel/clip implementations, the timelines,
the serializers, the Unity bridges, the Animation retargeting family, the `.meta` sidecars,
the asmdefs, or the source plan documents.

The source namespaces (`HereticalSolutions.Animation`, `.Channels`, `.Clips`, `.Curves`) carry
no generation suffix, so nothing was renamed; original identifiers remain only in
`sourcePath`/provenance (see the dossier).

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;

ChannelBinding hips = new ChannelBinding("Hips", EChannelProperty.LocalRotation);

if (hips == new ChannelBinding("Hips", EChannelProperty.LocalRotation))
{
    // value equality; the custom property participates only for
    // EChannelProperty.Custom
}
```

## Scope

This package is the contracts boundary of the Animation family (D-026/D-027): the source
interfaces folder is imported as its own top-level module, and the Animation core
(`HereticalSolutions.Animation`) and the Animation retargeting core reference it. The package
is contract-only — no concrete implementation of any contract lives here (pinned by the
authored contract-shape tests). There is no DI binder in the source interfaces folder
(D-017 binder-less).

The sibling retargeting contracts folder is deliberately NOT part of this
module: at the pinned revision it holds only a placeholder marker with no public
surface, while the real retargeting contracts live in the retargeting core
folder. The finding is recorded in the module dossier; the retargeting
contracts-package split is deferred to the retargeting-core migration batch.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Animation.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests (reflection contract-shape
pins, channel-binding value equality, enum order pins, clip-sink signature pins), inspects
package/provenance, verifies the import hashes against the pinned source revision, and runs
the clean-consumer case (the package closure is first-party-free: exactly this package).

See the [module dossier](../../docs/migration/modules/animation-interfaces.md).