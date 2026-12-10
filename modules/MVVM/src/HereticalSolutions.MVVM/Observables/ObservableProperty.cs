using System;
using System.Collections.Generic;

namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// Default implementation of <see cref="IObservableProperty{T}"/>.
	/// - Setting an equal value (per EqualityComparer.Default) is a no-op.
	/// - Re-entrancy safe: setting the value from inside a change handler
	///   stores the new value and coalesces a follow-up notification instead
	///   of recursing. Handlers observe each distinct value in set order, at
	///   most once, with no stack growth.
	/// - PollValue() evaluates the source into a LOCAL and applies it only on
	///   change; the stored value is never written through an out parameter.
	/// - ClearValue() resets only the value; Dispose() drops listeners and
	///   the source/sink wiring.
	/// </summary>
	/// <typeparam name="T">The type of the observed value.</typeparam>
	public class ObservableProperty<T>
		: IObservableProperty<T>,
		  IDisposable
	{
		private T value;

		private Action<T> onValueChanged;

		private ObservableSource<T> source;

		private ObservableSink<T> sink;

		private bool isNotifying;

		private bool hasPendingNotification;

		public ObservableProperty()
		{
			value = default;
		}

		public ObservableProperty(
			T initialValue)
		{
			value = initialValue;
		}

		public ObservableProperty(
			T initialValue,
			ObservableSource<T> source,
			ObservableSink<T> sink = null)
		{
			value = initialValue;

			this.source = source;

			this.sink = sink;

			if (source != null)
			{
				PollValue();
			}
		}

		#region IObservableProperty

		public T Value
		{
			get => value;
			set
			{
				if (EqualityComparer<T>.Default.Equals(
					this.value,
					value))
				{
					return;
				}

				this.value = value;

				Notify();
			}
		}

		public bool TrySetObjectValue(
			object value)
		{
			if (value is T typedValue)
			{
				Value = typedValue;

				return true;
			}

			if (value == null
				&& (!typeof(T).IsValueType
					|| Nullable.GetUnderlyingType(typeof(T)) != null))
			{
				Value = default;

				return true;
			}

			return false;
		}

		public object GetObjectValue()
		{
			return value;
		}

		public void PollValue()
		{
			if (source == null)
			{
				return;
			}

			// The out value goes into a LOCAL. The stored value is only ever
			// written through the equality-checked setter.
			if (source(
				value,
				out T newValue))
			{
				Value = newValue;
			}
		}

		public void ClearValue()
		{
			Value = default;
		}

		#endregion

		#region IPropertyChangedNotifier

		public void Subscribe(
			Action<T> handler)
		{
			if (handler == null)
			{
				return;
			}

			// Reject duplicate subscriptions.
			if (onValueChanged != null)
			{
				var invocationList = onValueChanged.GetInvocationList();

				foreach (var existing in invocationList)
				{
					if (existing == (Delegate)handler)
					{
						return;
					}
				}
			}

			onValueChanged += handler;
		}

		public void Unsubscribe(
			Action<T> handler)
		{
			if (handler == null)
			{
				return;
			}

			onValueChanged -= handler;
		}

		public void UnsubscribeAll()
		{
			onValueChanged = null;
		}

		#endregion

		#region IDisposable

		public void Dispose()
		{
			UnsubscribeAll();

			source = null;

			sink = null;
		}

		#endregion

		private void Notify()
		{
			if (isNotifying)
			{
				// A handler set the value re-entrantly: coalesce into a
				// follow-up notification once the current one completes.
				hasPendingNotification = true;

				return;
			}

			isNotifying = true;

			try
			{
				while (true)
				{
					T currentValue = value;

					sink?.Invoke(currentValue);

					onValueChanged?.Invoke(currentValue);

					if (!hasPendingNotification)
					{
						break;
					}

					hasPendingNotification = false;

					// The pending set may have been superseded by an equal
					// value; only notify again on an actual difference.
					if (EqualityComparer<T>.Default.Equals(
						currentValue,
						value))
					{
						break;
					}
				}
			}
			finally
			{
				isNotifying = false;

				hasPendingNotification = false;
			}
		}
	}
}
