namespace HereticalSolutions.Networking.ECS.Config
{
    public interface INetworkConfig
    {
        int SimTickRate { get; }
        int NetTickRate { get; }
        int SafeMtu { get; }
        int MaxFragmentedPayload { get; }
        int DirtyRingSize { get; }
        int BufferSize { get; }
        int MaxBufferSize { get; }
        int ForceAckThreshold { get; }
        int PvsBudgetNew { get; }
        int PvsBudgetEnter { get; }
        float PvsPriorityRange { get; }
        float PvsMaxRange { get; }
        int PredictTickBias { get; }
        float PredictLagBias { get; }
        bool Predict { get; }
        bool Interpolate { get; }
        int LanBroadcastPort { get; }
        string MasterServerUrl { get; }
        int ChannelsCount { get; }
        float SessionResumeWindow { get; }
        int CompressGameStateAbove { get; }
        int MaxSimCatchupTicks { get; }
        int MaxNetCatchupTicks { get; }
    }
}
