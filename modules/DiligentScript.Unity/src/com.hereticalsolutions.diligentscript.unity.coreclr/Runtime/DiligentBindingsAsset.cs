using System;
using System.Reflection;

using UnityEngine;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Unity
{
	/// <summary>
	/// Inspector-authorable set of host bindings for a
	/// <see cref="DiligentScriptHostBehaviour"/>: which methods, variables,
	/// and events a script may call. Everything not listed here is invisible
	/// to the script (the sandbox whitelist — ARCHITECTURE §7).
	/// </summary>
	[CreateAssetMenu(
		fileName = "DiligentBindings",
		menuName = "DiligentScript/Bindings",
		order = 100)]
	public class DiligentBindingsAsset : ScriptableObject
	{
		[Header("Target object to bind methods/variables from")]
		[SerializeField]
		private MonoBehaviour targetBehaviour;

		[Header("Events scripts may raise/await")]
		[SerializeField]
		private EventEntry[] events = new EventEntry[0];

		[Header("Host variables scripts may read/write")]
		[SerializeField]
		private VariableEntry[] variables = new VariableEntry[0];

		[Header("Auto-bind members marked [DiligentScriptCallable]")]
		[SerializeField]
		private bool autoBindScriptCallable = true;

		[Serializable]
		public class EventEntry
		{
			public string name;

			[Range(0, 3)]
			public int payloadArity = 0;
		}

		[Serializable]
		public class VariableEntry
		{
			public string name;

			public VariableKind kind = VariableKind.Int;

			public int intValue;

			public long longValue;

			public float floatValue;

			public string stringValue;

			public bool boolValue;

			public bool readOnly;
		}

		public enum VariableKind
		{
			Int,
			Long,
			Float,
			String,
			Bool
		}

		/// <summary>Populate a binder with this asset's bindings.</summary>
		public void Apply(DiligentHostBinder binder)
		{
			if (autoBindScriptCallable && targetBehaviour != null)
				binder.BindObject(targetBehaviour);

			foreach (var evt in events)
			{
				if (!string.IsNullOrEmpty(evt.name))
					binder.BindEvent(evt.name, evt.payloadArity);
			}

			foreach (var variable in variables)
			{
				if (string.IsNullOrEmpty(variable.name))
					continue;

				BindVariable(binder, variable);
			}
		}

		private static void BindVariable(
			DiligentHostBinder binder,
			VariableEntry variable)
		{
			switch (variable.kind)
			{
				case VariableKind.Int:
					binder.BindVariable(variable.name,
						DiligentValue.FromInt(variable.intValue), variable.readOnly, typeof(int));
					break;

				case VariableKind.Long:
					binder.BindVariable(variable.name,
						DiligentValue.FromLong(variable.longValue), variable.readOnly, typeof(long));
					break;

				case VariableKind.Float:
					binder.BindVariable(variable.name,
						DiligentValue.FromFloat(variable.floatValue), variable.readOnly, typeof(float));
					break;

				case VariableKind.String:
					binder.BindVariable(variable.name,
						DiligentValue.FromString(variable.stringValue), variable.readOnly, typeof(string));
					break;

				case VariableKind.Bool:
					binder.BindVariable(variable.name,
						DiligentValue.FromBool(variable.boolValue), variable.readOnly, typeof(bool));
					break;
			}
		}
	}
}
