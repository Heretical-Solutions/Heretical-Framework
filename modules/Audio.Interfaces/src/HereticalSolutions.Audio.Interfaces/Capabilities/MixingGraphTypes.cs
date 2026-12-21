using System.Collections.Generic;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Audio mixer node in a driver's node graph.
	/// </summary>
	public interface IMixerNode
	{
		/// <summary>Name of the node.</summary>
		string Name { get; set; }

		/// <summary>Volume of the node (0..1).</summary>
		float Volume { get; set; }

		/// <summary>Pitch multiplier.</summary>
		float Pitch { get; set; }
	}

	/// <summary>
	/// Audio effect node in a driver's node graph.
	/// </summary>
	public interface IEffectNode
	{
		/// <summary>Type of effect.</summary>
		EffectType EffectType { get; }

		/// <summary>Parameters of the effect.</summary>
		IReadOnlyDictionary<string, object> Parameters { get; set; }

		/// <summary>Whether the effect is enabled.</summary>
		bool IsEnabled { get; set; }
	}
}
