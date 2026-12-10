using System;
using System.Collections.Generic;

using HereticalSolutions.Delegates;
using HereticalSolutions.FSM.Builders;
using HereticalSolutions.Logging;

namespace HereticalSolutions.FSM.Factories
{
	/// <summary>
	/// Factory for creating state machines and builders.
	/// Thin — delegates to <see cref="StateMachineBuilder{TKey, TBaseState}"/>
	/// for most construction.
	/// </summary>
	public class FSMFactory
	{
		private readonly IPublisherFactory publisherFactory;

		private readonly ILoggerResolver loggerResolver;

		public FSMFactory(
			IPublisherFactory publisherFactory,
			ILoggerResolver loggerResolver = null)
		{
			this.publisherFactory = publisherFactory
				?? throw new ArgumentNullException(nameof(publisherFactory));

			this.loggerResolver = loggerResolver;
		}

		/// <summary>
		/// Creates a new builder for a state machine with the given key
		/// and state types.
		/// </summary>
		public StateMachineBuilder<TKey, TBaseState>
			CreateBuilder<TKey, TBaseState>()
			where TBaseState : IFSMState
		{
			return new StateMachineBuilder<TKey, TBaseState>()
				.New(publisherFactory);
		}

		/// <summary>
		/// Creates a state machine directly without using the builder.
		/// </summary>
		public BaseStateMachine<TKey, TBaseState>
			CreateMachine<TKey, TBaseState>(
				Dictionary<TKey, TBaseState> states,
				Dictionary<TKey, IFSMTransition<TKey>> transitions,
				IFSMTransitionController<TBaseState> transitionController,
				TKey initialStateKey,
				ILogger logger = null)
			where TBaseState : IFSMState
		{
			Func<TransitionRequest> requestFactory =
				() => new TransitionRequest(
					publisherFactory.BuildBroadcasterSingleArg<TBaseState>(),
					publisherFactory.BuildBroadcasterSingleArg<TBaseState>());

			return new BaseStateMachine<TKey, TBaseState>(
				states,
				transitions,
				transitionController,
				publisherFactory.BuildBroadcasterTwoArgs<TBaseState, TBaseState>(),
				publisherFactory.BuildBroadcasterTwoArgs<TBaseState, TBaseState>(),
				publisherFactory.BuildBroadcasterSingleArg<IFSMTransition<TKey>>(),
				initialStateKey,
				requestFactory,
				logger);
		}
	}
}
