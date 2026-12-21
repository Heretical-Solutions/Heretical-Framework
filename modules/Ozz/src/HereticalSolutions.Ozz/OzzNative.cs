using System;
using System.Runtime.InteropServices;
using OzzC;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Corrected P/Invoke signatures for the ozz_c job functions whose
	/// auto-generated <c>OzzC</c> signatures are not directly marshalable.
	///
	/// Problem: <c>OzzC.ozzc_BlendLayer</c> declares <c>ozzc_Transform[]
	/// transform</c> and <c>OzzC.ozzc_Float4x4</c> declares <c>float[] cols</c>.
	/// When such a struct is passed <em>by value</em> inside an array
	/// parameter (e.g. <c>ozzc_BlendLayer[]</c>), the default P/Invoke marshaler
	/// does <strong>not</strong> convert the managed array field into a native
	/// pointer — the field needs explicit <c>[MarshalAs(UnmanagedType.LPArray)]</c>,
	/// which the CppSharp output omits. Calling those overloads would pass
	/// garbage pointers.
	///
	/// Fix: re-declare the affected job functions here with <c>IntPtr</c>
	/// signatures and blittable mirror structs that carry the pointer
	/// explicitly. Affected: <c>ozzc_blending_job</c> (BlendLayer.transform),
	/// <c>ozzc_local_to_model_job</c> (root + out_models are
	/// <c>ozzc_Float4x4[]</c>), and the <c>ozzc_float4x4_*</c> math helpers.
	/// <c>ozzc_sampling_job</c> takes <c>ozzc_Transform[]</c> (pure POD) so it
	/// marshals fine and is used straight from <c>OzzC.NativeMethods</c>.
	///
	/// The <c>DllName</c> matches the shipped bindings ("ozz_c_r"); it resolves
	/// via the native-lib preload in the Unity layer.
	/// </summary>
	public static class OzzNative
	{
		private const string DllName = "ozz_c_r";

		/// <summary>
		/// Blittable mirror of the C <c>ozzc_BlendLayer</c>: a float weight
		/// followed by a pointer to <c>num_joints</c> <c>ozzc_Transform</c>.
		/// <c>ozzc_Transform</c> is already blittable (POD of floats).
		/// </summary>
		[StructLayout(LayoutKind.Sequential)]
		public struct BlendLayerN
		{
			public float weight;
			public IntPtr transform;
		}

		/// <summary>Blittable single-matrix-in / single-matrix-out buffer.</summary>
		[StructLayout(LayoutKind.Sequential)]
		public struct Float4x4N
		{
			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
			public float[] cols;
		}

		[DllImport(DllName, CallingConvention = CallingConvention.Cdecl,
			EntryPoint = "ozzc_blending_job")]
		public static extern ozzc_Result ozzc_blending_job(
			int num_joints,
			IntPtr layers, int num_layers,
			IntPtr additive_layers, int num_additive,
			IntPtr rest_pose,
			float threshold,
			IntPtr out_locals);

		[DllImport(DllName, CallingConvention = CallingConvention.Cdecl,
			EntryPoint = "ozzc_float4x4_from_affine")]
		public static extern void ozzc_float4x4_from_affine(
			IntPtr t, IntPtr @out);

		[DllImport(DllName, CallingConvention = CallingConvention.Cdecl,
			EntryPoint = "ozzc_float4x4_mul")]
		public static extern void ozzc_float4x4_mul(
			IntPtr a, IntPtr b, IntPtr @out);

		[DllImport(DllName, CallingConvention = CallingConvention.Cdecl,
			EntryPoint = "ozzc_float4x4_invert")]
		public static extern int ozzc_float4x4_invert(IntPtr m, IntPtr @out);

		[DllImport(DllName, CallingConvention = CallingConvention.Cdecl,
			EntryPoint = "ozzc_float4x4_identity")]
		public static extern void ozzc_float4x4_identity(IntPtr @out);

		/// <summary>
		/// Local-to-model job. The <c>OzzC</c> array overload takes
		/// <c>ozzc_Float4x4[] root</c> / <c>ozzc_Float4x4[] out_models</c>, whose
		/// nested <c>float[] cols</c> field does not marshal by value — pass the
		/// pinned buffers as <c>IntPtr</c> instead. <c>root</c> may be
		/// <c>IntPtr.Zero</c> (identity).
		/// </summary>
		[DllImport(DllName, CallingConvention = CallingConvention.Cdecl,
			EntryPoint = "ozzc_local_to_model_job")]
		public static extern ozzc_Result ozzc_local_to_model_job(
			IntPtr skeleton,
			IntPtr locals,      // ozzc_Transform[num_joints], blittable POD
			IntPtr root,        // ozzc_Float4x4[1] or IntPtr.Zero
			int from, int to, int from_excluded,
			IntPtr out_models); // ozzc_Float4x4[num_joints]
	}
}
