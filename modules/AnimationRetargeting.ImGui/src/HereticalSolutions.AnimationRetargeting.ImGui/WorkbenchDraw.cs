using System;

using ImGuiNET;

// The file's own namespace (…AnimationRetargeting.ImGui) shadows the
// ImGuiNET.ImGui class, so the static API is aliased under a distinct,
// non-colliding name (the VideoPlayer.ImGui precedent).
using ImGuiApi = global::ImGuiNET.ImGui;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// The workbench window content (architecture doc §9.2 (a)): the tab
	/// bar and one <c>DrawXxxTab</c> method per tab, rendering
	/// <see cref="WorkbenchState"/> and issuing intents on
	/// <see cref="IWorkbenchCommands"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// All ImGui calls live in this class and
	/// <see cref="MappingTableDraw"/>; both require a live ImGui frame
	/// (they are exercised in-editor by the SDL window host — ImGui's
	/// native entry points dereference the current context and cannot run
	/// headless, which is why every piece of logic worth testing lives in
	/// the plain classes: <see cref="WorkbenchTabState"/>,
	/// <see cref="WorkbenchState"/>, <see cref="PassListBookkeeping"/>,
	/// <see cref="CurvesTabBookkeeping"/>, <see cref="ConfidenceColors"/>,
	/// <see cref="ValidationSummary"/>).
	/// </para>
	/// <para>
	/// Tab bar contract: <c>BeginTabItem</c> returns <c>true</c> for the
	/// visible (active) tab; the draw loop selects it into
	/// <see cref="WorkbenchTabState"/> as a side effect, so the overlay
	/// and the window always agree on the active tab.
	/// </para>
	/// </remarks>
	public sealed class WorkbenchDraw
	{
		/// <summary>Stable window title for hosts that wrap the content.</summary>
		public const string WINDOW_TITLE = "Animation Retargeting";

		/// <summary>
		/// Renders the tab bar, the active tab, and the status line.
		/// </summary>
		/// <param name="state">The mirrored workbench state.</param>
		/// <param name="commands">The intent seam implemented by the editor host.</param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="state"/> or <paramref name="commands"/> is
		/// <c>null</c>.
		/// </exception>
		public void Draw(WorkbenchState state, IWorkbenchCommands commands)
		{
			Draw(state, commands, false);
		}

		/// <summary>
		/// <see cref="Draw(WorkbenchState, IWorkbenchCommands)"/> plus
		/// window chrome control: <paramref name="renderModeWindow"/> =
		/// wrap the content in its own ImGui window (the DEFAULT render
		/// mode); false = embedded in a host-provided container
		/// (FULLSCREEN).
		/// </summary>
		public void Draw(
			WorkbenchState state,
			IWorkbenchCommands commands,
			bool renderModeWindow)
		{
			if (state == null)
			{
				throw new ArgumentNullException(nameof(state));
			}

			if (commands == null)
			{
				throw new ArgumentNullException(nameof(commands));
			}

			if (renderModeWindow)
			{
				ImGuiApi.SetNextWindowSize(
					new System.Numerics.Vector2(900f, 600f),
					ImGuiCond.FirstUseEver);

				ImGuiApi.Begin(WINDOW_TITLE, ImGuiWindowFlags.NoCollapse);
			}

			DrawTabBar(state, commands);

			ImGuiApi.Separator();

			DrawStatusLine(state);

			if (renderModeWindow)
			{
				ImGuiApi.End();
			}
		}

		#region Tab bar

		private void DrawTabBar(WorkbenchState state, IWorkbenchCommands commands)
		{
			if (!ImGuiApi.BeginTabBar("WorkbenchTabs", ImGuiTabBarFlags.None))
			{
				return;
			}

			DrawTab(EWorkbenchTab.Skeletons, state, commands, DrawSkeletonsTab);
			DrawTab(EWorkbenchTab.Tracks, state, commands, DrawTracksTab);
			DrawTab(EWorkbenchTab.Mapping, state, commands, DrawMappingTab);
			DrawTab(EWorkbenchTab.Passes, state, commands, DrawPassesTab);
			DrawTab(EWorkbenchTab.Curves, state, commands, DrawCurvesTab);
			DrawTab(EWorkbenchTab.Bake, state, commands, DrawBakeTab);
			DrawTab(EWorkbenchTab.Validation, state, commands, DrawValidationTab);

			ImGuiApi.EndTabBar();
		}

		private void DrawTab(
			EWorkbenchTab tab,
			WorkbenchState state,
			IWorkbenchCommands commands,
			Action<WorkbenchState, IWorkbenchCommands> content)
		{
			if (ImGuiApi.BeginTabItem(WorkbenchTabState.TabNames[(int)tab]))
			{
				state.Tabs.Select(tab);

				content(state, commands);

				ImGuiApi.EndTabItem();
			}
		}

		#endregion

		#region Skeletons tab

		private void DrawSkeletonsTab(
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			if (ImGuiApi.Button("Add skeleton (from selection)"))
			{
				commands.AddSkeleton();
			}

			ImGuiApi.SameLine();

			bool showGhost = state.ShowGhostSource;

			if (ImGuiApi.Checkbox("Ghost source skeleton", ref showGhost))
			{
				state.ShowGhostSource = showGhost;
			}

			ImGuiApi.Separator();

			if (state.Skeletons.Count == 0)
			{
				ImGuiApi.TextDisabled(
					"No skeleton rigs registered. Select a rigged " +
					"GameObject and press 'Add skeleton'.");

				return;
			}

			for (int i = 0; i < state.Skeletons.Count; i++)
			{
				SkeletonEntryState entry = state.Skeletons[i];

				ImGuiApi.PushID(entry.InstanceId);

				bool enabled = entry.Enabled;

				if (ImGuiApi.Checkbox("##enabled", ref enabled))
				{
					commands.SetSkeletonEnabled(i, enabled);
				}

				ImGuiApi.SameLine();

				ImGuiApi.Text(entry.DisplayName);

				ImGuiApi.SameLine();

				bool isSource = state.SourceSkeletonIndex == i;

				if (ImGuiApi.RadioButton("Source", isSource) && !isSource)
				{
					commands.SetSourceSkeleton(i);
				}

				ImGuiApi.SameLine();

				bool isTarget = state.TargetSkeletonIndex == i;

				if (ImGuiApi.RadioButton("Target", isTarget) && !isTarget)
				{
					commands.SetTargetSkeleton(i);
				}

				ImGuiApi.SameLine();

				if (ImGuiApi.SmallButton("Rebuild"))
				{
					commands.RebuildSkeletonModel(i);
				}

				ImGuiApi.SameLine();

				if (ImGuiApi.SmallButton("Remove"))
				{
					commands.RemoveSkeleton(i);
				}

				ImGuiApi.PopID();
			}

			ImGuiApi.Separator();

			if (state.SelectedBoneId != null)
			{
				ImGuiApi.Text(
					$"Selected bone: {state.SelectedBoneId} " +
					$"({state.SelectedBoneIds.Count} in selection)");
			}
			else
			{
				ImGuiApi.TextDisabled("No bone selected.");
			}
		}

		#endregion

		#region Tracks tab

		private void DrawTracksTab(
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			if (ImGuiApi.Button("Add track (on source skeleton)"))
			{
				commands.AddTrack();
			}

			ImGuiApi.Separator();

			if (state.Tracks.Count == 0)
			{
				ImGuiApi.TextDisabled(
					"No source tracks. Designate a source skeleton and " +
					"press 'Add track'.");

				return;
			}

			for (int i = 0; i < state.Tracks.Count; i++)
			{
				TrackEntryState entry = state.Tracks[i];

				ImGuiApi.PushID(entry.InstanceId);

				bool isActive = state.ActiveTrackIndex == i;

				if (ImGuiApi.RadioButton("##active", isActive) && !isActive)
				{
					commands.SetActiveTrack(i);
				}

				ImGuiApi.SameLine();

				ImGuiApi.Text($"{entry.DisplayName}  [{entry.ClipName}]");

				ImGuiApi.SameLine();

				if (ImGuiApi.SmallButton("Pick clip"))
				{
					commands.PickTrackClip(i);
				}

				ImGuiApi.SameLine();

				if (ImGuiApi.SmallButton("Remove"))
				{
					commands.RemoveTrack(i);
				}

				ImGuiApi.SetNextItemWidth(200f);

				float time = entry.Time;

				if (ImGuiApi.SliderFloat("##time", ref time, 0f, entry.Duration))
				{
					commands.SetTrackTime(i, time);
				}

				ImGuiApi.SameLine();

				if (ImGuiApi.SmallButton(entry.Playing ? "Pause" : "Play"))
				{
					commands.PlayPause(i);
				}

				ImGuiApi.SameLine();

				ImGuiApi.TextDisabled($"{entry.Time:0.00}s / {entry.Duration:0.00}s");

				ImGuiApi.PopID();
			}

			ImGuiApi.Separator();

			bool preview = state.PreviewActive;

			if (preview)
			{
				if (ImGuiApi.Button("End preview (restores pose)"))
				{
					commands.EndPreview();
				}
			}
			else
			{
				if (ImGuiApi.Button("Begin preview"))
				{
					commands.BeginPreview();
				}
			}
		}

		#endregion

		#region Mapping tab

		private void DrawMappingTab(
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			ImGuiApi.Text($"Profile: {state.ActiveProfileName}");

			ImGuiApi.SameLine();

			bool canAutoMap =
				state.SourceSkeletonIndex >= 0
				&& state.TargetSkeletonIndex >= 0;

			if (!canAutoMap)
			{
				ImGuiApi.BeginDisabled();
			}

			if (ImGuiApi.Button("Auto-Map"))
			{
				commands.AutoMap();
			}

			if (!canAutoMap)
			{
				ImGuiApi.EndDisabled();

				ImGuiApi.SameLine();

				ImGuiApi.TextDisabled("(designate a source and a target skeleton first)");
			}

			ImGuiApi.Separator();

			MappingTableDraw.Draw(state, commands);

			ImGuiApi.Separator();

			MappingTableDraw.DrawValidationSummary(state);
		}

		#endregion

		#region Passes tab

		private void DrawPassesTab(
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			if (state.Passes.Count == 0)
			{
				ImGuiApi.TextDisabled("No passes configured.");

				return;
			}

			for (int i = 0; i < state.Passes.Count; i++)
			{
				PassEntryState entry = state.Passes[i];

				ImGuiApi.PushID(i);

				bool enabled = entry.Enabled;

				if (ImGuiApi.Checkbox("##enabled", ref enabled))
				{
					commands.TogglePass(i, enabled);
				}

				ImGuiApi.SameLine();

				ImGuiApi.Text($"{entry.Name} (order {entry.Order})");

				ImGuiApi.SameLine();

				if (ImGuiApi.SmallButton("Up"))
				{
					commands.MovePass(i, -1);
				}

				ImGuiApi.SameLine();

				if (ImGuiApi.SmallButton("Down"))
				{
					commands.MovePass(i, +1);
				}

				ImGuiApi.PopID();
			}

			ImGuiApi.Separator();

			ImGuiApi.TextDisabled(
				"Execution order is ascending order value; the built-in " +
				"passes carry fixed orders (reorder is display bookkeeping " +
				"for host-controlled passes).");
		}

		#endregion

		#region Curves tab

		private void DrawCurvesTab(
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			CurvesTabDraw.Draw(state, commands);
		}

		#endregion

		#region Bake tab

		private void DrawBakeTab(
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			string folder = state.BakeOutputFolder ?? string.Empty;

			ImGuiApi.SetNextItemWidth(400f);

			if (ImGuiApi.InputText("Output folder", ref folder, 512))
			{
				state.BakeOutputFolder = folder;
			}

			string clipName = state.BakeClipName ?? string.Empty;

			ImGuiApi.SetNextItemWidth(400f);

			if (ImGuiApi.InputText("Clip name", ref clipName, 256))
			{
				state.BakeClipName = clipName;
			}

			float frameRate = state.BakeFrameRate;

			ImGuiApi.SetNextItemWidth(120f);

			if (ImGuiApi.InputFloat("Frame rate", ref frameRate))
			{
				if (frameRate > 0f)
				{
					state.BakeFrameRate = frameRate;
				}
			}

			ImGuiApi.Separator();

			bool canBake =
				state.HasActiveProfile
				&& state.ActiveTrackIndex >= 0;

			if (!canBake)
			{
				ImGuiApi.BeginDisabled();
			}

			if (ImGuiApi.Button("Bake"))
			{
				commands.Bake(state.BakeOutputFolder);
			}

			if (!canBake)
			{
				ImGuiApi.EndDisabled();

				ImGuiApi.SameLine();

				ImGuiApi.TextDisabled("(needs an active track and a mapping profile)");
			}

			if (state.LastBakeAssetPath != null)
			{
				ImGuiApi.Separator();

				ImGuiApi.Text($"Last baked clip: {state.LastBakeAssetPath}");
			}
		}

		#endregion

		#region Validation tab

		private void DrawValidationTab(
			WorkbenchState state,
			IWorkbenchCommands commands)
		{
			if (ImGuiApi.Button("Run validation"))
			{
				commands.RunValidation();
			}

			ImGuiApi.Separator();

			MappingTableDraw.DrawValidationSummary(state);

			if (state.LastBakeAssetPath != null)
			{
				ImGuiApi.Separator();

				ImGuiApi.Text($"Last baked clip: {state.LastBakeAssetPath}");
			}

			ImGuiApi.TextDisabled(
				"Run metrics (RMS/angular deviation, skate, penetration) " +
				"arrive with the full validation pass.");
		}

		#endregion

		private void DrawStatusLine(WorkbenchState state)
		{
			ImGuiApi.TextWrapped(state.StatusMessage ?? string.Empty);
		}
	}
}
