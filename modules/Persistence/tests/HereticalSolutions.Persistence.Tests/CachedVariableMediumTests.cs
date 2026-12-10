using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Behavioural coverage for <see cref="CachedVariableMedium{TVariable}"/> — the
	/// generic in-memory medium that stores a single <c>TVariable</c> and reads,
	/// writes and appends through the <see cref="ISerializationMedium"/> /
	/// <see cref="IMediumWithTypeFilter"/> surface.
	/// Every public member is exercised through its real call path, including the
	/// type guard, the <c>is</c>-pattern casts, the reflection-discovered
	/// <c>op_Addition</c> append path, and both arms of every guard/throw.
	/// </summary>
	[TestFixture]
	public class CachedVariableMediumTests
	{
		#region Test doubles

		/// <summary>
		/// Minimal recording <see cref="ILogger"/>: captures error text so the
		/// no-operator append path can be asserted, and returns a fluent statement
		/// whose <see cref="ILogStatement.FormatException(string)"/> is the identity.
		/// </summary>
		private sealed class RecordingLogger
			: ILogger
		{
			public readonly List<string> Errors = new List<string>();

			public void Log(
				string message)
			{
			}

			public void LogWarning(
				string message)
			{
			}

			public void LogError(
				string message)
			{
				Errors.Add(message);
			}

			public string FormatException(
				string message)
			{
				return message;
			}

			public ILogStatement Prepare()
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare(
				Type sourceType)
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare<TSource>()
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare(
				Type sourceType,
				ESeverity severity)
			{
				return new RecordingStatement(this);
			}

			public ILogStatement Prepare<TSource>(
				ESeverity severity)
			{
				return new RecordingStatement(this);
			}
		}

		private sealed class RecordingStatement
			: ILogStatement
		{
			private readonly RecordingLogger owner;

			public RecordingStatement(
				RecordingLogger owner)
			{
				this.owner = owner;
			}

			public bool IsActive => true;

			public ILogStatement SetSeverity(
				ESeverity severity)
			{
				return this;
			}

			public ILogStatement SetSource(
				Type sourceType)
			{
				return this;
			}

			public ILogStatement SetSource<TSource>()
			{
				return this;
			}

			public ILogStatement SetSource(
				string sourceName)
			{
				return this;
			}

			public ILogStatement AddStackTrace()
			{
				return this;
			}

			public ILogStatement AddMetadata(
				string key,
				object value)
			{
				return this;
			}

			public void Log(
				string message)
			{
			}

			public void Log(
				string message,
				object[] arguments)
			{
			}

			public void LogWarning(
				string message)
			{
			}

			public void LogWarning(
				string message,
				object[] arguments)
			{
			}

			public void LogError(
				string message)
			{
				owner.Errors.Add(message);
			}

			public void LogError(
				string message,
				object[] arguments)
			{
				owner.Errors.Add(message);
			}

			public string FormatException(
				string message)
			{
				return message;
			}
		}

		private sealed class AddableRef
		{
			public int Amount;

			public AddableRef(
				int amount)
			{
				Amount = amount;
			}

			public static AddableRef operator +(
				AddableRef left,
				AddableRef right)
			{
				return new AddableRef(
					left.Amount + right.Amount);
			}
		}

		private struct Addable
		{
			public int Amount;

			public Addable(
				int amount)
			{
				Amount = amount;
			}

			public static Addable operator +(
				Addable left,
				Addable right)
			{
				return new Addable(
					left.Amount + right.Amount);
			}
		}

		private struct AddableAmbiguous
		{
			public int Amount;

			public AddableAmbiguous(
				int amount)
			{
				Amount = amount;
			}

			public static AddableAmbiguous operator +(
				AddableAmbiguous left,
				AddableAmbiguous right)
			{
				return new AddableAmbiguous(
					left.Amount + right.Amount);
			}

			public static AddableAmbiguous operator +(
				AddableAmbiguous left,
				int right)
			{
				return new AddableAmbiguous(
					left.Amount + right);
			}
		}

		private struct NoAdditionOperand
		{
			public int Amount;

			public NoAdditionOperand(
				int amount)
			{
				Amount = amount;
			}
		}

		#endregion

		#region Construction and interface conformance

		[Test]
		public void Constructor_DefaultsValueAndStoresLogger()
		{
			var valueMedium = new CachedVariableMedium<int>(
				new RecordingLogger());

			Assert.AreEqual(0, valueMedium.Value);

			var referenceMedium = new CachedVariableMedium<string>(
				new RecordingLogger());

			Assert.IsNull(referenceMedium.Value);

			// The pinned constructor accepts a null logger (ILogger has no default,
			// but null is a legal reference argument).
			var nullLoggerMedium = new CachedVariableMedium<int>(
				(ILogger)null);

			Assert.AreEqual(0, nullLoggerMedium.Value);
		}

		[Test]
		public void ConcreteType_ImplementsBothContracts()
		{
			var closed = typeof(CachedVariableMedium<string>);

			Assert.IsTrue(
				typeof(ISerializationMedium).IsAssignableFrom(closed));

			Assert.IsTrue(
				typeof(IMediumWithTypeFilter).IsAssignableFrom(closed));

			Assert.IsFalse(closed.IsAbstract);
		}

		[Test]
		public void ConcreteType_ExposesTheFullMemberSurface()
		{
			var definition = typeof(CachedVariableMedium<>);

			Assert.IsTrue(definition.IsClass);

			Assert.IsTrue(definition.IsGenericTypeDefinition);

			Assert.AreEqual(
				typeof(CachedVariableMedium<>).Namespace,
				"HereticalSolutions.Persistence");

			var constructor = definition.GetConstructor(
				new[] { typeof(ILogger) });

			Assert.IsNotNull(constructor);

			Assert.IsTrue(constructor.IsPublic);

			var closed = typeof(CachedVariableMedium<string>);

			var value = closed.GetProperty("Value");

			Assert.IsNotNull(value);

			Assert.AreEqual(typeof(string), value.PropertyType);

			Assert.IsTrue(value.CanRead);

			Assert.IsTrue(value.CanWrite);

			var declared = closed.GetMethods(
				BindingFlags.Public
				| BindingFlags.Instance
				| BindingFlags.DeclaredOnly);

			Assert.AreEqual(2, declared.Count(m => m.Name == "Read"));

			Assert.AreEqual(2, declared.Count(m => m.Name == "Write"));

			Assert.AreEqual(2, declared.Count(m => m.Name == "Append"));

			Assert.AreEqual(2, declared.Count(m => m.Name == "AllowsType"));

			var genericRead = declared.Single(
				m => m.Name == "Read" && m.IsGenericMethodDefinition);

			Assert.AreEqual(typeof(bool), genericRead.ReturnType);

			Assert.AreEqual(1, genericRead.GetParameters().Length);

			Assert.IsTrue(genericRead.GetParameters()[0].IsOut);

			var genericAllowsType = declared.Single(
				m => m.Name == "AllowsType" && m.IsGenericMethodDefinition);

			Assert.AreEqual(typeof(bool), genericAllowsType.ReturnType);

			Assert.AreEqual(0, genericAllowsType.GetParameters().Length);
		}

		#endregion

		#region Value round-trip

		[Test]
		public void Value_RoundTripsReferenceType()
		{
			var medium = new CachedVariableMedium<string>(
				new RecordingLogger());

			medium.Value = "round-trip";

			Assert.AreEqual("round-trip", medium.Value);
		}

		[Test]
		public void Value_RoundTripsValueType()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			medium.Value = 7;

			Assert.AreEqual(7, medium.Value);
		}

		#endregion

		#region Read

		[Test]
		public void ReadGeneric_ReturnsStoredValue()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			medium.Value = 42;

			Assert.IsTrue(medium.Read<int>(out var value));

			Assert.AreEqual(42, value);
		}

		[Test]
		public void ReadGeneric_TypeMismatch_ThrowsInvalidValueType()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			var exception = Assert.Throws<Exception>(
				() => medium.Read<string>(out _));

			Assert.AreEqual(typeof(Exception), exception.GetType());

			Assert.AreEqual(
				"INVALID VALUE TYPE: String",
				exception.Message);
		}

		[Test]
		public void ReadGeneric_NullReferenceValue_ThrowsInvalidCast()
		{
			var medium = new CachedVariableMedium<string>(
				new RecordingLogger());

			medium.Value = null;

			var exception = Assert.Throws<InvalidCastException>(
				() => medium.Read<string>(out _));

			Assert.AreEqual(
				"Cannot cast System.String to System.String",
				exception.Message);
		}

		[Test]
		public void ReadNonGeneric_ReturnsBoxedValue()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			medium.Value = 42;

			Assert.IsTrue(medium.Read(typeof(int), out var valueObject));

			Assert.AreEqual(42, (int)valueObject);
		}

		[Test]
		public void ReadNonGeneric_TypeMismatch_ThrowsInvalidValueType()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			var exception = Assert.Throws<Exception>(
				() => medium.Read(typeof(string), out _));

			Assert.AreEqual(typeof(Exception), exception.GetType());

			Assert.AreEqual(
				"INVALID VALUE TYPE: String",
				exception.Message);
		}

		#endregion

		#region Write

		[Test]
		public void WriteGeneric_SetsValue()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			Assert.IsTrue(medium.Write(7));

			Assert.AreEqual(7, medium.Value);
		}

		[Test]
		public void WriteGeneric_TypeMismatch_ThrowsInvalidValueType()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			var exception = Assert.Throws<Exception>(
				() => medium.Write("text"));

			Assert.AreEqual(typeof(Exception), exception.GetType());

			Assert.AreEqual(
				"INVALID VALUE TYPE: String",
				exception.Message);
		}

		[Test]
		public void WriteGeneric_NullReferenceValue_ThrowsInvalidCast()
		{
			var medium = new CachedVariableMedium<string>(
				new RecordingLogger());

			var exception = Assert.Throws<InvalidCastException>(
				() => medium.Write<string>(null));

			Assert.AreEqual(
				"Cannot cast System.String to System.String",
				exception.Message);
		}

		[Test]
		public void WriteNonGeneric_SetsValue()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			Assert.IsTrue(medium.Write(typeof(int), (object)7));

			Assert.AreEqual(7, medium.Value);
		}

		[Test]
		public void WriteNonGeneric_TypeMismatch_ThrowsInvalidValueType()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			var exception = Assert.Throws<Exception>(
				() => medium.Write(typeof(string), "text"));

			Assert.AreEqual(typeof(Exception), exception.GetType());

			Assert.AreEqual(
				"INVALID VALUE TYPE: String",
				exception.Message);
		}

		[Test]
		public void WriteNonGeneric_NullObject_ThrowsInvalidCastNamingNull()
		{
			var medium = new CachedVariableMedium<string>(
				new RecordingLogger());

			var exception = Assert.Throws<InvalidCastException>(
				() => medium.Write(typeof(string), null));

			Assert.AreEqual(
				"Cannot cast null to System.String",
				exception.Message);
		}

		[Test]
		public void WriteNonGeneric_RuntimeTypeMismatch_NamesActualType()
		{
			var medium = new CachedVariableMedium<string>(
				new RecordingLogger());

			// The declared valueType matches the medium, so the type guard passes;
			// the boxed value's runtime type does not match, so the cast names it.
			var exception = Assert.Throws<InvalidCastException>(
				() => medium.Write(typeof(string), (object)42));

			Assert.AreEqual(
				"Cannot cast Int32 to System.String",
				exception.Message);
		}

		#endregion

		#region Append

		[Test]
		public void AppendGeneric_WithOperator_AddsValue()
		{
			var medium = new CachedVariableMedium<Addable>(
				new RecordingLogger());

			medium.Value = new Addable(10);

			Assert.IsTrue(medium.Append(new Addable(5)));

			Assert.AreEqual(15, medium.Value.Amount);
		}

		[Test]
		public void AppendGeneric_TypeMismatch_ThrowsInvalidValueType()
		{
			var medium = new CachedVariableMedium<Addable>(
				new RecordingLogger());

			var exception = Assert.Throws<Exception>(
				() => medium.Append(5));

			Assert.AreEqual(typeof(Exception), exception.GetType());

			Assert.AreEqual(
				"INVALID VALUE TYPE: Int32",
				exception.Message);
		}

		[Test]
		public void AppendGeneric_NoOperator_LogsAndReturnsFalse()
		{
			var logger = new RecordingLogger();

			var medium = new CachedVariableMedium<NoAdditionOperand>(
				logger);

			medium.Value = new NoAdditionOperand(1);

			Assert.IsFalse(medium.Append(new NoAdditionOperand(2)));

			Assert.AreEqual(1, medium.Value.Amount);

			CollectionAssert.Contains(
				logger.Errors,
				"COULD NOT FIND ADDITION OPERATOR FOR TYPE NoAdditionOperand");
		}

		[Test]
		public void AppendGeneric_NullReferenceValue_ThrowsInvalidCast()
		{
			var medium = new CachedVariableMedium<AddableRef>(
				new RecordingLogger());

			medium.Value = new AddableRef(1);

			var exception = Assert.Throws<InvalidCastException>(
				() => medium.Append<AddableRef>(null));

			Assert.AreEqual(
				$"Cannot cast {typeof(AddableRef)} to {typeof(AddableRef)}",
				exception.Message);
		}

		[Test]
		public void AppendGeneric_MultipleOperators_ThrowsAmbiguousMatch()
		{
			// The medium discovers op_Addition by name only; a type with two
			// overloads surfaces the reflection ambiguity unchanged.
			var medium = new CachedVariableMedium<AddableAmbiguous>(
				new RecordingLogger());

			medium.Value = new AddableAmbiguous(1);

			Assert.Throws<AmbiguousMatchException>(
				() => medium.Append(new AddableAmbiguous(2)));
		}

		[Test]
		public void AppendNonGeneric_MultipleOperators_ThrowsAmbiguousMatch()
		{
			// The non-generic overload runs the identical GetMethod discovery; a
			// type with two public static addition operators surfaces the same
			// reflection ambiguity unchanged.
			var medium = new CachedVariableMedium<AddableAmbiguous>(
				new RecordingLogger());

			medium.Value = new AddableAmbiguous(1);

			Assert.Throws<AmbiguousMatchException>(
				() => medium.Append(
					typeof(AddableAmbiguous),
					(object)new AddableAmbiguous(2)));
		}

		[Test]
		public void AppendNonGeneric_WithOperator_AddsValue()
		{
			var medium = new CachedVariableMedium<Addable>(
				new RecordingLogger());

			medium.Value = new Addable(10);

			Assert.IsTrue(
				medium.Append(typeof(Addable), (object)new Addable(5)));

			Assert.AreEqual(15, medium.Value.Amount);
		}

		[Test]
		public void AppendNonGeneric_TypeMismatch_ThrowsInvalidValueType()
		{
			var medium = new CachedVariableMedium<Addable>(
				new RecordingLogger());

			var exception = Assert.Throws<Exception>(
				() => medium.Append(typeof(int), (object)5));

			Assert.AreEqual(typeof(Exception), exception.GetType());

			Assert.AreEqual(
				"INVALID VALUE TYPE: Int32",
				exception.Message);
		}

		[Test]
		public void AppendNonGeneric_NoOperator_LogsAndReturnsFalse()
		{
			var logger = new RecordingLogger();

			var medium = new CachedVariableMedium<NoAdditionOperand>(
				logger);

			medium.Value = new NoAdditionOperand(1);

			Assert.IsFalse(
				medium.Append(typeof(NoAdditionOperand), (object)new NoAdditionOperand(2)));

			CollectionAssert.Contains(
				logger.Errors,
				"COULD NOT FIND ADDITION OPERATOR FOR TYPE NoAdditionOperand");
		}

		[Test]
		public void AppendNonGeneric_NullObject_ThrowsInvalidCastNamingNull()
		{
			var medium = new CachedVariableMedium<AddableRef>(
				new RecordingLogger());

			medium.Value = new AddableRef(1);

			var exception = Assert.Throws<InvalidCastException>(
				() => medium.Append(typeof(AddableRef), null));

			Assert.AreEqual(
				$"Cannot cast null to {typeof(AddableRef)}",
				exception.Message);
		}

		[Test]
		public void AppendNonGeneric_RuntimeTypeMismatch_NamesActualType()
		{
			var medium = new CachedVariableMedium<AddableRef>(
				new RecordingLogger());

			medium.Value = new AddableRef(1);

			// Declared valueType matches, so the type guard passes; the boxed
			// value is a string, so the cast names the runtime type.
			var exception = Assert.Throws<InvalidCastException>(
				() => medium.Append(typeof(AddableRef), (object)"text"));

			Assert.AreEqual(
				$"Cannot cast String to {typeof(AddableRef)}",
				exception.Message);
		}

		#endregion

		#region AllowsType

		[Test]
		public void AllowsTypeGeneric_MatchesOnlyExactType()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			Assert.IsTrue(medium.AllowsType<int>());

			Assert.IsFalse(medium.AllowsType<string>());

			Assert.IsFalse(medium.AllowsType<object>());
		}

		[Test]
		public void AllowsTypeNonGeneric_MatchesOnlyExactType()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			Assert.IsTrue(medium.AllowsType(typeof(int)));

			Assert.IsFalse(medium.AllowsType(typeof(string)));

			Assert.IsFalse(medium.AllowsType(typeof(object)));
		}

		#endregion

		#region AssertMediumIsValid (exercised through every operation)

		[Test]
		public void AssertMediumIsValid_GuardsEveryOperation()
		{
			var medium = new CachedVariableMedium<int>(
				new RecordingLogger());

			foreach (var call in new Action[]
			{
				() => medium.Read<string>(out _),
				() => medium.Read(typeof(string), out _),
				() => medium.Write("text"),
				() => medium.Write(typeof(string), "text"),
				() => medium.Append("text"),
				() => medium.Append(typeof(string), "text"),
			})
			{
				var exception = Assert.Throws<Exception>(() => call());

				Assert.AreEqual(typeof(Exception), exception.GetType());

				Assert.AreEqual(
					"INVALID VALUE TYPE: String",
					exception.Message);
			}
		}

		[Test]
		public void AssertMediumIsValid_NullLogger_FallsBackToRawMessage()
		{
			// A null logger reaches the guard's TryFormatException extension, which
			// returns the raw message when the receiver is null (LoggingExtensions
			// TryFormatException(Type, string) null branch), so the guard still
			// throws a bare Exception carrying the unformatted text.
			var medium = new CachedVariableMedium<int>(
				(ILogger)null);

			var exception = Assert.Throws<Exception>(
				() => medium.Read<string>(out _));

			Assert.AreEqual(typeof(Exception), exception.GetType());

			Assert.AreEqual(
				"INVALID VALUE TYPE: String",
				exception.Message);
		}

		#endregion
	}
}
