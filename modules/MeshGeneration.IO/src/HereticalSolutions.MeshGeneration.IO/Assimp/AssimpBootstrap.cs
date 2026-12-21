using System;

using Silk.NET.Assimp;

namespace HereticalSolutions.MeshGeneration.IO
{
	/// <summary>
	/// Probes and caches whether the assimp native binary resolved. Unity's
	/// Mono resolves the `Ultz.Native.Assimp` runtime pack via NuGetForUnity;
	/// net8.0 hosts resolve it automatically.
	/// </summary>
	public static class AssimpBootstrap
	{
		private static bool? _nativeAvailable;

		public static bool IsNativeAvailable
		{
			get
			{
				if (!_nativeAvailable.HasValue)
				{
					_nativeAvailable = Probe();
				}

				return _nativeAvailable.Value;
			}
		}

		private static bool Probe()
		{
			try
			{
				var api = Assimp.GetApi();

				return api != null;
			}
			catch
			{
				return false;
			}
		}

		/// <summary>assimp format id for a mesh format.</summary>
		public static string GetFormatId(EMeshFormat format)
		{
			return format switch
			{
				EMeshFormat.Obj => "obj",
				EMeshFormat.StlBinary => "stlb",
				EMeshFormat.StlAscii => "stl",
				EMeshFormat.Ply => "ply",
				EMeshFormat.Glb2 => "glb2",
				EMeshFormat.Fbx => "fbx",
				EMeshFormat.Collada => "collada",
				_ => throw new NotSupportedException($"Unknown format {format}")
			};
		}
	}
}
