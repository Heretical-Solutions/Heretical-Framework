using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.MVVM.Tests
{
	[TestFixture]
	public class ObservablePropertyTests
	{
		[Test]
		public void DefaultConstructor_IsUnambiguous()
		{
			// Compiles = the ambiguity bug from V1 is gone.
			var property = new ObservableProperty<int>();

			Assert.AreEqual(default(int), property.Value);
		}

		[Test]
		public void Constructor_SetsInitialValue()
		{
			var property = new ObservableProperty<int>(42);

			Assert.AreEqual(42, property.Value);
		}

		[Test]
		public void Set_SameValue_NoNotification_NoSink()
		{
			int notifications = 0;
			int sinkCalls = 0;

			var property = new ObservableProperty<int>(
				5,
				null,
				_ => sinkCalls++);

			property.Subscribe(_ => notifications++);

			property.Value = 5;

			Assert.AreEqual(0, notifications);
			Assert.AreEqual(0, sinkCalls);
		}

		[Test]
		public void Set_NewValue_SinkRunsBeforeListeners()
		{
			var order = new List<string>();

			var property = new ObservableProperty<int>(
				0,
				null,
				_ => order.Add("sink"));

			property.Subscribe(_ => order.Add("listener"));

			property.Value = 1;

			Assert.AreEqual(
				new[] { "sink", "listener" },
				order.ToArray());
		}

		[Test]
		public void Set_FromInsideHandler_Coalesced_NoRecursion()
		{
			var observed = new List<int>();
			int maxDepth = 0;
			int depth = 0;

			var property = new ObservableProperty<int>(0);

			property.Subscribe(newValue =>
			{
				depth++;
				if (depth > maxDepth) maxDepth = depth;

				observed.Add(newValue);

				if (newValue == 1)
				{
					property.Value = 2; // re-entrant set
				}

				depth--;
			});

			property.Value = 1;

			// Handlers observe each distinct value in set order, at most once.
			Assert.AreEqual(new[] { 1, 2 }, observed.ToArray());
			Assert.AreEqual(1, maxDepth, "Notification must not recurse");
			Assert.AreEqual(2, property.Value);
		}

		[Test]
		public void PollValue_Change_UpdatesAndNotifies()
		{
			int sourceValue = 10;
			int notified = -1;

			var property = new ObservableProperty<int>(
				0,
				(int current, out int next) =>
				{
					next = sourceValue;
					return next != current;
				});

			// Constructor polls once.
			Assert.AreEqual(10, property.Value);

			property.Subscribe(v => notified = v);

			sourceValue = 20;
			property.PollValue();

			Assert.AreEqual(20, property.Value);
			Assert.AreEqual(20, notified);
		}

		[Test]
		public void PollValue_NoChange_DoesNotWriteOutValueIntoField()
		{
			// The V1 bug: the out parameter overwrote the stored value even
			// when the source returned false. Here the source returns false
			// but writes garbage to the out param.
			var property = new ObservableProperty<int>(
				7,
				(int current, out int next) =>
				{
					next = -999;
					return false;
				});

			Assert.AreEqual(7, property.Value);

			property.PollValue();

			Assert.AreEqual(7, property.Value);
		}

		[Test]
		public void TrySetObjectValue_WrongType_ReturnsFalse_ValueUntouched()
		{
			var property = new ObservableProperty<int>(3);

			bool result = property.TrySetObjectValue("not an int");

			Assert.IsFalse(result);
			Assert.AreEqual(3, property.Value);
		}

		[Test]
		public void TrySetObjectValue_RightType_SetsValue()
		{
			var property = new ObservableProperty<int>(3);

			bool result = property.TrySetObjectValue(9);

			Assert.IsTrue(result);
			Assert.AreEqual(9, property.Value);
		}

		[Test]
		public void TrySetObjectValue_Null_ValueType_ReturnsFalse_RefType_True()
		{
			var intProperty = new ObservableProperty<int>(3);
			var stringProperty = new ObservableProperty<string>("a");

			Assert.IsFalse(intProperty.TrySetObjectValue(null));
			Assert.AreEqual(3, intProperty.Value);

			Assert.IsTrue(stringProperty.TrySetObjectValue(null));
			Assert.IsNull(stringProperty.Value);
		}

		[Test]
		public void ClearValue_ResetsValue_KeepsListenersAndSource()
		{
			int sourceValue = 5;
			int notifications = 0;

			var property = new ObservableProperty<int>(
				0,
				(int current, out int next) =>
				{
					next = sourceValue;
					return next != current;
				});

			property.Subscribe(_ => notifications++);

			property.ClearValue();

			Assert.AreEqual(default(int), property.Value);
			Assert.AreEqual(1, notifications, "Reset to a different value notifies");

			// Source wiring survived ClearValue.
			sourceValue = 8;
			property.PollValue();
			Assert.AreEqual(8, property.Value);
		}

		[Test]
		public void Dispose_DropsListenersAndSource()
		{
			int sourceValue = 5;
			int notifications = 0;

			var property = new ObservableProperty<int>(
				0,
				(int current, out int next) =>
				{
					next = sourceValue;
					return next != current;
				});

			property.Subscribe(_ => notifications++);

			property.Dispose();

			property.Value = 100;
			Assert.AreEqual(0, notifications, "Listeners must be dropped");

			sourceValue = 200;
			property.PollValue();
			Assert.AreEqual(100, property.Value, "Source must be dropped");
		}

		[Test]
		public void Subscribe_SameHandlerTwice_SingleSubscription()
		{
			int notifications = 0;

			var property = new ObservableProperty<int>(0);

			System.Action<int> handler = _ => notifications++;

			property.Subscribe(handler);
			property.Subscribe(handler);

			property.Value = 1;

			Assert.AreEqual(1, notifications);
		}

		[Test]
		public void Unsubscribe_RemovesHandler()
		{
			int notifications = 0;

			var property = new ObservableProperty<int>(0);

			System.Action<int> handler = _ => notifications++;

			property.Subscribe(handler);
			property.Unsubscribe(handler);

			property.Value = 1;

			Assert.AreEqual(0, notifications);
		}
	}
}
