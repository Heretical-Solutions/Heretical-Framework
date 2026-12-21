using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.Core
{
	public class HandlerRegistry : IHandlerRegistry
	{
		private readonly Dictionary<string, IPacketHandler> handlers;

		private readonly ILogger logger;

		public HandlerRegistry(
			ILogger logger = null)
		{
			handlers = new Dictionary<string, IPacketHandler>();

			this.logger = logger;
		}

		public void Register(string handlerName, IPacketHandler handler)
		{
			if (string.IsNullOrEmpty(handlerName))
			{
				throw new ArgumentNullException(nameof(handlerName));
			}

			if (handler == null)
			{
				throw new ArgumentNullException(nameof(handler));
			}

			if (handlers.ContainsKey(handlerName))
			{
				logger?.Prepare<HandlerRegistry>(ESeverity.WARNING)
					.Log(
						$"OVERWRITING HANDLER '{handlerName}'");
			}

			handlers[handlerName] = handler;
		}

		public void Register(IEnumerable<KeyValuePair<string, IPacketHandler>> handlerPairs)
		{
			foreach (var kvp in handlerPairs)
			{
				Register(kvp.Key, kvp.Value);
			}
		}

		public IPacketHandler GetHandler(string handlerName)
		{
			if (!handlers.TryGetValue(handlerName, out var handler))
			{
				throw new KeyNotFoundException(
					$"HANDLER '{handlerName}' NOT FOUND IN REGISTRY");
			}

			return handler;
		}

		public bool TryGetHandler(string handlerName, out IPacketHandler handler)
		{
			return handlers.TryGetValue(handlerName, out handler);
		}

		public bool IsRegistered(string handlerName)
		{
			return handlers.ContainsKey(handlerName);
		}
	}
}
