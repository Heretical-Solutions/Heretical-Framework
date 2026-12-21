using System;
using OzzC;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Thrown when an ozz C job returns a non-<see cref="ozzc_Result.OZZC_OK"/>
	/// result. Carries the result code and the API name that failed.
	/// </summary>
	public sealed class OzzException : Exception
	{
		public ozzc_Result Result { get; }

		public string ApiName { get; }

		public OzzException(ozzc_Result result, string apiName)
			: base($"ozz job '{apiName}' failed: {result} ({(int)result})")
		{
			Result = result;
			ApiName = apiName;
		}

		public OzzException(ozzc_Result result, string apiName, string detail)
			: base($"ozz job '{apiName}' failed: {result} ({(int)result}) — {detail}")
		{
			Result = result;
			ApiName = apiName;
		}
	}

	/// <summary>
	/// Throws <see cref="OzzException"/> when the <c>result</c> argument is not
	/// <see cref="ozzc_Result.OZZC_OK"/>. Centralises the error check used by
	/// every job call in the runtime.
	/// </summary>
	internal static class OzzCheck
	{
		public static void Ok(ozzc_Result result, string apiName)
		{
			if (result != ozzc_Result.OZZC_OK)
				throw new OzzException(result, apiName);
		}

		public static void Ok(ozzc_Result result, string apiName, string detail)
		{
			if (result != ozzc_Result.OZZC_OK)
				throw new OzzException(result, apiName, detail);
		}
	}
}
