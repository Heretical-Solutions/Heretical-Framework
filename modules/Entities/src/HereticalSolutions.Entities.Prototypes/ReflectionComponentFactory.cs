using System;
using System.Collections.Generic;
using System.Reflection;

using Newtonsoft.Json.Linq;

namespace HereticalSolutions.Entities.Prototypes
{
	/// <summary>
	/// Reflection-based factory: news up TComponent and maps JSON properties
	/// onto public fields/properties (cached member lookup). Nested values
	/// convert via Newtonsoft (JToken.ToObject). Load-time only.
	/// </summary>
	public sealed class ReflectionComponentFactory<TComponent> : IComponentFactory
		where TComponent : new()
	{
		private static readonly Dictionary<string, MemberInfo> members = BuildMemberMap();

		private readonly string typeId;

		public ReflectionComponentFactory(string typeId)
		{
			this.typeId = typeId;
		}

		public string TypeId => typeId;

		public bool TryBuild(JObject fields, out object component)
		{
			// Box immediately: TComponent is typically a struct and FieldInfo.SetValue
			// mutates the box in place — mutating an unboxed local would be lost.
			object instance = new TComponent();

			foreach (var property in fields.Properties())
			{
				if (property.Name == "type")
					continue;

				if (!members.TryGetValue(property.Name, out var member))
				{
					component = null;
					return false;
				}

				try
				{
					switch (member)
					{
						case FieldInfo field:
							field.SetValue(
								instance,
								property.Value.ToObject(field.FieldType));
							break;

						case PropertyInfo prop when prop.CanWrite:
							prop.SetValue(
								instance,
								property.Value.ToObject(prop.PropertyType));
							break;

						default:
							component = null;
							return false;
					}
				}
				catch (Exception)
				{
					component = null;
					return false;
				}
			}

			component = instance;
			return true;
		}

		private static Dictionary<string, MemberInfo> BuildMemberMap()
		{
			var map = new Dictionary<string, MemberInfo>();

			foreach (var field in typeof(TComponent).GetFields(
				BindingFlags.Public | BindingFlags.Instance))
				map[field.Name] = field;

			foreach (var property in typeof(TComponent).GetProperties(
				BindingFlags.Public | BindingFlags.Instance))
			{
				if (property.CanWrite)
					map[property.Name] = property;
			}

			return map;
		}
	}
}
