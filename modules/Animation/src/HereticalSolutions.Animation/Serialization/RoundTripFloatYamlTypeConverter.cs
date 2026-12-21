using System;
using System.Globalization;

using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// YamlDotNet type converter that emits <see cref="float"/> and
	/// <see cref="double"/> scalars with the round-trip format ("R" /
	/// "G17") under the invariant culture. YamlDotNet's default scalar
	/// emission is invariant-culture but NOT round-trip (7th-digit drift
	/// on float values, e.g. -0.707106769 → -0.707106829), which broke
	/// wire-format round-trip fidelity — the module's contract.
	/// </summary>
	/// <remarks>
	/// Parsing also runs under the invariant culture so a payload written
	/// on one machine reads identically on another.
	/// </remarks>
	public sealed class RoundTripFloatYamlTypeConverter : IYamlTypeConverter
	{
		/// <inheritdoc/>
		public bool Accepts(Type type)
		{
			return type == typeof(float)
				|| type == typeof(double);
		}

		/// <inheritdoc/>
		public object ReadYaml(
			IParser parser,
			Type type,
			ObjectDeserializer rootDeserializer)
		{
			string value = parser.Consume<Scalar>().Value;

			if (type == typeof(float))
			{
				return float.Parse(value, CultureInfo.InvariantCulture);
			}

			return double.Parse(value, CultureInfo.InvariantCulture);
		}

		/// <inheritdoc/>
		public void WriteYaml(
			IEmitter emitter,
			object value,
			Type type,
			ObjectSerializer serializer)
		{
			string text = type == typeof(float)
				? ((float)value).ToString("R", CultureInfo.InvariantCulture)
				: ((double)value).ToString("G17", CultureInfo.InvariantCulture);

			emitter.Emit(new Scalar(text));
		}
	}
}
