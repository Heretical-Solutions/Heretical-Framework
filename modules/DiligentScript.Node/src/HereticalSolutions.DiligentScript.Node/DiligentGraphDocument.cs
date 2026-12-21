using System;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.Node
{
	/// <summary>
	/// A serializable node graph (.dsnode). Flow edges sequence statements
	/// (loops allowed); data edges feed expression inputs (cycles forbidden).
	/// This is the graph front-end's interchange format — produced by any
	/// editor, compiled by <see cref="DiligentNodeCompiler"/>.
	/// </summary>
	[Serializable]
	public sealed class DiligentGraphDocument
	{
		public string id = "graph";

		public List<DiligentGraphNode> nodes = new List<DiligentGraphNode>();

		public List<DiligentGraphEdge> edges = new List<DiligentGraphEdge>();

		public DiligentGraphNode FindNode(string nodeId)
		{
			for (int i = 0; i < nodes.Count; i++)
			{
				if (nodes[i].id == nodeId)
					return nodes[i];
			}

			return null;
		}
	}

	[Serializable]
	public sealed class DiligentGraphNode
	{
		public string id;

		/// <summary>See <see cref="DiligentNodeKind"/>.</summary>
		public string kind;

		// Node-kind-specific payloads (only the relevant fields are read).
		public string eventName;      // event / awaitEvent / emit
		public string callTarget;     // call
		public string variable;       // getVar / setVar / literal (name)
		public string text;           // literal (value text) / log message
		public string op;             // binary / unary / compare operator
		public double number;         // wait (seconds), literal
		public long integer;          // literal
		public bool flag;             // literal / branch constant

		public DiligentGraphNode() { }

		public DiligentGraphNode(string id, string kind)
		{
			this.id = id;

			this.kind = kind;
		}
	}

	[Serializable]
	public sealed class DiligentGraphEdge
	{
		public string from;

		public string to;

		/// <summary>Flow ports: "true"/"false" (branch), "body"/"done" (loop).
		/// Data ports: the input index ("0","1").</summary>
		public string port;

		public bool isData;

		public DiligentGraphEdge() { }

		public DiligentGraphEdge(string from, string to, string port = null, bool isData = false)
		{
			this.from = from;

			this.to = to;

			this.port = port;

			this.isData = isData;
		}
	}

	/// <summary>
	/// The node vocabulary. Each kind maps to a bytecode construct.
	/// </summary>
	public static class DiligentNodeKind
	{
		// Structure
		public const string ENTRY = "entry";            // the single program entry point
		public const string COMMENT = "comment";        // no-op

		// Events & async
		public const string EVENT = "event";            // on Event → handler body (flow out)
		public const string EMIT = "emit";              // emit Event(payload?)
		public const string WAIT = "wait";              // wait N seconds
		public const string AWAIT_EVENT = "awaitEvent"; // await Event → payload out (data)

		// Flow
		public const string BRANCH = "branch";          // condition in (data) → true/false flow
		public const string LOOP = "loop";              // condition in (data) → body/done flow (while)

		// Actions
		public const string CALL = "call";              // host/script call (data args in, result out)
		public const string SET_VAR = "setVar";         // variable = value (data in)
		public const string LOG = "log";                // log message / value (data in)

		// Data (expression leaves)
		public const string LITERAL = "literal";        // constant value out
		public const string GET_VAR = "getVar";         // variable value out
		public const string BINARY = "binary";          // op(a, b) → result
		public const string UNARY = "unary";            // op(a) → result
		public const string COMPARE = "compare";        // op(a, b) → bool

		public static bool IsDataKind(string kind)
		{
			return kind == LITERAL || kind == GET_VAR || kind == BINARY
				|| kind == UNARY || kind == COMPARE || kind == CALL || kind == AWAIT_EVENT;
		}
	}
}
