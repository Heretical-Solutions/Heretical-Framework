using System;
using System.Linq;
using System.Numerics;
using System.Reflection;

using HereticalSolutions.Animation.Clips;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Interfaces.Tests
{
	/// <summary>
	/// Signature contract tests for the sampled-clip output sink: the five
	/// write verbs and the five read-back getters the sampler blends
	/// against. The `in`/`out` parameter passing and the exact parameter
	/// types are pinned because the Unity transform sink and the retargeting
	/// pose applier implement this surface directly.
	/// </summary>
	[TestFixture]
	public sealed class ClipSinkContractTests
	{
		private static readonly Type Contract = typeof(IClipOutputSink);

		private static MethodInfo RequireMethod(string name)
		{
			MethodInfo method = Contract.GetMethod(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(method, Is.Not.Null, $"'IClipOutputSink' must expose '{name}'.");

			return method;
		}

		private static void AssertReadonlyRefParameter(ParameterInfo parameter, Type elementType)
		{
			Assert.That(parameter.ParameterType.IsByRef, Is.True);
			Assert.That(parameter.IsIn, Is.True);
			Assert.That(parameter.IsOut, Is.False);
			Assert.That(parameter.ParameterType.GetElementType(), Is.EqualTo(elementType));
		}

		private static void AssertOutParameter(ParameterInfo parameter, Type elementType)
		{
			Assert.That(parameter.ParameterType.IsByRef, Is.True);
			Assert.That(parameter.IsOut, Is.True);
			Assert.That(parameter.ParameterType.GetElementType(), Is.EqualTo(elementType));
		}

		[Test]
		public void SinkExposesExactlyTheTenPinnedMethods()
		{
			MethodInfo[] methods = Contract
				.GetMethods(BindingFlags.Public | BindingFlags.Instance)
				.OrderBy(method => method.Name, StringComparer.Ordinal)
				.ToArray();

			Assert.That(
				methods.Select(method => method.Name),
				Is.EqualTo(new[]
				{
					"SetCustomFloat",
					"SetCustomVec3",
					"SetLocalPosition",
					"SetLocalRotation",
					"SetLocalScale",
					"TryGetCustomFloat",
					"TryGetCustomVec3",
					"TryGetLocalPosition",
					"TryGetLocalRotation",
					"TryGetLocalScale",
				}));
		}

		[Test]
		public void WriteVerbsTakeTargetIdThenValue()
		{
			MethodInfo setPosition = RequireMethod(nameof(IClipOutputSink.SetLocalPosition));
			MethodInfo setRotation = RequireMethod(nameof(IClipOutputSink.SetLocalRotation));
			MethodInfo setScale = RequireMethod(nameof(IClipOutputSink.SetLocalScale));
			MethodInfo setCustomFloat = RequireMethod(nameof(IClipOutputSink.SetCustomFloat));
			MethodInfo setCustomVec3 = RequireMethod(nameof(IClipOutputSink.SetCustomVec3));

			foreach (MethodInfo method in new[]
			{
				setPosition,
				setRotation,
				setScale,
			})
			{
				Assert.That(method.ReturnType, Is.EqualTo(typeof(void)));

				ParameterInfo[] parameters = method.GetParameters();

				Assert.That(parameters.Length, Is.EqualTo(2));
				Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(string)));
			}

			AssertReadonlyRefParameter(setPosition.GetParameters()[1], typeof(Vector3));
			AssertReadonlyRefParameter(setRotation.GetParameters()[1], typeof(Quaternion));
			AssertReadonlyRefParameter(setScale.GetParameters()[1], typeof(Vector3));

			Assert.That(setCustomFloat.GetParameters().Length, Is.EqualTo(3));
			Assert.That(setCustomFloat.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(setCustomFloat.GetParameters()[1].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(setCustomFloat.GetParameters()[2].ParameterType, Is.EqualTo(typeof(float)));

			Assert.That(setCustomVec3.GetParameters().Length, Is.EqualTo(3));
			Assert.That(setCustomVec3.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(setCustomVec3.GetParameters()[1].ParameterType, Is.EqualTo(typeof(string)));
			AssertReadonlyRefParameter(setCustomVec3.GetParameters()[2], typeof(Vector3));
		}

		[Test]
		public void ReadVerbsReportThroughOutParameters()
		{
			MethodInfo getPosition = RequireMethod(nameof(IClipOutputSink.TryGetLocalPosition));
			MethodInfo getRotation = RequireMethod(nameof(IClipOutputSink.TryGetLocalRotation));
			MethodInfo getScale = RequireMethod(nameof(IClipOutputSink.TryGetLocalScale));
			MethodInfo getCustomFloat = RequireMethod(nameof(IClipOutputSink.TryGetCustomFloat));
			MethodInfo getCustomVec3 = RequireMethod(nameof(IClipOutputSink.TryGetCustomVec3));

			foreach (MethodInfo method in new[]
			{
				getPosition,
				getRotation,
				getScale,
				getCustomFloat,
				getCustomVec3,
			})
			{
				Assert.That(method.ReturnType, Is.EqualTo(typeof(bool)));
			}

			Assert.That(getPosition.GetParameters().Length, Is.EqualTo(2));
			Assert.That(getPosition.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			AssertOutParameter(getPosition.GetParameters()[1], typeof(Vector3));

			Assert.That(getRotation.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			AssertOutParameter(getRotation.GetParameters()[1], typeof(Quaternion));

			Assert.That(getScale.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			AssertOutParameter(getScale.GetParameters()[1], typeof(Vector3));

			Assert.That(getCustomFloat.GetParameters().Length, Is.EqualTo(3));
			Assert.That(getCustomFloat.GetParameters()[1].ParameterType, Is.EqualTo(typeof(string)));
			AssertOutParameter(getCustomFloat.GetParameters()[2], typeof(float));

			Assert.That(getCustomVec3.GetParameters().Length, Is.EqualTo(3));
			Assert.That(getCustomVec3.GetParameters()[1].ParameterType, Is.EqualTo(typeof(string)));
			AssertOutParameter(getCustomVec3.GetParameters()[2], typeof(Vector3));
		}
	}
}