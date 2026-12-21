using System;
using System.Collections.Generic;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// The preview session's non-destructive guarantee (architecture doc
	/// §9.3, caveat K7): on begin it snapshots every involved hierarchy via
	/// <see cref="PoseApplier.CaptureSnapshot"/>; on end — whether via
	/// <see cref="End"/>, window close, play mode entry, or domain reload —
	/// it restores them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The static hooks are registered once per domain via
	/// <see cref="InitializeOnLoadAttribute"/>:
	/// <see cref="AssemblyReloadEvents.beforeAssemblyReload"/> restores
	/// BEFORE the domain dies (statics do not survive the reload, so the
	/// restore must happen here), and
	/// <see cref="EditorApplication.playModeStateChanged"/> restores before
	/// edit mode exits (a preview pose must not leak into play mode).
	/// </para>
	/// <para>
	/// Restores are wrapped per hierarchy so one failing restore (e.g. a
	/// destroyed rig) never blocks the others; destroyed transforms are
	/// skipped by <see cref="PoseApplier.RestoreSnapshot"/>.
	/// </para>
	/// </remarks>
	[InitializeOnLoad]
	public sealed class PreviewSession
	{
		static PreviewSession()
		{
			AssemblyReloadEvents.beforeAssemblyReload +=
				RestoreActiveForDomainShutdown;

			EditorApplication.playModeStateChanged += OnPlayModeChanged;
		}

		private readonly List<SnapshotEntry> _snapshots =
			new List<SnapshotEntry>();

		/// <summary>The currently active session; <c>null</c> when none.</summary>
		public static PreviewSession Active { get; private set; }

		/// <summary><c>true</c> between <see cref="Begin"/> and <see cref="End"/>.</summary>
		public bool IsActive { get; private set; }

		/// <summary>
		/// Snapshots the given components' hierarchies and marks the
		/// session active. Calling <see cref="Begin"/> on an active session
		/// ends it first (restores), then re-snapshots. <c>null</c>
		/// components are skipped.
		/// </summary>
		public void Begin(params RetargetSkeletonComponent[] components)
		{
			if (IsActive)
			{
				End();
			}

			_snapshots.Clear();

			if (components != null)
			{
				foreach (RetargetSkeletonComponent component in components)
				{
					if (component == null)
					{
						continue;
					}

					_snapshots.Add(
						new SnapshotEntry(
							component,
							PoseApplier.CaptureSnapshot(component)));
				}
			}

			IsActive = true;

			Active = this;
		}

		/// <summary>
		/// Restores every snapshotted hierarchy and marks the session
		/// inactive. Idempotent; per-hierarchy failures are logged and do
		/// not block the remaining restores.
		/// </summary>
		public void End()
		{
			if (!IsActive)
			{
				return;
			}

			IsActive = false;

			try
			{
				foreach (SnapshotEntry entry in _snapshots)
				{
					try
					{
						if (entry.Component != null)
						{
							PoseApplier.RestoreSnapshot(
								entry.Component,
								entry.Snapshot);
						}
					}
					catch (Exception ex)
					{
						Debug.LogException(ex);
					}
				}
			}
			finally
			{
				_snapshots.Clear();

				if (Active == this)
				{
					Active = null;
				}
			}
		}

		/// <summary>
		/// The domain-event restore path: restores and clears the active
		/// session. Registered on
		/// <see cref="AssemblyReloadEvents.beforeAssemblyReload"/> and the
		/// exiting-edit-mode play mode transition; public so tests can
		/// simulate the assembly-reload safety path directly.
		/// </summary>
		public static void RestoreActiveForDomainShutdown()
		{
			Active?.End();
		}

		private static void OnPlayModeChanged(PlayModeStateChange change)
		{
			if (change == PlayModeStateChange.ExitingEditMode)
			{
				RestoreActiveForDomainShutdown();
			}
		}

		private struct SnapshotEntry
		{
			public readonly RetargetSkeletonComponent Component;

			public readonly PoseApplier.PoseSnapshot Snapshot;

			public SnapshotEntry(
				RetargetSkeletonComponent component,
				PoseApplier.PoseSnapshot snapshot)
			{
				Component = component;
				Snapshot = snapshot;
			}
		}
	}
}
