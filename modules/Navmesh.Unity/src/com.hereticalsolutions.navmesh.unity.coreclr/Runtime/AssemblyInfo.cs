using System.Runtime.CompilerServices;

// The UPM runtime assembly exposes its internal persistence seams (e.g. NavmeshAsset.Populate)
// to the package's editor assembly only. The source-project test assemblies are not part of
// this package; the engine-independent tests landed with the Navmesh core module.
[assembly: InternalsVisibleTo("Heretical.Navmesh.Unity.Editor.CoreCLR")]
