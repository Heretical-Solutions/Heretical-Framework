using System;
using System.Linq;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class StateGroupSwitchTests
	{
		private TestBoard harness;
		private ControlBoard board;

		[SetUp]
		public void SetUp()
		{
			harness = TestBoard.Create();
			board = harness.Board;
		}

		[TearDown]
		public void TearDown()
		{
			harness.Dispose();
		}

		[Test]
		public void StateGroup_InitialValue_IsFirstPossible()
		{
			var group = new StateGroup("Surface", new[] { "Concrete", "Grass", "Wood" });
			Assert.AreEqual("Concrete", group.CurrentValue);
			Assert.AreEqual(3, group.PossibleValues.Count);
			Assert.AreEqual("Surface", group.Name);
		}

		[Test]
		public void StateGroup_NullOrEmptyValues_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => new StateGroup("Surface", null));
			Assert.Throws<ArgumentException>(() => new StateGroup("Surface", Array.Empty<string>()));
		}

		[Test]
		public void StateGroup_SetInvalidValue_Throws()
		{
			var group = new StateGroup("Surface", new[] { "Concrete", "Grass" });
			Assert.Throws<ArgumentException>(() => group.CurrentValue = "Metal");
			Assert.AreEqual("Concrete", group.CurrentValue);
		}

		[Test]
		public void StateGroup_ValueChanged_FiresOnlyOnRealChange()
		{
			var group = new StateGroup("Surface", new[] { "Concrete", "Grass" });
			int fired = 0;
			string last = null;
			group.ValueChanged += (sender, value) =>
			{
				fired++;
				last = value;
			};

			group.CurrentValue = "Grass";
			Assert.AreEqual(1, fired);
			Assert.AreEqual("Grass", last);
			group.CurrentValue = "Grass";
			Assert.AreEqual(1, fired);
		}

		[Test]
		public void Switch_InitialSelectedValue_MirrorsStateGroup()
		{
			var group = new StateGroup("Surface", new[] { "Concrete", "Grass" });
			var sw = new Switch("SurfaceSwitch", group);
			Assert.AreEqual("Concrete", sw.SelectedValue);
			Assert.AreEqual("Concrete", group.CurrentValue);
		}

		[Test]
		public void Switch_SetSelectedValue_UpdatesStateGroup()
		{
			var group = new StateGroup("Surface", new[] { "Concrete", "Grass" });
			var sw = new Switch("SurfaceSwitch", group);
			sw.SelectedValue = "Grass";
			Assert.AreEqual("Grass", group.CurrentValue);
			Assert.Throws<ArgumentException>(() => sw.SelectedValue = "Metal");
			Assert.AreEqual("Grass", group.CurrentValue);
		}

		[Test]
		public void Switch_NullStateGroup_Throws()
		{
			Assert.Throws<ArgumentNullException>(() => new Switch("SurfaceSwitch", null));
		}

		[Test]
		public void Switch_MapUnmap_ManagesEventBindings()
		{
			var group = new StateGroup("Surface", new[] { "Concrete", "Grass" });
			var sw = new Switch("SurfaceSwitch", group);
			var evt = board.CreateEvent("footstep", new FakeSource[] { new FakeSource() });

			sw.Map("Concrete", evt);
			Assert.IsTrue(sw.MappedEvents.ContainsKey("Concrete"));
			Assert.AreSame(evt, sw.MappedEvents["Concrete"]);

			Assert.Throws<ArgumentException>(() => sw.Map("Metal", evt));

			sw.Unmap("Concrete");
			Assert.IsFalse(sw.MappedEvents.ContainsKey("Concrete"));

			sw.Dispose();
			Assert.AreEqual(0, sw.MappedEvents.Count);
		}

		[Test]
		public void Board_CreateStateGroupAndSwitch_DuplicateNames_Throw()
		{
			board.CreateStateGroup("Surface", new[] { "Concrete" });
			Assert.Throws<ArgumentException>(() => board.CreateStateGroup("Surface", new[] { "Concrete" }));
			Assert.IsNotNull(board.GetStateGroup("Surface"));
			Assert.IsNull(board.GetStateGroup("Missing"));

			var group = board.GetStateGroup("Surface");
			board.CreateSwitch("SurfaceSwitch", group);
			Assert.Throws<ArgumentException>(() => board.CreateSwitch("SurfaceSwitch", group));
			Assert.Throws<ArgumentNullException>(() => board.CreateSwitch("BrokenSwitch", null));
		}
	}
}