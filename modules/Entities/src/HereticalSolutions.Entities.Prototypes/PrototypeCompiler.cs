using System;
using System.Collections.Generic;

using Newtonsoft.Json.Linq;

namespace HereticalSolutions.Entities.Prototypes
{
	/// <summary>
	/// Loads prototype JSON, resolves multi-level inheritance (tags additive,
	/// components merged by "type" with child-over-parent deep field merge),
	/// detects cycles, validates against the factory registry, and produces
	/// flattened CompiledPrototypes.
	/// </summary>
	public sealed class PrototypeCompiler
	{
		private readonly ComponentFactoryRegistry factoryRegistry;

		private readonly HashSet<string> tagTypeIds;

		/// <param name="factoryRegistry">
		/// Validation registry; null skips unknown-type validation (games with
		/// their own factory registries validate on their side).
		/// </param>
		/// <param name="tagTypeIds">
		/// Component type ids that are tags: they accumulate additively across
		/// the inheritance chain (never merged) and are emitted before non-tag
		/// plans. Tags are represented as components.
		/// </param>
		public PrototypeCompiler(
			ComponentFactoryRegistry factoryRegistry,
			IEnumerable<string> tagTypeIds = null)
		{
			this.factoryRegistry = factoryRegistry;
			this.tagTypeIds = tagTypeIds != null
				? new HashSet<string>(tagTypeIds, StringComparer.OrdinalIgnoreCase)
				: new HashSet<string>();
		}

		/// <summary>
		/// Parse + compile a set of prototype JSON documents.
		/// Throws PrototypeCompilationException listing ALL errors
		/// (parse failures, missing parents, cycles, unknown component types).
		/// </summary>
		public List<CompiledPrototype> Compile(IEnumerable<string> jsonDocuments)
		{
			var errors = new List<string>();
			var definitions = new Dictionary<string, PrototypeDefinition>();

			// Pass 1: parse.
			foreach (var json in jsonDocuments)
			{
				PrototypeDefinition definition = null;

				try
				{
					definition = Parse(json);
				}
				catch (Exception exception)
				{
					errors.Add($"Parse failure: {exception.Message}");
					continue;
				}

				if (definitions.ContainsKey(definition.Id))
				{
					errors.Add($"Duplicate prototype id '{definition.Id}'");
					continue;
				}

				definitions[definition.Id] = definition;
			}

			// Pass 2: flatten with cycle + missing-parent detection.
			var compiled = new Dictionary<string, CompiledPrototype>();

			foreach (var id in definitions.Keys)
			{
				if (compiled.ContainsKey(id))
					continue;

				try
				{
					Flatten(id, definitions, compiled, new HashSet<string>());
				}
				catch (PrototypeCompilationException exception)
				{
					errors.Add(exception.Message);
				}
			}

			// Pass 3: validate against the factory registry (loud, all at once).
			if (factoryRegistry != null)
			{
				foreach (var missingType in factoryRegistry.Validate(compiled.Values))
					errors.Add($"Unknown component type '{missingType}' (no registered factory)");
			}

			if (errors.Count > 0)
				throw new PrototypeCompilationException(errors);

			return new List<CompiledPrototype>(compiled.Values);
		}

		public static PrototypeDefinition Parse(string json)
		{
			var root = JObject.Parse(json);

			var definition = new PrototypeDefinition
			{
				Id = root["id"]?.Value<string>()
					?? throw new PrototypeCompilationException("Prototype is missing 'id'"),
				Parent = root["parent"]?.Value<string>()
			};

			if (root["tags"] is JArray tags)
			{
				foreach (var tag in tags)
					definition.Tags.Add(tag.Value<string>());
			}

			if (root["components"] is JArray components)
			{
				foreach (var component in components)
					definition.Components.Add((JObject)component);
			}

			return definition;
		}

		private CompiledPrototype Flatten(
			string id,
			Dictionary<string, PrototypeDefinition> definitions,
			Dictionary<string, CompiledPrototype> compiled,
			HashSet<string> chain)
		{
			if (compiled.TryGetValue(id, out var existing))
				return existing;

			if (!definitions.TryGetValue(id, out var definition))
				throw new PrototypeCompilationException($"Missing parent prototype '{id}'");

			if (!chain.Add(id))
				throw new PrototypeCompilationException($"Inheritance cycle detected at '{id}'");

			CompiledPrototype result;

			if (definition.Parent != null)
			{
				// Root-to-leaf: parent flattened first, child merged over it.
				var parent = Flatten(definition.Parent, definitions, compiled, chain);

				result = new CompiledPrototype
				{
					Ref = new PrototypeRef(id),
					Tags = new List<string>(parent.Tags),
					Plans = new List<ComponentPlan>(parent.Plans)
				};
			}
			else
			{
				result = new CompiledPrototype { Ref = new PrototypeRef(id) };
			}

			// Tags: additive.
			foreach (var tag in definition.Tags)
			{
				if (!result.Tags.Contains(tag))
					result.Tags.Add(tag);
			}

			// Components: tags accumulate additively (never merged); non-tag
			// components merge by "type", child fields deep-merge over parent.
			foreach (var component in definition.Components)
			{
				var type = component["type"]?.Value<string>();

				if (type == null)
					throw new PrototypeCompilationException(
						$"Prototype '{id}' has a component entry without 'type'");

				if (tagTypeIds.Contains(type))
				{
					result.Plans.Add(
						new ComponentPlan(type, (JObject)component.DeepClone()));
					continue;
				}

				int existingIndex = result.Plans.FindIndex(p => p.Type == type);

				if (existingIndex >= 0)
				{
					var merged = (JObject)result.Plans[existingIndex].Fields.DeepClone();
					merged.Merge(component, new JsonMergeSettings
					{
						MergeArrayHandling = MergeArrayHandling.Replace,
						MergeNullValueHandling = MergeNullValueHandling.Ignore
					});

					result.Plans[existingIndex] = new ComponentPlan(type, merged);
				}
				else
				{
					result.Plans.Add(
						new ComponentPlan(type, (JObject)component.DeepClone()));
				}
			}

			// Tags first (sample convention: all tag components apply before
			// non-tag components).
			result.Plans.Sort((a, b) =>
				tagTypeIds.Contains(b.Type).CompareTo(tagTypeIds.Contains(a.Type)));

			chain.Remove(id);
			compiled[id] = result;

			return result;
		}
	}

	public sealed class PrototypeCompilationException : Exception
	{
		public PrototypeCompilationException(string message) : base(message) { }

		public PrototypeCompilationException(IEnumerable<string> errors)
			: base("Prototype compilation failed:\n - " + string.Join("\n - ", errors)) { }
	}
}
