using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Base type of the six immutable link records. A link describes
	/// where an asset's payload comes from. Links are resolved by the runtime
	/// manager itself — there is exactly one resolution path, no second registry.
	/// </summary>
	public abstract class AssetLink
	{
		private protected AssetLink(AssetLinkKind kind)
		{
			Kind = kind;
		}

		/// <summary>The link kind.</summary>
		public AssetLinkKind Kind { get; }
	}

	/// <summary>
	/// Payload lives inside a mounted archive; resolution is a ranged read of
	/// <see cref="Path"/> from the archive that owns the manifest entry.
	/// </summary>
	public sealed class VFSLink : AssetLink
	{
		/// <summary>Creates the link.</summary>
		public VFSLink(string path)
			: base(AssetLinkKind.VFSLink)
		{
			Path = path;
		}

		/// <summary>VFS path of the payload inside the owning archive.</summary>
		public string Path { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return "VFSLink(" + Path + ")";
		}
	}

	/// <summary>
	/// Payload is an OS file read relative to the runtime's configured content
	/// root (loose files outside any archive — a dev/loose-content scenario).
	/// </summary>
	public sealed class OSLink : AssetLink
	{
		/// <summary>Creates the link.</summary>
		public OSLink(string relativePath)
			: base(AssetLinkKind.OSLink)
		{
			RelativePath = relativePath;
		}

		/// <summary>Path of the payload file relative to the content root.</summary>
		public string RelativePath { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return "OSLink(" + RelativePath + ")";
		}
	}

	/// <summary>
	/// Direct in-memory instance hand-off: the payload already exists and is
	/// handed to the runtime. Release-to-zero only unregisters the instance —
	/// it does not dispose it (ownership stays with the caller).
	/// </summary>
	public sealed class RTLink : AssetLink
	{
		/// <summary>Creates the link. <paramref name="instance"/> may be null
		/// when the link describes an entry whose instance will be bound later.</summary>
		public RTLink(object instance)
			: base(AssetLinkKind.RTLink)
		{
			Instance = instance;
		}

		/// <summary>The in-memory payload instance (may be null until bound).</summary>
		public object Instance { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return "RTLink(" + (Instance != null ? Instance.GetType().Name : "<unbound>") + ")";
		}
	}

	/// <summary>
	/// Alias to another asset resolved through the runtime's name index
	/// (chainlink-aware: the target name itself may be a chainlink).
	/// </summary>
	public sealed class Symlink : AssetLink
	{
		/// <summary>Creates the link.</summary>
		public Symlink(string targetName)
			: base(AssetLinkKind.Symlink)
		{
			TargetName = targetName;
		}

		/// <summary>Name of the asset this link aliases.</summary>
		public string TargetName { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return "Symlink(" + TargetName + ")";
		}
	}

	/// <summary>
	/// Alias to another asset resolved through the runtime's guid index.
	/// </summary>
	public sealed class Hardlink : AssetLink
	{
		/// <summary>Creates the link.</summary>
		public Hardlink(Guid targetGuid)
			: base(AssetLinkKind.Hardlink)
		{
			TargetGuid = targetGuid;
		}

		/// <summary>Guid of the asset this link aliases.</summary>
		public Guid TargetGuid { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return "Hardlink(" + TargetGuid.ToString("N") + ")";
		}
	}

	/// <summary>
	/// Priority-sorted variant list: resolution picks the first
	/// available variant; lower <see cref="ChainlinkVariant.Priority"/> values win.
	/// </summary>
	public sealed class Chainlink : AssetLink
	{
		/// <summary>Creates the link. The array is copied; caller mutations have no effect.</summary>
		public Chainlink(string name, ChainlinkVariant[] variants)
			: base(AssetLinkKind.Chainlink)
		{
			Name = name;
			Variants = variants != null
				? (ChainlinkVariant[])variants.Clone()
				: new ChainlinkVariant[0];
		}

		/// <summary>Logical name of the chainlink.</summary>
		public string Name { get; }

		/// <summary>Variants sorted ascending by priority (lower wins).</summary>
		public ChainlinkVariant[] Variants { get; }

		/// <inheritdoc/>
		public override string ToString()
		{
			return "Chainlink(" + Name + ", " + Variants.Length + " variants)";
		}
	}
}
