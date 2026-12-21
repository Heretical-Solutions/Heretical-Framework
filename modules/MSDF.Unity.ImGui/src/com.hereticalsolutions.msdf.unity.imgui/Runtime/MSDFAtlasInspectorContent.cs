using ImGuiNET;
using System.Numerics;

namespace HereticalSolutions.MSDF.Unity.ImGui
{
	/// <summary>
	/// DearImGui atlas inspector. Engine-free content (POCO) driven entirely by
	/// <see cref="IReadOnlyMSDFFont"/> — works against any font data, Unity types stay
	/// out of this class. Hosts: editor window and runtime overlay.
	/// </summary>
	public sealed class MSDFAtlasInspectorContent : HereticalSolutions.DearImGui.Unity.IImGuiDrawable
	{
		private IReadOnlyMSDFFont _font;

		private string _filterText = "";

		private int _filterRangeStart = 0x20;

		private int _filterRangeEnd = 0x7E;

		private string _livePreviewText = "The quick brown fox jumps over the lazy dog";

		private bool _showMetricsOverlay = true;

		private int _selectedCodepoint = -1;

		public MSDFAtlasInspectorContent(IReadOnlyMSDFFont font)
		{
			_font = font;
		}

		public bool IsConnected => _font != null;

		public void Connect(IReadOnlyMSDFFont newFont)
		{
			_font = newFont;
		}

		public void Draw()
		{
			if (!global::ImGuiNET.ImGui.Begin("MSDF Atlas Inspector"))
			{
				global::ImGuiNET.ImGui.End();
				return;
			}

			if (!IsConnected)
			{
				global::ImGuiNET.ImGui.Text("No font connected.");
				global::ImGuiNET.ImGui.End();
				return;
			}

			DrawAtlasInfo();
			global::ImGuiNET.ImGui.Separator();
			DrawFilters();
			global::ImGuiNET.ImGui.Separator();
			DrawGlyphGrid();
			global::ImGuiNET.ImGui.Separator();
			DrawLivePreview();

			global::ImGuiNET.ImGui.End();
		}

		private void DrawAtlasInfo()
		{
			if (!global::ImGuiNET.ImGui.CollapsingHeader("Atlas Info", ImGuiTreeNodeFlags.DefaultOpen))
				return;

			global::ImGuiNET.ImGui.Text($"Font: {_font.FontName}");
			global::ImGuiNET.ImGui.Text($"Glyphs: {_font.GlyphCount}   Kerning pairs: {_font.KerningPairCount}");
			global::ImGuiNET.ImGui.Text($"Design size: {_font.DesignSize}   Px range: {_font.PxRange}");
			global::ImGuiNET.ImGui.Text($"Line height: {_font.LineHeight:F2}   Asc {_font.Ascender:F2} / Desc {_font.Descender:F2}");
		}

		private void DrawFilters()
		{
			if (!global::ImGuiNET.ImGui.CollapsingHeader("Glyph Grid"))
				return;

			global::ImGuiNET.ImGui.InputText("Filter", ref _filterText, 64);
			global::ImGuiNET.ImGui.InputInt("From (hex)", ref _filterRangeStart, 16, 16, ImGuiInputTextFlags.CharsHexadecimal);
			global::ImGuiNET.ImGui.SameLine();
			global::ImGuiNET.ImGui.InputInt("To (hex)", ref _filterRangeEnd, 16, 16, ImGuiInputTextFlags.CharsHexadecimal);
			global::ImGuiNET.ImGui.Checkbox("Metrics overlay", ref _showMetricsOverlay);
		}

		private void DrawGlyphGrid()
		{
			global::ImGuiNET.ImGui.BeginChild("GlyphGrid", new Vector2(0, 220), global::ImGuiNET.ImGuiChildFlags.Borders);

			int shown = 0;
			foreach (var entry in _font.ToGlyphArray())
			{
				if (!MatchesFilter(entry))
					continue;

				string label = CodepointLabel(entry.Codepoint);
				bool selected = _selectedCodepoint == entry.Codepoint;
				if (global::ImGuiNET.ImGui.Selectable($"{label}  U+{entry.Codepoint:X4}", selected))
					_selectedCodepoint = entry.Codepoint;

				if (selected)
				{
					global::ImGuiNET.ImGui.SameLine();
					global::ImGuiNET.ImGui.TextDisabled($"adv={entry.Advance:F2} plane=[{entry.PlaneBounds.Left:F2},{entry.PlaneBounds.Bottom:F2} → {entry.PlaneBounds.Right:F2},{entry.PlaneBounds.Top:F2}] uv=[{entry.AtlasUV.Left:F3},{entry.AtlasUV.Bottom:F3} → {entry.AtlasUV.Right:F3},{entry.AtlasUV.Top:F3}]");
				}
				shown++;
			}

			global::ImGuiNET.ImGui.EndChild();
			global::ImGuiNET.ImGui.Text($"{shown} glyphs shown");
		}

		private bool MatchesFilter(GlyphEntry entry)
		{
			if (entry.Codepoint < _filterRangeStart || entry.Codepoint > _filterRangeEnd)
				return false;

			if (string.IsNullOrEmpty(_filterText))
				return true;

			string label = CodepointLabel(entry.Codepoint);
			return label.Contains(_filterText, System.StringComparison.OrdinalIgnoreCase);
		}

		private void DrawLivePreview()
		{
			if (!global::ImGuiNET.ImGui.CollapsingHeader("Live Preview", ImGuiTreeNodeFlags.DefaultOpen))
				return;

			global::ImGuiNET.ImGui.InputTextMultiline("Preview text", ref _livePreviewText, 256, new Vector2(-1, 60));

			// Run the real layouter and report the result metrics.
			var layouter = new TextLayouter();
			var sink = new CountingSink();
			var settings = TextLayoutSettings.Default;
			var result = layouter.Layout(_livePreviewText, _font, _font.DesignSize, in settings, sink);

			global::ImGuiNET.ImGui.Text($"Glyphs: {result.GlyphCount}   Lines: {result.LineCount}");
			global::ImGuiNET.ImGui.Text($"Block: {result.TotalWidth:F1} × {result.TotalHeight:F1}");
			if (result.Truncated)
				global::ImGuiNET.ImGui.TextColored(new Vector4(1, 0.6f, 0, 1), "TRUNCATED");

			if (_showMetricsOverlay)
			{
				global::ImGuiNET.ImGui.TextDisabled($"ascender band: {_font.Ascender:F2}, descender: {_font.Descender:F2}, line: {_font.LineHeight:F2}");
			}
		}

		private static string CodepointLabel(int cp)
		{
			if (cp == ' ') return "SPACE";
			if (cp == '\t') return "TAB";
			if (cp < 0x20 || cp == 0x7F) return "CTRL";
			if (cp > 0xFFFF) return "ASTRAL";
			return ((char)cp).ToString();
		}

		private sealed class CountingSink : ITextGlyphSink
		{
			public int Count;
			public void Prepare(int hint) { Count = 0; }
			public void Write(in PositionedGlyph g) { Count++; }
		}
	}
}
