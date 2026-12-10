using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	/// <summary>
	/// Records every rebase phase callback, the phase marker from the args,
	/// and the provider's offset at the time of the callback.
	/// </summary>
	internal sealed class RecordingHandler : IRebaseHandler
	{
		private readonly WorldOffsetProvider _provider;

		public RecordingHandler(int order = 0, WorldOffsetProvider provider = null)
		{
			Order = order;
			_provider = provider;
		}

		public int Order { get; }

		/// <summary>"P" / "A" / "S" per callback, in invocation order.</summary>
		public readonly List<string> Log = new List<string>();

		/// <summary>Args.Phase observed per callback.</summary>
		public readonly List<ERebasePhase> Phases = new List<ERebasePhase>();

		/// <summary>PreviousOffset per callback.</summary>
		public readonly List<Vector3> PreviousOffsets = new List<Vector3>();

		/// <summary>NewOffset per callback.</summary>
		public readonly List<Vector3> NewOffsets = new List<Vector3>();

		/// <summary>Delta per callback.</summary>
		public readonly List<Vector3> Deltas = new List<Vector3>();

		/// <summary>Sequence per callback.</summary>
		public readonly List<long> Sequences = new List<long>();

		/// <summary>
		/// Provider offset observed inside the callback (null provider
		/// records <see cref="float.NaN"/> components).
		/// </summary>
		public readonly List<Vector3> ObservedProviderOffsets = new List<Vector3>();

		public void OnRebasePrepare(RebaseArgs args)
		{
			Record("P", in args);
		}

		public void OnRebaseApply(RebaseArgs args)
		{
			Record("A", in args);
		}

		public void OnRebaseSettled(RebaseArgs args)
		{
			Record("S", in args);
		}

		private void Record(string marker, in RebaseArgs args)
		{
			Log.Add(marker);

			Phases.Add(args.Phase);

			PreviousOffsets.Add(args.PreviousOffset);

			NewOffsets.Add(args.NewOffset);

			Deltas.Add(args.Delta);

			Sequences.Add(args.Sequence);

			ObservedProviderOffsets.Add(
				_provider != null
					? _provider.CurrentOffset
					: new Vector3(float.NaN, float.NaN, float.NaN));
		}
	}

	/// <summary>
	/// Records callbacks like <see cref="RecordingHandler"/> but throws in
	/// every enabled phase.
	/// </summary>
	internal sealed class ThrowingHandler : IRebaseHandler
	{
		public ThrowingHandler(int order = 0)
		{
			Order = order;
		}

		public int Order { get; }

		public bool ThrowInPrepare = true;

		public bool ThrowInApply = true;

		public bool ThrowInSettled = true;

		public readonly List<string> Log = new List<string>();

		public void OnRebasePrepare(RebaseArgs args)
		{
			Log.Add("P");

			if (ThrowInPrepare)
			{
				throw new System.InvalidOperationException("Boom in Prepare");
			}
		}

		public void OnRebaseApply(RebaseArgs args)
		{
			Log.Add("A");

			if (ThrowInApply)
			{
				throw new System.InvalidOperationException("Boom in Apply");
			}
		}

		public void OnRebaseSettled(RebaseArgs args)
		{
			Log.Add("S");

			if (ThrowInSettled)
			{
				throw new System.InvalidOperationException("Boom in Settled");
			}
		}
	}
}
