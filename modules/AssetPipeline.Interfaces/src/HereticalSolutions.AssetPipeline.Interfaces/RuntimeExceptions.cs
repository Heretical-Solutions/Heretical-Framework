using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Thrown when an <see cref="IAssetRuntime"/> operation cannot be completed.
	/// </summary>
	public class AssetRuntimeException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public AssetRuntimeException(string message)
			: base(message)
		{
		}

		/// <summary>Creates the exception with an inner exception.</summary>
		public AssetRuntimeException(string message, Exception inner)
			: base(message, inner)
		{
		}
	}

	/// <summary>
	/// Thrown when a mount is rejected: the manifest fails validation (duplicate
	/// guids against the mounted set, dangling dependency/chainlink targets,
	/// dependency cycles). Bake-time validation is re-asserted at mount so a
	/// hand-constructed or corrupted archive cannot poison the runtime indices.
	/// </summary>
	public sealed class AssetMountException : AssetRuntimeException
	{
		/// <summary>Creates the exception.</summary>
		public AssetMountException(string archiveName, string[] errors)
			: base("Mount of archive '" + archiveName + "' rejected: "
				+ string.Join("; ", errors))
		{
			ArchiveName = archiveName;
			Errors = errors;
		}

		/// <summary>Name of the archive whose mount was rejected.</summary>
		public string ArchiveName { get; }

		/// <summary>Individual validation errors.</summary>
		public string[] Errors { get; }
	}

	/// <summary>
	/// Thrown when an asset cannot be loaded: the link target is missing, the
	/// owning archive has no readable payload for the entry, or deserialization
	/// failed. Any leases already taken during the same acquire (dependencies)
	/// are rolled back before this exception escapes.
	/// </summary>
	public sealed class AssetLoadException : AssetRuntimeException
	{
		/// <summary>Creates the exception.</summary>
		public AssetLoadException(Guid guid, string assetName, string reason)
			: base("Failed to load asset '" + (assetName ?? string.Empty) + "' ("
				+ guid.ToString("N") + "): " + reason)
		{
			Guid = guid;
			AssetName = assetName;
			Reason = reason;
		}

		/// <summary>Creates the exception with an inner exception.</summary>
		public AssetLoadException(Guid guid, string assetName, string reason, Exception inner)
			: base("Failed to load asset '" + (assetName ?? string.Empty) + "' ("
				+ guid.ToString("N") + "): " + reason, inner)
		{
			Guid = guid;
			AssetName = assetName;
			Reason = reason;
		}

		/// <summary>Guid of the asset that failed to load.</summary>
		public Guid Guid { get; }

		/// <summary>Name of the asset that failed to load.</summary>
		public string AssetName { get; }

		/// <summary>Human-readable failure reason.</summary>
		public string Reason { get; }
	}

	/// <summary>
	/// Thrown when a payload cannot be cast to the type requested by a typed
	/// acquire.
	/// </summary>
	public sealed class AssetTypeMismatchException : AssetRuntimeException
	{
		/// <summary>Creates the exception.</summary>
		public AssetTypeMismatchException(Guid guid, string assetName, Type requestedType, Type actualType)
			: base("Asset '" + (assetName ?? string.Empty) + "' (" + guid.ToString("N")
				+ ") payload of type '" + (actualType != null ? actualType.FullName : "<null>")
				+ "' is not assignable to the requested type '"
				+ (requestedType != null ? requestedType.FullName : "<null>") + "'.")
		{
			Guid = guid;
			AssetName = assetName;
			RequestedType = requestedType;
			ActualType = actualType;
		}

		/// <summary>Guid of the asset.</summary>
		public Guid Guid { get; }

		/// <summary>Name of the asset.</summary>
		public string AssetName { get; }

		/// <summary>The type the caller requested.</summary>
		public Type RequestedType { get; }

		/// <summary>The actual payload type (null for a null payload).</summary>
		public Type ActualType { get; }
	}
}
