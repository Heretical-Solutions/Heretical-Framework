namespace HereticalSolutions.Networking
{
	public interface ISubSystemGetContext
	{
		string CurrentState { get; }

		void TransitionTo(string newState);
	}
}
