using System.Collections.Generic;

namespace HereticalSolutions.Networking.ECS.Prediction
{
    /// <summary>
    /// Input command from client to server.
    /// </summary>
    public struct InputCommand
    {
        public uint Sequence;
        public uint AtSimTick;
        public byte SubTick;
        public ushort InputId;
        public byte State;
        public float AxisX;
        public float AxisY;
    }

    /// <summary>
    /// Buffer for pending input commands.
    /// Stores inputs for prediction replay and server transmission.
    /// </summary>
    public interface IInputBuffer
    {
        void Enqueue(InputCommand cmd);
        void PruneAcked(uint lastAckSequence);
        IEnumerable<InputCommand> Replay(uint fromSimTick);
        int PendingCount { get; }
        void Clear();
    }
}
