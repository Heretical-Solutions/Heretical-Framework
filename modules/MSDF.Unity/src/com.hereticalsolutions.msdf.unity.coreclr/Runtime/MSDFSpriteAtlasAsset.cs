using System;
using System.Collections.Generic;
using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// Sprite atlas for inline icons. Entries map a name to a UV rect plus em-units
	/// geometry (advance/height/baseline offset in units of the base font size).
	/// Built at editor time from a folder of PNGs or a sprite array; sRGB on (sprites
	/// are color data), unlike MSDF atlases.
	/// </summary>
	[CreateAssetMenu(fileName = "MSDFV2SpriteAtlas", menuName = "MSDF V2/Sprite Atlas")]
	public class MSDFSpriteAtlasAsset : ScriptableObject, ISpriteAtlas
	{
		[Serializable]
		public struct Entry
		{
			public string Name;
			public Rect UvRect;
			public float AdvanceEm;
			public float HeightEm;
			public float BaselineOffsetEm;

			/// <summary>Optional PUA codepoint (U+E000–F8FF); 0 = name-only access.</summary>
			public int Codepoint;
		}

		[SerializeField] private Texture2D _texture;
		[SerializeField] private Entry[] _entries = Array.Empty<Entry>();

		private Dictionary<string, Entry> _lookup;

		private Dictionary<int, Entry> _codepointLookup;

		public Texture2D Texture => _texture;

		public int Count => _entries.Length;

		public bool TryGetSprite(string name, out SpriteEntry entry)
		{
			EnsureLookup();
			if (_lookup != null && _lookup.TryGetValue(name, out var e))
			{
				entry = new SpriteEntry(
					e.Name,
					new GlyphRect(e.UvRect.x, e.UvRect.y, e.UvRect.xMax, e.UvRect.yMax),
					e.AdvanceEm, e.HeightEm, e.BaselineOffsetEm);
				return true;
			}
			entry = default;
			return false;
		}

		private void EnsureLookup()
		{
			if (_lookup != null)
				return;
			_lookup = new Dictionary<string, Entry>();
			_codepointLookup = new Dictionary<int, Entry>();
			foreach (var e in _entries)
			{
				_lookup[e.Name] = e;
				if (e.Codepoint >= 0xE000 && e.Codepoint <= 0xF8FF)
					_codepointLookup[e.Codepoint] = e;
			}
		}

		public bool TryGetSpriteByCodepoint(int codepoint, out SpriteEntry entry)
		{
			EnsureLookup();
			if (_codepointLookup != null && _codepointLookup.TryGetValue(codepoint, out var e))
			{
				entry = new SpriteEntry(
					e.Name,
					new GlyphRect(e.UvRect.x, e.UvRect.y, e.UvRect.xMax, e.UvRect.yMax),
					e.AdvanceEm, e.HeightEm, e.BaselineOffsetEm);
				return true;
			}
			entry = default;
			return false;
		}

		/// <summary>Editor entry point: replaces the atlas content.</summary>
		public void SetData(Texture2D texture, Entry[] entries)
		{
			_texture = texture;
			_entries = entries ?? Array.Empty<Entry>();
			_lookup = null;
			_codepointLookup = null;
		}

		public Entry[] GetEntries() => _entries;
	}
}
