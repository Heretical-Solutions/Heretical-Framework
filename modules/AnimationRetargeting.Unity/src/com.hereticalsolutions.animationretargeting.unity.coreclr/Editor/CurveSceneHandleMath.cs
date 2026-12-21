using System;
using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// The pure math of the scene curve handles (architecture doc §9.3
	/// curve handles): GUI-space rect-select hit testing, world-drag →
	/// key-delta conversion, and radius-handle → swing-scale mapping.
	/// No Handles/Event access — everything takes plain values so the
	/// functions are unit-testable headless (EditMode).
	/// </summary>
	public static class CurveSceneHandleMath
	{
		/// <summary>
		/// Normalizes the drag rect spanned by two GUI-space corners
		/// (either may be the anchor; GUI space is y-down).
		/// </summary>
		public static Rect NormalizedRect(Vector2 a, Vector2 b)
		{
			return Rect.MinMaxRect(
				Mathf.Min(a.x, b.x),
				Mathf.Min(a.y, b.y),
				Mathf.Max(a.x, b.x),
				Mathf.Max(a.y, b.y));
		}

		/// <summary>
		/// Inclusive rect containment (a point exactly on an edge is
		/// inside).
		/// </summary>
		public static bool RectContains(in Rect rect, in Vector2 point)
		{
			return point.x >= rect.xMin
				&& point.x <= rect.xMax
				&& point.y >= rect.yMin
				&& point.y <= rect.yMax;
		}

		/// <summary>
		/// Returns the ascending indices of <paramref name="guiPoints"/>
		/// inside <paramref name="rect"/> (already normalized — see
		/// <see cref="NormalizedRect"/>).
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="guiPoints"/> is <c>null</c>.
		/// </exception>
		public static List<int> RectSelectIndices(
			in Rect rect,
			IReadOnlyList<Vector2> guiPoints)
		{
			if (guiPoints == null)
			{
				throw new ArgumentNullException(nameof(guiPoints));
			}

			var result = new List<int>();

			for (int i = 0; i < guiPoints.Count; i++)
			{
				if (RectContains(rect, guiPoints[i]))
				{
					result.Add(i);
				}
			}

			return result;
		}

		/// <summary>
		/// The world-space drag delta: where the handle is minus where the
		/// dragged key was when the drag started.
		/// </summary>
		public static Vector3 DragDelta(
			in Vector3 dragStartWorld,
			in Vector3 currentHandleWorld)
		{
			return currentHandleWorld - dragStartWorld;
		}

		/// <summary>
		/// Maps a radius-handle drag to a swing-amplitude scale:
		/// <paramref name="currentRadius"/> /
		/// <paramref name="startRadius"/>, clamped to a small positive
		/// minimum (a zero/negative start radius — degenerate handle —
		/// yields 1, "unchanged").
		/// </summary>
		public static float SwingScaleFromRadii(
			float startRadius,
			float currentRadius)
		{
			if (startRadius <= 1e-6f)
			{
				return 1f;
			}

			float scale = currentRadius / startRadius;

			return Mathf.Max(scale, 1e-3f);
		}
	}
}
