using System.Collections.Generic;

using NUnit.Framework;

namespace HereticalSolutions.MVVM.Tests
{
	[TestFixture]
	public class BoundViewTests
	{
		private class TestViewModel : AViewModel
		{
			public const string TEXT_KEY = "text";

			public ObservableProperty<string> TextProperty { get; } =
				new ObservableProperty<string>("initial");

			public TestViewModel()
			{
				PublishObservable(TEXT_KEY, TextProperty);
			}
		}

		private class TestView : BoundView
		{
			public readonly List<string> Applied = new List<string>();

			private readonly string key;

			public TestView(string key)
			{
				this.key = key;
			}

			protected override bool BindTargets()
			{
				BindProperty<string>(key, v => Applied.Add(v));

				return true;
			}
		}

		[Test]
		public void Bind_ReplaysCurrentValue()
		{
			var vm = new TestViewModel();
			var view = new TestView(TestViewModel.TEXT_KEY);

			view.Bind(vm);

			Assert.AreEqual(new[] { "initial" }, view.Applied.ToArray());
		}

		[Test]
		public void BoundView_ReceivesChanges_WhileBound()
		{
			var vm = new TestViewModel();
			var view = new TestView(TestViewModel.TEXT_KEY);

			view.Bind(vm);
			vm.TextProperty.Value = "updated";

			Assert.AreEqual(new[] { "initial", "updated" }, view.Applied.ToArray());
		}

		[Test]
		public void Unbind_Unsubscribes()
		{
			var vm = new TestViewModel();
			var view = new TestView(TestViewModel.TEXT_KEY);

			view.Bind(vm);
			view.Unbind();
			vm.TextProperty.Value = "updated";

			Assert.AreEqual(new[] { "initial" }, view.Applied.ToArray());
			Assert.IsNull(view.ViewModel);
		}

		[Test]
		public void Rebind_SwapsViewModel()
		{
			var vmA = new TestViewModel();
			var vmB = new TestViewModel();
			vmB.TextProperty.Value = "b-initial";

			var view = new TestView(TestViewModel.TEXT_KEY);

			view.Bind(vmA);
			view.Bind(vmB);

			vmA.TextProperty.Value = "a-updated";

			Assert.AreEqual(
				new[] { "initial", "b-initial" },
				view.Applied.ToArray(),
				"Old VM must be unsubscribed, new VM replayed");
		}

		[Test]
		public void Cleanup_NotificationsReceivedButNotApplied()
		{
			var vm = new TestViewModel();
			var view = new TestView(TestViewModel.TEXT_KEY);

			view.Bind(vm);
			view.Cleanup();

			vm.TextProperty.Value = "while-closed";

			Assert.AreEqual(new[] { "initial" }, view.Applied.ToArray());
		}

		[Test]
		public void Initialize_AfterCleanup_ReplaysCurrentValue()
		{
			var vm = new TestViewModel();
			var view = new TestView(TestViewModel.TEXT_KEY);

			view.Bind(vm);
			view.Cleanup();

			vm.TextProperty.Value = "while-closed";

			view.Initialize();

			Assert.AreEqual(
				new[] { "initial", "while-closed" },
				view.Applied.ToArray(),
				"Initialize must replay the value accumulated while guarded");
		}

		[Test]
		public void Bind_MissingKey_FailsSetUp_DoesNotThrow()
		{
			var vm = new TestViewModel();
			var view = new TestView("no-such-key");

			view.Bind(vm);

			// Failed bind leaves the view unbound but alive.
			Assert.IsEmpty(view.Applied);
		}
	}
}
