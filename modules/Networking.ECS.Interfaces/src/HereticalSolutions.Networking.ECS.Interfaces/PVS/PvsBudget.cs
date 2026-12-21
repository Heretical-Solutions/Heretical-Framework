using HereticalSolutions.Networking.ECS.GameState;

namespace HereticalSolutions.Networking.ECS.PVS
{
    public struct PvsBudget
    {
        public int NewLimit;
        public int EnterLimit;
        public int ConsumedNew;
        public int ConsumedEnter;
    }
}
