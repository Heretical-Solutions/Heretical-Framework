# HereticalSolutions.Animation

Engine-independent animation data for the Heretical Framework: time-domain Hermite curves,
host-neutral channels and channel masks, clips with events and weighted blending,
deterministic timelines, and primitive-field DTO serialization to JSON and YAML.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Animation.Interfaces` | The curve contracts (`ICurve`, `ICurve<TKey>`, `ITimedKey`, `ECurveWrap`, `ETangentMode`), the channel contracts (`ChannelBinding`, `EChannelProperty`, `IChannelMask`), and the sampled-clip output sink (`IClipOutputSink`). Landed separately as `modules/Animation.Interfaces`. |
| `HereticalSolutions.Animation` | The curve implementations (`FloatCurveT`, `Vec2Curve`, `Vec3Curve`, `Vec4Curve`, `QuatCurve`, their key structs, `CurveEvaluator`, `CurveContinuity`, `CurveOps`), the channels (`AnimationChannel`, `ChannelMask`), the clips (`AnimationClipData`, `ClipEvent`, `ClipSampler`, `ClipBlender`, `BlendLayer`, `ClipOps`, `PoseAccumulator`, `AnimationClipLibrary`, `IAnimationClipLibrary`), the timelines (`TimelineData`, `TimelineTrack`, `TimelineClipRef`, `MarkerTrack`, `TimelineInstance`), and the serialization DTOs plus `AnimationSerializer`/`IAnimationSerializer` (JSON and YAML). |
| `HereticalSolutions.Animation.DI` | `AnimationBinder`, an optional binder that registers the clip library and the text serializer as singletons. Landed separately as `modules/Animation.DI`. |

All packages target `net10.0` and are MIT-licensed. `HereticalSolutions.Animation` consumes
`HereticalSolutions.Animation.Interfaces` and `HereticalSolutions.Math`, and the YAML wire
format consumes YamlDotNet (exact-pinned `18.1.1`); the JSON wire format uses the in-box
System.Text.Json. `HereticalSolutions.Animation.DI` consumes the DI contracts.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

var curve = new Vec3Curve();
curve.AddKey(new Vec3Key(0f, Vector3.Zero, Vector3.Zero, Vector3.Zero, ETangentMode.Linear));
curve.AddKey(new Vec3Key(1f, new Vector3(0f, 2f, 0f), Vector3.Zero, Vector3.Zero, ETangentMode.Linear));

var clip = new AnimationClipData
{
    Name = "hop",
    Duration = 1f,
    Channels = new[]
    {
        new AnimationChannel
        {
            Binding = new ChannelBinding("Hips", EChannelProperty.LocalPosition),
            Vec3 = curve,
        },
    },
};

float height = CurveEvaluator.Evaluate(clip.Channels[0].Vec3, 0.5f).Y; // 1f at the midpoint
```

Serialization round-trips through the primitive-field DTOs:

```csharp
using HereticalSolutions.Animation.Serialization;

var serializer = new AnimationSerializer();
string yaml = serializer.Serialize(clip, EWireFormat.Yaml);

if (serializer.TryDeserialize(yaml, EWireFormat.Yaml, out AnimationClipData restored))
{
    // restored clip; malformed payloads return false without throwing
}
```

## Scope

This package is the implementation boundary of the Animation family: the contracts package
(`HereticalSolutions.Animation.Interfaces`) and the optional DI binder
(`HereticalSolutions.Animation.DI`) are separate packages. It does not contain the Unity
bridges (`AnimationCurveInterop`, `AnimationClipConverter`, `UnityClipSink`, editor
samplers), the Animation retargeting family, or any Unity payload; those are separate later
candidates. The source namespaces (`HereticalSolutions.Animation`, `.Channels`, `.Clips`,
`.Curves`, `.Timelines`, `.Serialization`) carry no generation suffix, so nothing was
renamed; original identifiers remain only in `sourcePath`/provenance (see the dossier).

The source `Animation.Tests` folder rehosts here minus its four `UNITY_EDITOR`-guarded
UnityBridges fixtures, which belong to the future Animation.Unity batch (146 engine-free
tests; the guarded fixtures pin the Unity bridges, which are not part of this package).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Animation
```

Builds the package on `net10.0`, runs the rehosted source test suite (curve evaluation and
tangent modes, wrap behaviour, channels and masks, sampler/blender/clip ops, timeline timing
and event drain, JSON/YAML DTO round-trips and golden wire format), inspects
package/provenance, and verifies the import hashes against the pinned source revision.
Consumer-closure verification is deferred for this module: the feed-free local consumer
restore cannot resolve the YamlDotNet dependency (the Persistence.YAML/Audio.Core
precedent); the exact closure spec is recorded in the module dossier.

See the [module dossier](../../docs/migration/modules/animation.md).