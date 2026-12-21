using HereticalSolutions.Networking.ECS.GameState;

namespace HereticalSolutions.Networking.ECS.Prediction
{
    public interface IPredictor
    {
        void PredictTo(uint targetSimTick);
    }

    public interface IReconciler
    {
        void ResetPredictedEntities(IFullRepresentation fullRep);
    }

    public interface IInterpolator
    {
        float GetInterpolationAlpha();
    }
}
