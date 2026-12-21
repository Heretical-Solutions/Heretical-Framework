using System;

namespace HereticalSolutions.Networking.ECS.Time
{
    public interface INetworkClock
    {
        int SimTickRate { get; }
        int NetTickRate { get; }

        uint CurSimTick { get; }
        uint CurNetTick { get; }

        uint LastRealTick { get; }
        uint LastProcessedTick { get; }

        bool InPrediction { get; }
        bool IsFirstTimePredictedTick { get; }

        float SimDt { get; }
        float NetDt { get; }

        float NetInterpolationAlpha { get; }

        int MaxSimCatchupTicks { get; }
        int MaxNetCatchupTicks { get; }

        event Action<uint> OnSimTick;
        event Action<uint> OnNetTick;

        void Pump(float realDeltaTime);

        void SetPredictionState(bool inPrediction, uint lastRealTick, uint lastProcessedTick, bool isFirstTimePredicted);
    }
}
