using System;
using System.Reflection;
using System.Runtime.InteropServices;
using NUnit.Framework;

using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Tests
{
	/// <summary>
	/// Managed-surface tests for the native interop declarations: the blittable
	/// mirror layouts, the generated POD struct sizes, the enum contracts, and
	/// the presence/naming of the P/Invoke entry points. Reflection over
	/// declarations never resolves the native library, so the suite is hermetic;
	/// actual native calls are left to consumer/runtime verification.
	/// </summary>
	[TestFixture]
	public class OzzNativeSurfaceTests
	{
		[Test]
		public void BlendLayerN_MatchesBlittableMirrorLayout()
		{
			// float weight + IntPtr transform (x64): weight @0, transform @8, size 16.
			Assert.AreEqual(16, Marshal.SizeOf<OzzNative.BlendLayerN>());
			Assert.AreEqual(IntPtr.Zero, Marshal.OffsetOf<OzzNative.BlendLayerN>(nameof(OzzNative.BlendLayerN.weight)));
			Assert.AreEqual(new IntPtr(8), Marshal.OffsetOf<OzzNative.BlendLayerN>(nameof(OzzNative.BlendLayerN.transform)));
		}

		[Test]
		public void Float4x4N_DeclaresByValArrayOf16()
		{
			Assert.AreEqual(64, Marshal.SizeOf<OzzNative.Float4x4N>());
		}

		[Test]
		public void GeneratedPodStructs_MatchCLayoutSizes()
		{
			Assert.AreEqual(12, Marshal.SizeOf<OzzC.ozzc_Float3>());
			Assert.AreEqual(16, Marshal.SizeOf<OzzC.ozzc_Quaternion>());
			Assert.AreEqual(40, Marshal.SizeOf<OzzC.ozzc_Transform>());
			// ozzc_Float4x4 carries a managed float[] reference field (the reason
			// OzzNative re-declares the matrix helpers with IntPtr signatures);
			// it is not marshalable as an unmanaged structure.
			var cols = typeof(OzzC.ozzc_Float4x4).GetField("cols");
			Assert.IsNotNull(cols);
			Assert.AreEqual(typeof(float[]), cols.FieldType);
		}

		[Test]
		public void OzzNative_EntryPoints_AreDeclaredAgainstOzzCR()
		{
			string[] expected =
			{
				"ozzc_blending_job",
				"ozzc_float4x4_from_affine",
				"ozzc_float4x4_mul",
				"ozzc_float4x4_invert",
				"ozzc_float4x4_identity",
				"ozzc_local_to_model_job",
			};
			foreach (string entry in expected)
			{
				MethodInfo method = typeof(OzzNative).GetMethod(entry, BindingFlags.Public | BindingFlags.Static);
				Assert.IsNotNull(method, $"missing declaration {entry}");
				var attr = (DllImportAttribute)method.GetCustomAttributes(typeof(DllImportAttribute), false)[0];
				Assert.AreEqual("ozz_c_r", attr.Value);
				Assert.AreEqual(entry, attr.EntryPoint);
				Assert.AreEqual(CallingConvention.Cdecl, attr.CallingConvention);
			}
		}

		[Test]
		public void NativeMethods_DeclaresTheEntryPointsTheWrappersUse()
		{
			string[] expected =
			{
				"ozzc_version_string",
				"ozzc_simd_implementation",
				"ozzc_skeleton_load_mem",
				"ozzc_skeleton_num_joints",
				"ozzc_skeleton_num_soa_joints",
				"ozzc_skeleton_joint_name",
				"ozzc_skeleton_joint_parent",
				"ozzc_skeleton_find_joint",
				"ozzc_skeleton_rest_poses",
				"ozzc_skeleton_destroy",
				"ozzc_animation_load_mem",
				"ozzc_animation_duration",
				"ozzc_animation_num_tracks",
				"ozzc_animation_num_soa_tracks",
				"ozzc_animation_name",
				"ozzc_animation_size_bytes",
				"ozzc_animation_destroy",
				"ozzc_track_load_mem",
				"ozzc_track_type",
				"ozzc_track_name",
				"ozzc_track_num_keyframes",
				"ozzc_track_size_bytes",
				"ozzc_track_sample",
				"ozzc_track_destroy",
				"ozzc_sampling_job",
				"ozzc_sampling_context_create",
				"ozzc_sampling_context_max_tracks",
				"ozzc_sampling_context_resize",
				"ozzc_sampling_context_invalidate",
				"ozzc_sampling_context_destroy",
			};
			foreach (string name in expected)
			{
				MethodInfo method = typeof(OzzC.NativeMethods).GetMethod(name, BindingFlags.Public | BindingFlags.Static);
				Assert.IsNotNull(method, $"missing binding {name}");
				var attr = (DllImportAttribute)method.GetCustomAttributes(typeof(DllImportAttribute), false)[0];
				Assert.AreEqual("ozz_c_r", attr.Value);
			}
		}
	}
}