using System;
using System.Collections.Generic;

using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;

namespace HereticalSolutions.FSM.Builders
{
	/// <summary>
	/// Fluent builder for <see cref="BaseStateMachine{TKey, TBaseState}"/>.
	/// Key-based API — no reflection required.
	/// </summary>
	/// <typeparam name="TKey">The key type for states and transitions.</typeparam>
	/// <typeparam name="TBaseState">
	/// The base state type. Must implement <see cref="IFSMState"/>.
	/// </typeparam>
	public class StateMachineBuilder<TKey, TBaseState>
		where TBaseState : IFSMState
	{
		private Dictionary<TKey, TBaseState> states;

		private Dictionary<TKey, IFSMTransition<TKey>> transitions;

		private IFSMTransitionController<TBaseState> transitionController;

		private TKey initialStateKey;

		private bool initialStateSet;

		private ILogger logger;

		private Func<TransitionRequest> requestFactory;

		private IPublisherFactory publisherFactory;

		/// <summary>
		/// Resets the builder to a fresh state.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState> New(
			IPublisherFactory publisherFactory)
		{
			this.publisherFactory = publisherFactory
				?? throw new ArgumentNullException(nameof(publisherFactory));

			states = new Dictionary<TKey, TBaseState>();

			transitions = new Dictionary<TKey, IFSMTransition<TKey>>();

			transitionController = new BasicTransitionController<TBaseState>();

			initialStateKey = default;

			initialStateSet = false;

			logger = null;

			requestFactory = null;

			return this;
		}

		/// <summary>
		/// Registers a state with the given key.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState> AddState(
			TKey key,
			TBaseState state)
		{
			if (states.ContainsKey(key))
			{
				throw new ArgumentException(
					$"DUPLICATE STATE KEY: '{key}'");
			}

			states.Add(key, state);

			return this;
		}

		/// <summary>
		/// Registers a transition.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState> AddTransition(
			IFSMTransition<TKey> transition)
		{
			if (transitions.ContainsKey(transition.TransitionID))
			{
				throw new ArgumentException(
					$"DUPLICATE TRANSITION KEY: '{transition.TransitionID}'");
			}

			transitions.Add(transition.TransitionID, transition);

			return this;
		}

		/// <summary>
		/// Sets the initial state by key.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState> SetInitialState(
			TKey key)
		{
			initialStateKey = key;

			initialStateSet = true;

			return this;
		}

		/// <summary>
		/// Overrides the default transition controller.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState> SetTransitionController(
			IFSMTransitionController<TBaseState> controller)
		{
			transitionController = controller
				?? throw new ArgumentNullException(nameof(controller));

			return this;
		}

		/// <summary>
		/// Sets the logger.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState> SetLogger(
			ILogger logger)
		{
			this.logger = logger;

			return this;
		}

		/// <summary>
		/// Overrides the default request factory. The factory creates new
		/// transition requests when the internal pool is empty.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState> SetRequestFactory(
			Func<TransitionRequest> factory)
		{
			requestFactory = factory
				?? throw new ArgumentNullException(nameof(factory));

			return this;
		}

		/// <summary>
		/// Builds the state machine. Validates the configuration.
		/// </summary>
		public BaseStateMachine<TKey, TBaseState> Build()
		{
			Validate();

			// Use default request factory if none provided
			var effectiveRequestFactory = requestFactory
				?? CreateDefaultRequestFactory();

			return new BaseStateMachine<TKey, TBaseState>(
				states,
				transitions,
				transitionController,
				publisherFactory.BuildBroadcasterTwoArgs<TBaseState, TBaseState>(),
				publisherFactory.BuildBroadcasterTwoArgs<TBaseState, TBaseState>(),
				publisherFactory.BuildBroadcasterSingleArg<IFSMTransition<TKey>>(),
				initialStateKey,
				effectiveRequestFactory,
				logger);
		}

		private void Validate()
		{
			if (states.Count == 0)
			{
				throw new InvalidOperationException(
					"NO STATES REGISTERED");
			}

			if (!initialStateSet)
			{
				throw new InvalidOperationException(
					"NO INITIAL STATE SET");
			}

			if (!states.ContainsKey(initialStateKey))
			{
				throw new InvalidOperationException(
					$"INITIAL STATE '{initialStateKey}' NOT FOUND IN STATE REGISTRY");
			}

			foreach (var kvp in transitions)
			{
				var transition = kvp.Value;

				if (!states.ContainsKey(transition.FromStateKey))
				{
					throw new InvalidOperationException(
						$"TRANSITION '{transition.TransitionID}' REFERENCES " +
						$"UNREGISTERED FROM STATE '{transition.FromStateKey}'");
				}

				if (!states.ContainsKey(transition.ToStateKey))
				{
					throw new InvalidOperationException(
						$"TRANSITION '{transition.TransitionID}' REFERENCES " +
						$"UNREGISTERED TO STATE '{transition.ToStateKey}'");
				}
			}
		}

		private Func<TransitionRequest> CreateDefaultRequestFactory()
		{
			return () => new TransitionRequest(
				publisherFactory.BuildBroadcasterSingleArg<TBaseState>(),
				publisherFactory.BuildBroadcasterSingleArg<TBaseState>());
		}
	}
}
