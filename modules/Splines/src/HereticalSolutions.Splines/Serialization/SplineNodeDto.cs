using System;

namespace HereticalSolutions.Splines
{
	/// <summary>
	/// Primitive-floats-only spline node DTO. Consumed by System.Text.Json,
	/// protobuf-net, Persistence and Unity serialization without custom
	/// surrogates. Tangents are Bezier control-point offsets.
	/// </summary>
	[Serializable]
	public struct SplineNodeDto
	{
		public float PX;
		public float PY;
		public float PZ;

		public float ITX;
		public float ITY;
		public float ITZ;

		public float OTX;
		public float OTY;
		public float OTZ;

		public float Roll;

		public float Scale;

		public int InMode;

		public int OutMode;
	}
}
