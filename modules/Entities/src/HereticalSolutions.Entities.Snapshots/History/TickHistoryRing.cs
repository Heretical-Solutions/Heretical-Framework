using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities.Snapshots
{
    /// <summary>
    /// Default <see cref="ITickHistory{TPayload}"/> ring buffer. Records must
    /// arrive in non-decreasing tick order; a record for a tick older than the
    /// oldest retained tick is rejected as late (evicted history cannot be
    /// resurrected and late commands must not corrupt a replay window).
    /// </summary>
    public sealed class TickHistoryRing<TPayload> : ITickHistory<TPayload>
    {
        private readonly int _capacity;
        private readonly Dictionary<uint, List<TPayload>> _byTick = new Dictionary<uint, List<TPayload>>();
        private readonly Queue<uint> _evictionOrder = new Queue<uint>();

        public TickHistoryRing(int capacity = 64)
        {
            _capacity = Math.Max(1, capacity);
        }

        public int Capacity => _capacity;
        public uint OldestTick => _evictionOrder.Count > 0 ? _evictionOrder.Peek() : 0;
        public uint NewestTick { get; private set; }
        public bool IsEmpty => _byTick.Count == 0;

        public void Record(uint tick, in TPayload payload)
        {
            // Late-record rejection: with non-decreasing recording the queue
            // head is the oldest retained tick, so anything older is outside
            // the retention window and must not re-enter it.
            if (_evictionOrder.Count > 0 && tick < _evictionOrder.Peek())
                throw new InvalidOperationException(
                    $"Late input record rejected: tick {tick} is older than the " +
                    $"oldest retained tick {_evictionOrder.Peek()}. Inputs must be " +
                    $"recorded in non-decreasing tick order; evicted history cannot " +
                    $"be resurrected.");

            if (!_byTick.TryGetValue(tick, out var list))
            {
                list = new List<TPayload>();
                _byTick[tick] = list;
                _evictionOrder.Enqueue(tick);

                while (_evictionOrder.Count > _capacity)
                {
                    var evicted = _evictionOrder.Dequeue();
                    _byTick.Remove(evicted);
                }
            }

            list.Add(payload);
            if (tick > NewestTick)
                NewestTick = tick;
        }

        public IReadOnlyList<TPayload> Get(uint tick)
        {
            return _byTick.TryGetValue(tick, out var list)
                ? list
                : (IReadOnlyList<TPayload>)Array.Empty<TPayload>();
        }

        public void Prune(uint oldestKeepTick)
        {
            var ticks = _evictionOrder.ToArray();
            _evictionOrder.Clear();
            foreach (var tick in ticks)
            {
                if (tick < oldestKeepTick)
                    _byTick.Remove(tick);
                else
                    _evictionOrder.Enqueue(tick);
            }
        }

        public void Clear()
        {
            _byTick.Clear();
            _evictionOrder.Clear();
            NewestTick = 0;
        }
    }
}
