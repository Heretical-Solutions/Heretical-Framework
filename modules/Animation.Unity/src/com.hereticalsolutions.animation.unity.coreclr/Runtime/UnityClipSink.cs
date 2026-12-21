using System;
using System.Collections.Generic;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.Math.Unity;

using UnityEngine;

using UnityVector3 = UnityEngine.Vector3;
using UnityQuaternion = UnityEngine.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NQuaternion = System.Numerics.Quaternion;

namespace HereticalSolutions.Animation.Unity
{
	/// <summary>
	/// <see cref="IClipOutputSink"/> that writes sampled local TRS values
	/// onto a <see cref="Transform"/> hierarchy. Target ids are paths
	/// relative to the root ("" or <c>null</c> addresses the root
	/// itself); lookups are cached. Unknown targets are not tracked: the
	/// setters become no-ops and the <c>TryGet*</c> getters report
	/// <c>false</c>, which makes weighted sampling fall back to full
	/// values.
	/// </summary>
	/// <remarks>
	/// The cached lookups do not follow hierarchy changes or destroyed
	/// transforms — call <see cref="DropTarget"/> or
	/// <see cref="ClearCache"/> after structural changes.
	///
	/// Custom-property writes (<c>SetCustomFloat</c> /
	/// <c>SetCustomVec3</c>) are not supported: there is no generic
	/// writable property surface on <see cref="Transform"/>. The
	/// corresponding getters report <c>false</c>.
	///
	/// Used by editor previews and by the retargeting pose applier.
	/// </remarks>
	public sealed class UnityClipSink : IClipOutputSink
	{
		private readonly Transform _root;

		private readonly Dictionary<string, Transform> _transformsByTargetId
			= new Dictionary<string, Transform>();

		/// <summary>
		/// Creates a sink rooted at <paramref name="root"/>.
		/// </summary>
		public UnityClipSink(Transform root)
		{
			if (root == null)
			{
				throw new ArgumentNullException(nameof(root));
			}

			_root = root;
		}

		/// <summary>The root transform target ids are resolved against.</summary>
		public Transform Root
		{
			get => _root;
		}

		#region IClipOutputSink — setters

		/// <inheritdoc/>
		public void SetLocalPosition(string targetId, in NVector3 value)
		{
			if (TryResolve(targetId, out Transform target))
			{
				target.localPosition = value.ToUnity();
			}
		}

		/// <inheritdoc/>
		public void SetLocalRotation(string targetId, in NQuaternion value)
		{
			if (TryResolve(targetId, out Transform target))
			{
				target.localRotation = value.ToUnity();
			}
		}

		/// <inheritdoc/>
		public void SetLocalScale(string targetId, in NVector3 value)
		{
			if (TryResolve(targetId, out Transform target))
			{
				target.localScale = value.ToUnity();
			}
		}

		/// <summary>
		/// Not supported by the transform sink — no-op. The binding is
		/// not tracked, so weighted sampling of custom channels falls back
		/// to full (unweighted) values.
		/// </summary>
		public void SetCustomFloat(string targetId, string property, float value)
		{
		}

		/// <summary>
		/// Not supported by the transform sink — no-op. See
		/// <see cref="SetCustomFloat"/>.
		/// </summary>
		public void SetCustomVec3(string targetId, string property, in NVector3 value)
		{
		}

		#endregion

		#region IClipOutputSink — getters

		/// <inheritdoc/>
		public bool TryGetLocalPosition(string targetId, out NVector3 value)
		{
			if (TryResolve(targetId, out Transform target))
			{
				value = target.localPosition.ToNumerics();

				return true;
			}

			value = NVector3.Zero;

			return false;
		}

		/// <inheritdoc/>
		public bool TryGetLocalRotation(string targetId, out NQuaternion value)
		{
			if (TryResolve(targetId, out Transform target))
			{
				value = target.localRotation.ToNumerics();

				return true;
			}

			value = NQuaternion.Identity;

			return false;
		}

		/// <inheritdoc/>
		public bool TryGetLocalScale(string targetId, out NVector3 value)
		{
			if (TryResolve(targetId, out Transform target))
			{
				value = target.localScale.ToNumerics();

				return true;
			}

			value = NVector3.Zero;

			return false;
		}

		/// <summary>
		/// Not supported by the transform sink — always reports
		/// <c>false</c>.
		/// </summary>
		public bool TryGetCustomFloat(string targetId, string property, out float value)
		{
			value = 0f;

			return false;
		}

		/// <summary>
		/// Not supported by the transform sink — always reports
		/// <c>false</c>.
		/// </summary>
		public bool TryGetCustomVec3(string targetId, string property, out NVector3 value)
		{
			value = NVector3.Zero;

			return false;
		}

		#endregion

		#region Cache management

		/// <summary>
		/// Drops the cached lookup for <paramref name="targetId"/> (e.g.
		/// after the hierarchy changed under the root).
		/// </summary>
		public void DropTarget(string targetId)
		{
			_transformsByTargetId.Remove(targetId ?? string.Empty);
		}

		/// <summary>Drops all cached lookups.</summary>
		public void ClearCache()
		{
			_transformsByTargetId.Clear();
		}

		#endregion

		private bool TryResolve(string targetId, out Transform target)
		{
			targetId = targetId ?? string.Empty;

			if (_transformsByTargetId.TryGetValue(targetId, out target))
			{
				// A cached transform may have been destroyed (fake-null)
				// since the lookup — treat it as unknown.
				if (target == null)
				{
					_transformsByTargetId.Remove(targetId);

					return false;
				}

				return true;
			}

			target = targetId.Length == 0
				? _root
				: _root.Find(targetId);

			if (target == null)
			{
				return false; // Unknown targets are not cached as misses.
			}

			_transformsByTargetId[targetId] = target;

			return true;
		}
	}
}
