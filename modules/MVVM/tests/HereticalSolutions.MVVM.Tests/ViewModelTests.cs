using System;

using NUnit.Framework;

namespace HereticalSolutions.MVVM.Tests
{
	[TestFixture]
	public class ViewModelTests
	{
		private class TestViewModel : AViewModel
		{
			public const string INT_KEY = "intValue";
			public const string STRING_KEY = "stringValue";
			public const string COMMAND_KEY = "command";
			public const string TYPED_COMMAND_KEY = "typedCommand";

			public ObservableProperty<int> IntProperty { get; }

			public TestViewModel()
			{
				IntProperty = new ObservableProperty<int>(1);

				PublishObservable(INT_KEY, IntProperty);
				PublishObservable(STRING_KEY, new ObservableProperty<string>("x"));
				PublishCommand(COMMAND_KEY, new RelayCommand(() => { }));
				PublishCommand<int>(TYPED_COMMAND_KEY, new RelayCommand<int>(_ => { }));
			}

			public void PublishDuplicate()
			{
				PublishObservable(INT_KEY, new ObservableProperty<int>(2));
			}
		}

		[Test]
		public void TryGetObservable_MissingKey_ReturnsFalse()
		{
			var vm = new TestViewModel();

			bool result = vm.TryGetObservable<int>(
				"nope",
				out var observable);

			Assert.IsFalse(result);
			Assert.IsNull(observable);
		}

		[Test]
		public void TryGetObservable_WrongType_ReturnsFalse_NeverThrows()
		{
			var vm = new TestViewModel();

			bool result = vm.TryGetObservable<string>(
				TestViewModel.INT_KEY,
				out var observable);

			Assert.IsFalse(result);
			Assert.IsNull(observable);
		}

		[Test]
		public void TryGetObservable_RightKeyAndType_ReturnsTrue()
		{
			var vm = new TestViewModel();

			bool result = vm.TryGetObservable<int>(
				TestViewModel.INT_KEY,
				out var observable);

			Assert.IsTrue(result);
			Assert.AreSame(vm.IntProperty, observable);
		}

		[Test]
		public void TryGetCommand_Forms()
		{
			var vm = new TestViewModel();

			Assert.IsTrue(vm.TryGetCommand(TestViewModel.COMMAND_KEY, out _));
			Assert.IsFalse(vm.TryGetCommand("nope", out _));
			Assert.IsTrue(vm.TryGetCommand<int>(TestViewModel.TYPED_COMMAND_KEY, out _));
			Assert.IsFalse(vm.TryGetCommand<string>(TestViewModel.TYPED_COMMAND_KEY, out _));
		}

		[Test]
		public void Publish_DuplicateKey_Throws()
		{
			var vm = new TestViewModel();

			Assert.Throws<ArgumentException>(() => vm.PublishDuplicate());
		}

		[Test]
		public void Cleanup_DisposesObservables()
		{
			var vm = new TestViewModel();

			int notifications = 0;
			vm.IntProperty.Subscribe(_ => notifications++);

			vm.Cleanup();

			vm.IntProperty.Value = 99;

			Assert.AreEqual(0, notifications, "Cleanup must dispose observables");

			Assert.IsFalse(
				vm.TryGetObservable<int>(TestViewModel.INT_KEY, out _),
				"Cleanup must clear the catalogue");
		}
	}
}
