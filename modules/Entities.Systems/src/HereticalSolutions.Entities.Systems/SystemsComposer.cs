using System;
using System.Collections.Generic;
using System.Threading;

using HereticalSolutions.FlowPipeline;
using HereticalSolutions.FlowPipeline.Factories;

namespace HereticalSolutions.Entities.Systems
{
	/// <summary>One ECS system ticking against the game context.</summary>
	public interface ISystem<TContext>
	{
		void Tick(TContext context);
	}

	/// <summary>
	/// Composes the frame's systems into a FlowPipeline graph: named phases
	/// are pipeline stages, systems are Action nodes anchored to stage ends in
	/// registration order, each wrapped in an exception guard (a throwing
	/// system must not kill the frame's remaining systems). Compiled once at
	/// startup, ticked per frame on the sync fast path.
	/// </summary>
	public sealed class SystemsComposer<TContext>
	{
		private readonly IFlowPipelineFactory flowFactory = new FlowPipelineFactory();

		private readonly IFlowGraphBuilder<Action> builder;

		private readonly List<string> stageNames = new List<string>();

		private TContext context;

		public SystemsComposer()
		{
			builder = flowFactory.CreateBuilder<Action>();
		}

		/// <summary>The context closed over by compiled system delegates.</summary>
		public TContext Context
		{
			get => context;
			set => context = value;
		}

		/// <summary>System exception hook (plug into HereticalSolutions.Logging).</summary>
		public Action<string, Exception> OnSystemError { get; set; } = (_, __) => { };

		/// <summary>Declare a phase (stage) appended after the previous one.</summary>
		public SystemsComposer<TContext> AddStage(string stageName)
		{
			if (stageNames.Count == 0)
				builder.AddStage(stageName);
			else
				builder.AddStageAfter(stageName, stageNames[stageNames.Count - 1]);

			stageNames.Add(stageName);
			return this;
		}

		/// <summary>Register a system at the end of the given stage.</summary>
		public SystemsComposer<TContext> AddSystem(
			string stageName,
			string systemName,
			ISystem<TContext> system)
		{
			var errorHandler = OnSystemError;

			builder.AtStageEnd(stageName).Add(() =>
			{
				try
				{
					system.Tick(context);
				}
				catch (Exception exception)
				{
					errorHandler(systemName, exception);
				}
			});

			return this;
		}

		/// <summary>
		/// Compile the frame graph: FlowPipeline builder + validator for
		/// structure, SyncWaveExecutor for execution (avoids the sync-over-async
		/// hardlock hazard of SyncPipelineCompiler in headless runners).
		/// Constraint: sequential sync operations only.
		/// </summary>
		public Action<CancellationToken> Compile()
		{
			var graph = builder.Build();

			return SyncWaveExecutor.Compile(graph);
		}
	}

	/// <summary>
	/// Fixed/variable timestep driver: the variable graph ticks every frame;
	/// the fixed graph ticks as many times as the accumulator allows. The
	/// fixed graph is also the rollback/resimulation entry point.
	/// </summary>
	public sealed class FrameLoop
	{
		private readonly Action<CancellationToken> variableGraph;

		private readonly Action<CancellationToken> fixedGraph;

		private readonly float fixedDeltaTime;

		private float accumulator;

		public FrameLoop(
			Action<CancellationToken> variableGraph,
			Action<CancellationToken> fixedGraph = null,
			float fixedDeltaTime = 1f / 60f)
		{
			this.variableGraph = variableGraph;
			this.fixedGraph = fixedGraph;
			this.fixedDeltaTime = fixedDeltaTime;
		}

		public void Tick(float deltaTime, CancellationToken cancellationToken = default)
		{
			if (fixedGraph != null)
			{
				accumulator += deltaTime;

				while (accumulator >= fixedDeltaTime)
				{
					fixedGraph(cancellationToken);
					accumulator -= fixedDeltaTime;
				}
			}

			variableGraph?.Invoke(cancellationToken);
		}
	}
}
