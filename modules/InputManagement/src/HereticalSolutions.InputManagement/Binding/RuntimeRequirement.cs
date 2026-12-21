using System.Collections.Generic;

using HereticalSolutions.InputManagement.DTOs;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A compiled requirement: resolved source(s), the interaction state
	/// machine instance, its pooled state, and the compiled processor chain.
	/// For single-source interactions, <see cref="Sources"/> has one entry;
	/// for Chord/Sequence it has one entry per member.
	/// </summary>
	public sealed class RuntimeRequirement
	{
		/// <summary>Resolved sources (1 for single-source, N for Chord/Sequence).</summary>
		public ResolvedSource[] Sources;

		/// <summary>Optional composite resolver feeding a single logical value.</summary>
		public RuntimeComposite Composite;

		/// <summary>The interaction kind.</summary>
		public EInputInteraction Interaction;

		/// <summary>Single-source interaction evaluator (null for Chord/Sequence).</summary>
		public IInputInteraction Evaluator;

		/// <summary>Pooled mutable state for the interaction.</summary>
		public InteractionState State;

		/// <summary>Tuning parameters.</summary>
		public InteractionParams Params;

		/// <summary>Compiled processor chain (struct array, evaluated in order).</summary>
		public IInputProcessor[] Processors;

		// Cross-source scratch (Chord/Sequence), reused every tick.

		internal bool[] MemberActuated;

		internal bool[] MemberPressedThisTick;

		internal double[] MemberRisingEdgeTime;

		internal bool[] MemberWasActuated;

		/// <summary>
		/// Reads the requirement's current logical value: composite-resolved
		/// or single-source, then coerced to the action kind and processed.
		/// </summary>
		public InputValue ReadValue(
			EInputValueKind actionKind,
			float coercionThreshold)
		{
			InputValue raw = Composite != null
				? Composite.Read()
				: (Sources.Length > 0
					? Sources[0].Read()
					: InputValue.None);

			InputValue coerced = InputValueCoercion.Coerce(
				raw,
				actionKind,
				coercionThreshold);

			var chain = Processors;

			for (int i = 0; i < chain.Length; i++)
			{
				coerced = chain[i].Process(coerced);
			}

			return coerced;
		}

		/// <summary>Resets interaction state (context disable, hot-plug loss).</summary>
		public void ResetState()
		{
			State.Reset();

			if (MemberWasActuated != null)
			{
				for (int i = 0; i < MemberWasActuated.Length; i++)
				{
					MemberWasActuated[i] = false;

					MemberActuated[i] = false;

					MemberPressedThisTick[i] = false;

					MemberRisingEdgeTime[i] = 0.0;
				}
			}
		}

		/// <summary>(Re)resolves all sources against the registry.</summary>
		public void Resolve(DeviceRegistry registry)
		{
			for (int i = 0; i < Sources.Length; i++)
			{
				Sources[i].Resolve(registry);
			}

			Composite?.Resolve(registry);
		}

		/// <summary>Drops bindings pointing at the given device and resets state.</summary>
		public void UnresolveIfBoundTo(IInputDevice device)
		{
			bool lost = false;

			for (int i = 0; i < Sources.Length; i++)
			{
				if (Sources[i].IsBoundTo(device))
				{
					lost = true;

					Sources[i].UnresolveIfBoundTo(device);
				}
			}

			if (Composite != null
				&& Composite.UnresolveIfBoundTo(device))
			{
				lost = true;
			}

			if (lost)
			{
				ResetState();
			}
		}
	}
}
