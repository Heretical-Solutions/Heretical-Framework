using System;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// In-memory import source (the byte-oriented import contract). The
	/// pipeline reads the source bytes ONCE (via the archive/OS link layer) and
	/// hands the importer an in-memory stream — sources can live in an OS folder,
	/// a VFS archive, or a network fetch without importer changes, and import
	/// tests are pure in-memory fixtures. Importers never touch the filesystem.
	/// </summary>
	public sealed class ImportSource
	{
		/// <summary>Creates the source.</summary>
		/// <param name="virtualPath">
		/// Identity/logging path; its extension drives registry dispatch.
		/// </param>
		/// <param name="stream">Memory stream over the source bytes.</param>
		/// <param name="guid">Tracker-assigned source guid.</param>
		public ImportSource(string virtualPath, System.IO.Stream stream, Guid guid)
		{
			VirtualPath = virtualPath ?? string.Empty;
			Stream = stream ?? throw new ArgumentNullException(nameof(stream));
			Guid = guid;
		}

		/// <summary>Identity/logging path (the ".fbx" extension drives dispatch).</summary>
		public string VirtualPath { get; }

		/// <summary>Memory stream over the source bytes (read once by the pipeline).</summary>
		public System.IO.Stream Stream { get; }

		/// <summary>Tracker-assigned source guid.</summary>
		public Guid Guid { get; }

		/// <summary>
		/// The extension of <see cref="VirtualPath"/>, lowercase, with the leading
		/// dot; empty when the path has no extension.
		/// </summary>
		public string Extension
		{
			get
			{
				int dot = VirtualPath.LastIndexOf('.');

				if (dot < 0 || dot < VirtualPath.LastIndexOf('/'))
					return string.Empty;

				return VirtualPath.Substring(dot).ToLowerInvariant();
			}
		}
	}
}
