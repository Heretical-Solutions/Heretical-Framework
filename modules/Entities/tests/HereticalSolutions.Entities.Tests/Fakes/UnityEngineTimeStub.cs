namespace UnityEngine
{
	// Test-only stand-in for the engine type the determinism scanner bans by
	// metadata full name. The engine-free product references no UnityEngine
	// assembly, so this minimal fixture supplies the canonical
	// UnityEngine.Time.get_deltaTime member reference for the IL scanner to
	// detect. The fixture method is scanned, never executed, so the scanner
	// reads the call-site IL only. See docs/migration/modules/entities-tests.md.
	internal static class Time
	{
		internal static float deltaTime => 0f;
	}
}