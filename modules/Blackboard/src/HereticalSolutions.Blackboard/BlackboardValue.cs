using System;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Typed blackboard value. Reads through <see cref="Value"/> do not box.
	/// </summary>
	public sealed class BlackboardValue<T>
		: IBlackboardValue
	{
		private T value;

		public BlackboardValue()
		{
			value = default;
		}

		public BlackboardValue(T initialValue)
		{
			value = initialValue;
		}

		public T Value
		{
			get => value;
			set => this.value = value;
		}

		#region IBlackboardValue

		public Type ValueType => typeof(T);

		public object GetValueObject()
		{
			return value;
		}

		public void SetValueObject(object newValue)
		{
			if (newValue == null)
			{
				if (typeof(T).IsValueType
					&& Nullable.GetUnderlyingType(typeof(T)) == null)
				{
					throw new BlackboardException(
						string.Empty,
						"SetValueObject",
						$"cannot assign null to value of type {typeof(T).Name}.");
				}

				value = default;

				return;
			}

			if (!(newValue is T typed))
			{
				throw new BlackboardException(
					string.Empty,
					"SetValueObject",
					$"value of type {newValue.GetType().Name} is not assignable to {typeof(T).Name}.");
			}

			value = typed;
		}

		public IBlackboardValue Clone()
		{
			return new BlackboardValue<T>(value);
		}

		#endregion
	}
}
