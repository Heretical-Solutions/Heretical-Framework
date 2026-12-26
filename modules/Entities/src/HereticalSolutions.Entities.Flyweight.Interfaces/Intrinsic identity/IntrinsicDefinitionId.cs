using System;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// Stable logical content identity of one intrinsic definition. Revisions
	/// of a definition share its identity; the identity never changes across
	/// revisions of the same definition. Identity is content identity, not
	/// authority: it names what a record's content is, not who may publish it.
	/// </summary>
	public readonly struct IntrinsicDefinitionId : IEquatable<IntrinsicDefinitionId>
	{
		/// <summary>
		/// The logical content identity string (for example a content name or
		/// path). Non-empty and non-whitespace; compared ordinally.
		/// </summary>
		public readonly string Value;

		public IntrinsicDefinitionId(string value)
		{
			if (string.IsNullOrWhiteSpace(value))
				throw new ArgumentException(
					"An intrinsic definition identity must be a non-empty, non-whitespace string.",
					nameof(value));

			Value = value;
		}

		/// <summary>
		/// True when the value carries an identity. False for the default
		/// value.
		/// </summary>
		public bool IsValid => !string.IsNullOrEmpty(Value);

		public bool Equals(IntrinsicDefinitionId other)
		{
			return string.Equals(Value, other.Value, StringComparison.Ordinal);
		}

		public override bool Equals(object obj)
		{
			return obj is IntrinsicDefinitionId other && Equals(other);
		}

		public override int GetHashCode()
		{
			return Value == null ? 0 : Value.GetHashCode();
		}

		public static bool operator ==(IntrinsicDefinitionId left, IntrinsicDefinitionId right) => left.Equals(right);

		public static bool operator !=(IntrinsicDefinitionId left, IntrinsicDefinitionId right) => !left.Equals(right);

		public override string ToString()
		{
			return IsValid ? Value : "(invalid intrinsic definition)";
		}
	}
}