# com.hereticalsolutions.videoplayer.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework VideoPlayer stack.

- Ported from `Assets/Scripts/Framework/VideoPlayerV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 namespace
  normalization `HereticalSolutions.VideoPlayer.V2.Unity` ->
  `HereticalSolutions.VideoPlayer.Unity` (generation suffix stripped; the landed
  engine-independent core is `HereticalSolutions.VideoPlayer`, not a V2 name).
- Runtime assembly: `Heretical.VideoPlayer.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/VideoPlayerV2.Unity/src/com.hereticalsolutions.videoplayer.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.videoplayer.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.VideoPlayer` `0.1.0-alpha.1` (the engine-independent player, factories,
  and LibVLC backend; brings the transitive `LibVLCSharp` package)
- `HereticalSolutions.VideoPlayer.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

and installs the UPM runtime adapter

- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the Unity debug logger
  factory (`LoggerFactoryUnity.BuildDefaultUnityLogger`) the video player factory bridges the
  core `VideoPlayerConfiguration.LogSink` to. This package declares it in its `dependencies`;
  UPM resolves version dependencies only from a UPM registry or an embedded package, so the
  consumer supplies it by Git URL or embeds it alongside this package.

The asmdef references the framework DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by the editor and
needs no reference. LibVLC native binaries are NOT carried by this package: the factory probes
`Application.dataPath`/`streamingAssetsPath` plugin folders
(`UnityVideoPlayerFactory.UnityLibraryPaths`); shipping libvlc natives is a separate backend
decision.

## Contents

- `Runtime/UnityVideoPlayerAdapter.cs`: the double-buffered `Texture2D` frame pump
  (at most one GPU upload per presented frame; stable per-instance `TextureId`; deferred
  texture teardown on the Unity main thread).
- `Runtime/VideoSourceAsset.cs`: inspector-friendly `ScriptableObject` media source
  (path/URL + loop/volume/playback-rate defaults).
- `Runtime/Factories/UnityVideoPlayerFactory.cs`: the single Unity construction point for
  players and adapters (plugin library paths + logger bridge + capability probe).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.