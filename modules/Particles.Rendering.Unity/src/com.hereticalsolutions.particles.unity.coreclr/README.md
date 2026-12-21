# com.hereticalsolutions.particles.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework particle system stack — the
render driver, the Unity authoring/inspector surface, and the editor tooling of the
particle Unity family, ported from the source `Particles.Rendering.Unity`,
`Particles.Unity`, and `Particles.Unity.Editor` families over the landed
engine-independent `HereticalSolutions.Particles` core.

The landed core simulates and emits render commands through the
`IParticleRenderCommandBuffer` seam but ships no renderer (`NullParticleRenderSink` is
its headless default). This adapter **is** that renderer plus the in-framework pump and
inspector: it turns the core's emitted commands into visible Unity geometry, and
`ParticleSystemBehaviour` owns an instance and drives it from the scene.

- Render-driver assembly: `Heretical.Particles.Rendering.Unity.CoreCLR`; namespace
  `HereticalSolutions.Particles.Rendering.Unity`.
- Behaviour assembly: `Heretical.Particles.Unity.CoreCLR`; namespace
  `HereticalSolutions.Particles.Unity`.
- Editor assembly: `Heretical.Particles.Unity.Editor.CoreCLR`; namespace
  `HereticalSolutions.Particles.Unity.Editor` (Editor platform only).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Components

- `UnityParticleMeshRenderer` — the CPU-expand render driver. Implements
  `IParticleRenderCommandBuffer`: consumes the core's CPU-expanded vertex/index stream
  (`SetVertexStream` + `Draw`), fills a reused dynamic `Mesh` through geometrically
  growing staging arrays (steady-state rendering allocates nothing), and draws it with
  `Graphics.DrawMesh` — the universal path that works on both Built-in and SRP.
  `SupportsGpuExpansion` is false, so the core never takes the GPU-expand path for this
  driver; the GPU-expand variant (structured buffer + instanced procedural draw) is a
  later additive option. `Render(Camera)` flushes the latest commands and draws; call it
  once per frame from the host's render pump, after `EmitRenderCommands`.
- `UnityParticleMaterialRegistry` — the seam between the engine-agnostic material,
  texture, and mesh handles in the renderer settings and real Unity assets. Slot-based;
  slot 0 is always a default double-sided, vertex-colored, alpha-blended unlit material
  chosen to match the active render pipeline (Built-in or URP). Also implements
  `IParticleMeshProvider`, resolving mesh handles for `ParticleRenderMode.Mesh`.
- `UnityParticleMeshSource` — wraps a Unity `Mesh` as an engine-agnostic
  `IParticleMeshSource`, caching its vertex/index data on construction (read once; the
  mesh is assumed static during rendering).

### Behaviour (authoring surface)

- `ParticleSystemBehaviour` — the in-framework `MonoBehaviour` pump and authoring
  surface. It owns a concrete `ParticleSystemInstance`, builds its `ParticleSystemSettings`
  from the serialized inspector fields, pumps `Tick` from `Update`, and emits render
  commands each frame through `RenderPipelineManager.beginCameraRendering` into the
  render driver, then draws. It exposes play/pause/stop/rewind, time scale, per-frame
  stepping, and a live stats summary. Add it to a GameObject to author and run a particle
  system in the scene or in edit mode.
- `MinMaxCurveField` / `MinMaxCurveFieldMode` — the inspector-facing serialized mirror of
  the engine `MinMaxCurve`: a mode (`Constant`/`TwoConstants`/`Curve`/`TwoCurves`) plus
  the values, converted to the engine DTO by `ParticleParameterConverter`.
- `MinMaxGradientField` / `MinMaxGradientFieldMode` — the same for `MinMaxGradient`
  (`SingleColor`/`TwoColors`/`Gradient`/`TwoGradients`/`RandomColors`).
- `ParticleParameterConverter` — converts the serialized field mirrors into the engine
  `MinMaxCurve`/`MinMaxGradient` DTOs (and engine `Gradient`/`FloatCurve` from the Unity
  `Gradient`/`AnimationCurve`), used by `ParticleSystemBehaviour.BuildSettings`.

### Editor tooling

- `ParticleSystemBehaviourEditor` — the custom inspector: the play/pause/stop/rewind
  transport, the time-scale and frame-step controls, the live stats bar, and the
  bounds/preview toggles, drawn over the serialized `ParticleSystemBehaviour` fields.
- `ParticleEditModePreview` — the edit-mode preview: it builds a preview
  `ParticleSystemInstance` from the behaviour's settings and draws it in the `SceneView`
  without entering Play mode, so authors can see the effect while editing.

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs and
**no** natives. The consuming project provides the framework packages at the project
level first, then installs this adapter, and the assembly's `precompiledReferences`
resolve against the project-provided DLLs through the generated `ReferencePath` bridge.
See `docs/migration/upm-distribution.md` §9.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.Particles.Interfaces` `0.1.0-alpha.1` (`net10.0`) — the render
  seam this adapter implements and consumes: `IParticleRenderCommandBuffer`,
  `IParticleMeshProvider`/`IParticleMeshSource`, `ParticleVertexSlice`,
  `ParticleBufferSlice`, `ParticleDrawCommand`, `ParticleVertex`, and the settings/enum
  surface.
- `HereticalSolutions.Particles` `0.1.0-alpha.1` (`net10.0`) — the simulation core. The
  render-driver assembly references only the Interfaces DLL (body-level census: the
  driver consumes no core types), but the behaviour and editor assemblies reference the
  concrete core as well — `ParticleSystemBehaviour` and `ParticleEditModePreview`
  construct `ParticleSystemInstance` directly — and drawing requires the core to emit the
  commands.

Runtime `precompiledReferences`: the render driver references
`HereticalSolutions.Particles.Interfaces.dll`; the behaviour and editor assemblies
reference `HereticalSolutions.Particles.Interfaces.dll` +
`HereticalSolutions.Particles.dll`. After the project-level restore, run the consuming
project's `eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries.

## Usage — the host pump

The recommended pump is the shipped `ParticleSystemBehaviour`: add it to a GameObject,
author the settings in the inspector, and it owns the instance, ticks it, and emits the
render commands each frame — no consumer code required. The driver also attaches directly
to the core's render-command emission, so a consumer can hand-roll the pump instead:
create the instance, tick it, emit render commands into the driver, and call `Render` once
per frame. Minimal example (consumer-authored glue):

```csharp
using HereticalSolutions.Particles;
using HereticalSolutions.Particles.Rendering.Unity;
using UnityEngine;

public sealed class ParticleSystemPump : MonoBehaviour
{
    private UnityParticleMaterialRegistry materials;
    private UnityParticleMeshRenderer renderer;
    private ParticleSystemInstance instance;

    private void Awake()
    {
        materials = new UnityParticleMaterialRegistry();
        renderer = new UnityParticleMeshRenderer(materials);

        var settings = new ParticleSystemSettings();
        // Configure settings.Main / .Emission / .Shape / .Renderer as needed.
        // settings.Renderer.Enabled defaults to true.

        instance = new ParticleSystemInstance(settings);
        instance.MeshProvider = materials; // enables ParticleRenderMode.Mesh
        instance.Play();
    }

    private void Update()
    {
        instance.SetEmitterTransform(new ParticleEmitterTransform(
            ToNumerics(transform.position),
            ToNumerics(transform.rotation),
            ToNumerics(transform.localScale)));
        instance.Tick(Time.deltaTime);
    }

    private void LateUpdate()
    {
        var camera = Camera.main;
        if (camera == null)
            return;

        var ctx = new ParticleRenderContext(
            ToNumerics(camera.transform.position),
            ToNumerics(camera.transform.forward),
            ToNumerics(camera.transform.up));

        instance.EmitRenderCommands(ctx, renderer);
        renderer.Render(camera);
    }

    private void OnDestroy()
    {
        instance?.Dispose();
        renderer?.Dispose();
    }

    private static System.Numerics.Vector3 ToNumerics(Vector3 v) =>
        new System.Numerics.Vector3(v.x, v.y, v.z);

    private static System.Numerics.Quaternion ToNumerics(Quaternion q) =>
        new System.Numerics.Quaternion(q.x, q.y, q.z, q.w);
}
```

Notes:

- `EmitRenderCommands` is a no-op while `settings.Renderer.Enabled` is false or no
  particles are alive; `Render` early-returns until a vertex stream and a draw command
  have both been received.
- For `ParticleRenderMode.Mesh`, register the source mesh with
  `materials.RegisterMesh(mesh)` and set `settings.Renderer.MeshHandle`; the registry
  resolves it through `IParticleMeshProvider`.
- Custom materials/textures: `materials.RegisterMaterial(...)` /
  `RegisterTexture(...)` return the handles to place in the renderer settings.

## Scope

This package ships the render driver, the `Particles.Unity` behaviour/inspector-mirror
family (minus its demo), and the `Particles.Unity.Editor` inspector/edit-mode preview.
Still deferred to later batches, per the owner decisions of 2026-12-19: the source demo
`Samples/ParticleDemoBehaviour.cs` (to land as a separate `.Sample` module) and the
`Particles.UI` Dear ImGui debug panel (this package stays ImGui-free; the debug UI is a
separate satellite). The dependency direction is companion → render driver. See
`migration.json` and the module dossier.

## Tests

No tests ship in this package yet. A Git- or registry-installed package's EditMode
tests compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. Unity-side
verification (editor compile, render smoke test — particles actually drawing, Git-URL
consumer install) is a pending owner action.

## License

MIT. See `LICENSE.md`.