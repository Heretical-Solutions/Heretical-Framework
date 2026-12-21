using System.Buffers;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// One fiber: program counter, call-frame stack, state. The value stack
	/// exists for expression temporaries and call marshalling.
	/// </summary>
	public sealed class DiligentFiber
	{
		private readonly Stack<DiligentCallFrame> frames =
			new Stack<DiligentCallFrame>(8);

		private readonly Stack<DiligentCallFrame> framePool =
			new Stack<DiligentCallFrame>(8);

		private readonly Stack<DiligentValue> valueStack =
			new Stack<DiligentValue>(64);

		private DiligentCallFrame currentFrame;

		public DiligentFiber(int id)
		{
			Id = id;
		}

		public int Id { get; }

		public int PC;

		public EDiligentFiberState State;

		/// <summary>The active suspension (null while Running/Dead).</summary>
		public IDiligentResumption Resumption { get; private set; }

		public int FrameCount => frames.Count;

		public Stack<DiligentValue> ValueStack => valueStack;

		public DiligentCallFrame CurrentFrame => currentFrame;

		public DiligentValue[] CurrentSlots => currentFrame?.Slots;

		public void Initialize(DiligentProgram program)
		{
			Clear();

			currentFrame = ObtainFrame(program.RequiredSlots, returnPC: -1, returnSlot: -1);

			frames.Push(currentFrame);

			PC = 0;

			State = EDiligentFiberState.Running;
		}

		/// <summary>Initialize as a spawned fiber at a specific address
		/// (event handlers, async functions, tests).</summary>
		public void Initialize(int address, int slotCount)
		{
			Clear();

			currentFrame = ObtainFrame(slotCount, returnPC: -1, returnSlot: -1);

			frames.Push(currentFrame);

			PC = address;

			State = EDiligentFiberState.Running;
		}

		/// <summary>Suspend this fiber behind a resumption.</summary>
		public void SuspendWith(IDiligentResumption resumption)
		{
			Resumption = resumption;

			State = resumption.SuspensionState;
		}

		/// <summary>Resume after the resumption completed.</summary>
		public void ResumeFromSuspension()
		{
			Resumption = null;

			State = EDiligentFiberState.Running;
		}

		public void PushFrame(int slotCount, int returnPC, int returnSlot)
		{
			currentFrame = ObtainFrame(slotCount, returnPC, returnSlot);

			frames.Push(currentFrame);
		}

		/// <summary>Pop the current frame. Returns false when the last frame
		/// was popped (fiber is done).</summary>
		public bool PopFrame()
		{
			if (frames.Count == 0)
				return false;

			ReleaseFrame(frames.Pop());

			if (frames.Count == 0)
			{
				currentFrame = null;

				return false;
			}

			currentFrame = frames.Peek();

			return true;
		}

		public void Clear()
		{
			while (frames.Count > 0)
				ReleaseFrame(frames.Pop());

			currentFrame = null;

			valueStack.Clear();

			Resumption = null;

			PC = 0;

			State = EDiligentFiberState.Dead;
		}

		private DiligentCallFrame ObtainFrame(int slotCount, int returnPC, int returnSlot)
		{
			var frame = framePool.Count > 0
				? framePool.Pop()
				: new DiligentCallFrame();

			int capacity = slotCount < 16 ? 16 : slotCount;

			if (frame.Slots == null || frame.Slots.Length < slotCount)
			{
				if (frame.Slots != null)
					ArrayPool<DiligentValue>.Shared.Return(frame.Slots);

				frame.Slots = ArrayPool<DiligentValue>.Shared.Rent(capacity);
			}

			frame.Reset(frame.Slots, slotCount, returnPC, returnSlot);

			return frame;
		}

		private void ReleaseFrame(DiligentCallFrame frame)
		{
			framePool.Push(frame);
		}

		/// <summary>Return pooled slot arrays (process teardown only).</summary>
		public void ReleasePooledArrays()
		{
			foreach (var frame in framePool)
			{
				if (frame.Slots != null)
				{
					ArrayPool<DiligentValue>.Shared.Return(frame.Slots);

					frame.Slots = null;
				}
			}
		}
	}
}
