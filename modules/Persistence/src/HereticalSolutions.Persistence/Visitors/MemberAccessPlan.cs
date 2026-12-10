using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Per-type compiled member access plan. Built once
	/// per type by reflection (member discovery + serializable-member filter),
	/// then cached; getters/setters are Expression-compiled delegates where
	/// available, with FieldInfo/PropertyInfo.SetValue as the AOT fallback.
	/// </summary>
	/// <remarks>
	/// The member set is exactly what the format serialized: public instance
	/// fields + public settable properties + members marked with
	/// <see cref="SerializeMemberAttribute"/>. Private runtime state is never
	/// touched — the PopulateWithReflection corruption class is impossible.
	/// </remarks>
	public class MemberAccessPlan
	{
		private readonly List<MemberAccessor> members;

		public MemberAccessPlan(
			List<MemberAccessor> members)
		{
			this.members = members;
		}

		/// <summary>Whether the plan has at least one writable member.</summary>
		public bool HasWritableMembers => members.Count > 0;

		/// <summary>
		/// Copies all serializable members from source to target via the compiled
		/// accessors.
		/// </summary>
		public void CopySerializableMembers(
			object source,
			object target)
		{
			foreach (var member in members)
			{
				member.Set(
					target,
					member.Get(source));
			}
		}
	}

	/// <summary>
	/// One member's compiled getter/setter pair.
	/// </summary>
	public class MemberAccessor
	{
		private readonly Func<object, object> getter;

		private readonly Action<object, object> setter;

		public MemberAccessor(
			Func<object, object> getter,
			Action<object, object> setter)
		{
			this.getter = getter;

			this.setter = setter;
		}

		public object Get(object instance) => getter(instance);

		public void Set(object instance, object value) => setter(instance, value);
	}

	/// <summary>
	/// Builds and caches <see cref="MemberAccessPlan"/> instances per type.
	/// </summary>
	public static class MemberAccessPlanCache
	{
		private static readonly ConcurrentDictionary<Type, MemberAccessPlan> plans =
			new ConcurrentDictionary<Type, MemberAccessPlan>();

		/// <summary>Gets (building on first use) the plan for a type.</summary>
		public static MemberAccessPlan GetPlan(
			Type type)
		{
			return plans.GetOrAdd(
				type,
				BuildPlan);
		}

		private static MemberAccessPlan BuildPlan(
			Type type)
		{
			var members = new List<MemberAccessor>();

			const BindingFlags flags =
				BindingFlags.Public
				| BindingFlags.NonPublic
				| BindingFlags.Instance;

			foreach (var field in type.GetFields(flags))
			{
				if (field.IsInitOnly)
				{
					continue;
				}

				// Public fields are in; non-public fields need the attribute
				if (!field.IsPublic
					&& field.GetCustomAttribute<SerializeMemberAttribute>() == null)
				{
					continue;
				}

				members.Add(BuildFieldAccessor(field));
			}

			foreach (var property in type.GetProperties(flags))
			{
				if (!property.CanRead || !property.CanWrite)
				{
					continue;
				}

				if (property.GetIndexParameters().Length > 0)
				{
					continue; // indexers are not serializable members
				}

				// Public properties are in; non-public need the attribute
				bool isPublic = property.GetMethod?.IsPublic == true
					&& property.SetMethod?.IsPublic == true;

				if (!isPublic
					&& property.GetCustomAttribute<SerializeMemberAttribute>() == null)
				{
					continue;
				}

				members.Add(BuildPropertyAccessor(property));
			}

			return new MemberAccessPlan(members);
		}

		private static MemberAccessor BuildFieldAccessor(
			FieldInfo field)
		{
#if NO_EXPRESSION_COMPILE
			return new MemberAccessor(
				instance => field.GetValue(instance),
				(instance, value) => field.SetValue(instance, value));
#else
			var instanceParameter = Expression.Parameter(typeof(object), "instance");

			var valueParameter = Expression.Parameter(typeof(object), "value");

			var typedInstance = Expression.Convert(instanceParameter, field.DeclaringType);

			var fieldAccess = Expression.Field(typedInstance, field);

			var getter = Expression
				.Lambda<Func<object, object>>(
					Expression.Convert(fieldAccess, typeof(object)),
					instanceParameter)
				.Compile();

			var assign = Expression.Assign(
				fieldAccess,
				Expression.Convert(valueParameter, field.FieldType));

			var setter = Expression
				.Lambda<Action<object, object>>(
					assign,
					instanceParameter,
					valueParameter)
				.Compile();

			return new MemberAccessor(getter, setter);
#endif
		}

		private static MemberAccessor BuildPropertyAccessor(
			PropertyInfo property)
		{
#if NO_EXPRESSION_COMPILE
			return new MemberAccessor(
				instance => property.GetValue(instance),
				(instance, value) => property.SetValue(instance, value));
#else
			var instanceParameter = Expression.Parameter(typeof(object), "instance");

			var valueParameter = Expression.Parameter(typeof(object), "value");

			var typedInstance = Expression.Convert(instanceParameter, property.DeclaringType);

			var propertyAccess = Expression.Property(typedInstance, property);

			var getter = Expression
				.Lambda<Func<object, object>>(
					Expression.Convert(propertyAccess, typeof(object)),
					instanceParameter)
				.Compile();

			var assign = Expression.Assign(
				propertyAccess,
				Expression.Convert(valueParameter, property.PropertyType));

			var setter = Expression
				.Lambda<Action<object, object>>(
					assign,
					instanceParameter,
					valueParameter)
				.Compile();

			return new MemberAccessor(getter, setter);
#endif
		}
	}
}
