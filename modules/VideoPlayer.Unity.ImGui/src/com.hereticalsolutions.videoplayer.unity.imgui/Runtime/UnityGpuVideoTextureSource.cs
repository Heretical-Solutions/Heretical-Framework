using System;

using UnityEngine;

namespace HereticalSolutions.VideoPlayer.Unity.ImGui
{
	/// <summary>
	/// Binds the <see cref="UnityVideoPlayerAdapter"/> to a DearImGui GPU
	/// renderer's texture registry.
	///
	/// The adapter's <see cref="IVideoTextureSource.TextureId"/> is a stable
	/// per-instance ID. The front texture OBJECT behind it changes on every
	/// double-buffer swap, so this source keeps the registry entry pointed at the
	/// current object — re-registering whenever the object changes (checked
	/// cheaply in <see cref="EnsureRegistered"/>, called each frame by the host
	/// before drawing).
	/// </summary>
	public sealed class UnityGpuVideoTextureSource
		: IVideoTextureSource
	{
		private readonly UnityVideoPlayerAdapter adapter;

		private readonly Action<IntPtr, Texture> registerTexture;

		private Texture lastRegistered;

		public UnityGpuVideoTextureSource(
			UnityVideoPlayerAdapter adapter,
			Action<IntPtr, Texture> registerTexture)
		{
			this.adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
			this.registerTexture = registerTexture ?? throw new ArgumentNullException(nameof(registerTexture));
		}

		/// <summary>
		/// Ensures the renderer's registry maps <see cref="TextureId"/> to the
		/// adapter's CURRENT front texture. Called once per frame by the host
		/// before the content draws. Cheap no-op when the object hasn't changed.
		/// </summary>
		public void EnsureRegistered()
		{
			Texture current = adapter.VideoTexture;

			if (current == null)
				return;

			if (ReferenceEquals(current, lastRegistered))
				return;

			registerTexture(TextureId, current);

			lastRegistered = current;
		}

		public IntPtr TextureId => adapter.TextureId;

		public int Width => adapter.Width;

		public int Height => adapter.Height;

		public long FrameNumber => adapter.FrameNumber;

		public bool IsValid => adapter.IsValid;
	}
}
