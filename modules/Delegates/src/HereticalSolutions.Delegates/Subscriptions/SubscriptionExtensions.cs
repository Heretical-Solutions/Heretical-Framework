using System;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Attaches handlers to a publisher through the erased <see cref="ISubscribable"/>
	/// handle, without holding the publisher's argument shape in a variable.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The publisher behind the handle is typed; these methods select the matching typed
	/// overload and return the subscription as the erased <see cref="ISubscription"/>, so
	/// any subscription can be stored the same way.
	/// </para>
	/// <para>
	/// These methods live in the Delegates implementation assembly because the concrete
	/// subscription types are internal. Referencing <c>HereticalSolutions.Delegates</c> is
	/// therefore required; <c>HereticalSolutions.Delegates.Interfaces</c> alone is not
	/// enough.
	/// </para>
	/// <para>
	/// Only the one- and two-argument overloads are provided. Subscriptions created here
	/// are ordinary and unpooled and log nothing; use
	/// <c>Factories.ISubscriptionFactory</c> when a pooled subscription or custom logging
	/// is required.
	/// </para>
	/// <para>
	/// Async and concurrent publishers also expose <see cref="ISubscribable"/>, so these
	/// methods are callable on them, but that is not supported: their lifecycle and
	/// threading behaviour is not defined here. Attach to those publishers through their
	/// own typed contracts.
	/// </para>
	/// <para>
	/// Publishing to a subscription created here boxes nothing and allocates no argument
	/// array per publish. Attachment itself allocates the subscription object.
	/// </para>
	/// </remarks>
	public static class SubscriptionExtensions
	{
		/// <summary>
		/// Attaches a one-argument handler to the publisher and returns the subscription.
		/// </summary>
		/// <typeparam name="T1">Argument type.</typeparam>
		/// <param name="publisher">The publisher to attach to.</param>
		/// <param name="handler">The handler invoked on each publish.</param>
		/// <returns>The attached subscription.</returns>
		/// <exception cref="ArgumentNullException"><paramref name="publisher"/> or
		/// <paramref name="handler"/> is null.</exception>
		/// <exception cref="InvalidOperationException">The publisher does not accept a
		/// one-argument handler of <typeparamref name="T1"/>, or it refused the
		/// subscription.</exception>
		public static ISubscription Subscribe<T1>(
			this ISubscribable publisher,
			Action<T1> handler)
		{
			if (publisher == null)
			{
				throw new ArgumentNullException(nameof(publisher));
			}

			if (handler == null)
			{
				throw new ArgumentNullException(nameof(handler));
			}

			if (!(publisher is ISubscribableSingleArg<T1> typedPublisher))
			{
				throw new InvalidOperationException(
					$"{nameof(Subscribe)}<{typeof(T1).Name}> requires a publisher that accepts a "
					+ $"one-argument handler of type {typeof(T1).Name} through "
					+ $"{nameof(ISubscribableSingleArg<T1>)}, but the receiver "
					+ $"'{publisher.GetType().FullName}' does not.");
			}

			var subscription = new SubscriptionSingleArg<T1>(
				handler,
				null);

			if (!typedPublisher.Subscribe(subscription))
			{
				throw new InvalidOperationException(
					$"{nameof(Subscribe)}<{typeof(T1).Name}> could not attach the created "
					+ $"subscription to publisher '{publisher.GetType().FullName}' (the publisher "
					+ $"refused the subscription).");
			}

			return subscription;
		}

		/// <summary>
		/// Attaches a two-argument handler to the publisher and returns the subscription.
		/// </summary>
		/// <typeparam name="T1">First argument type.</typeparam>
		/// <typeparam name="T2">Second argument type.</typeparam>
		/// <param name="publisher">The publisher to attach to.</param>
		/// <param name="handler">The handler invoked on each publish.</param>
		/// <returns>The attached subscription.</returns>
		/// <exception cref="ArgumentNullException"><paramref name="publisher"/> or
		/// <paramref name="handler"/> is null.</exception>
		/// <exception cref="InvalidOperationException">The publisher does not accept a
		/// two-argument handler of <typeparamref name="T1"/>/<typeparamref name="T2"/>, or
		/// it refused the subscription.</exception>
		public static ISubscription Subscribe<T1, T2>(
			this ISubscribable publisher,
			Action<T1, T2> handler)
		{
			if (publisher == null)
			{
				throw new ArgumentNullException(nameof(publisher));
			}

			if (handler == null)
			{
				throw new ArgumentNullException(nameof(handler));
			}

			if (!(publisher is ISubscribableTwoArgs<T1, T2> typedPublisher))
			{
				throw new InvalidOperationException(
					$"{nameof(Subscribe)}<{typeof(T1).Name}, {typeof(T2).Name}> requires a publisher "
					+ $"that accepts a two-argument handler of types {typeof(T1).Name}/"
					+ $"{typeof(T2).Name} through {nameof(ISubscribableTwoArgs<T1, T2>)}, but the "
					+ $"receiver '{publisher.GetType().FullName}' does not.");
			}

			var subscription = new SubscriptionTwoArgs<T1, T2>(
				handler,
				null);

			if (!typedPublisher.Subscribe(subscription))
			{
				throw new InvalidOperationException(
					$"{nameof(Subscribe)}<{typeof(T1).Name}, {typeof(T2).Name}> could not attach the "
					+ $"created subscription to publisher '{publisher.GetType().FullName}' (the "
					+ $"publisher refused the subscription).");
			}

			return subscription;
		}
	}
}
